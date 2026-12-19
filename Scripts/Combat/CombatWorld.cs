using System;
using System.Collections.Generic;
using Duskbreaker.Anim;
using Godot;

namespace Duskbreaker.Combat;

public enum SupportRole { None, Strike, Jutsu, Guard, DashCut, Opener }
public enum DummyMode { Stand, AutoGuard, Attack, SubDrill }

/// <summary>A running struggle: both sides mash attack until the time is up.</summary>
public sealed class ClashState { public required Fighter A, B; public bool Dash; public int Frame, Length = 78; public int[] Score = new int[2]; public float Balance => Mathf.Clamp((Score[0] - Score[1]) / 14f, -1, 1); }

/// <summary>An ultimate playing out. The simulation only counts frames and mashing; a scene draws it.</summary>
public sealed class CineState { public required Fighter By, On; public int Frame, Length; public int Mash; public float Boost => 1 + Math.Min(32, Mash) * .01f; }

/// <summary>The deterministic 60 Hz fight: two teams, projectiles, clashes, supports, slow motion and the event stream.</summary>
public sealed class CombatWorld
{
    public const float Radius = 16.2f;
    public readonly Team[] Teams = { new(0), new(1) };
    public readonly List<Projectile> Shots = new();
    public readonly List<CombatEvent> Events = new();
    public readonly SimRandom Random;
    public readonly FighterAI?[] Brains = new FighterAI?[2];
    private readonly CommandParser[] _parsers = { new(), new() };
    private readonly SupportRole[] _role = new SupportRole[2];
    private readonly int[] _roleFrame = new int[2], _roleMoves = new int[2];

    public bool Training, SubstitutionLocked, BossPhases, MashEnabled = true;
    public DummyMode Dummy;
    public ClashState? Clash;
    public CineState? Cine;
    public bool Over { get; private set; }
    public bool Frozen;
    public int Winner = -1, OverFrames, Tick, PhaseTwoFor = -1;
    public float DamageScale = 1;
    public Vector3 CameraRight = new(1, 0, 0), CameraBack = new(0, 0, -1);
    public float Time => Tick / 60f;
    public float TimeScale { get; private set; } = 1;
    private int _slowLeft, _shotId; private float _accum;

    public CombatWorld(uint seed, FighterDef a, FighterDef? aPartner, FighterDef b, FighterDef? bPartner)
    {
        Random = new(seed);
        foreach (var (t, lead, mate) in new[] { (Teams[0], a, aPartner), (Teams[1], b, bPartner) })
        {
            t.Active = new Fighter(this, lead, t); if (mate != null) t.Partner = new Fighter(this, mate, t) { Present = false };
        }
        ResetRound(1, 1);
    }

    public void Emit(in CombatEvent e) => Events.Add(e);
    public CommandParser Parser(int team) => _parsers[team];
    public SupportRole Role(int team) => _role[team];

    public void ResetRound(float healthA, float healthB)
    {
        Over = false; Winner = -1; OverFrames = 0; Shots.Clear(); Clash = null; Cine = null; _slowLeft = 0; TimeScale = 1; PhaseTwoFor = -1;
        foreach (var t in Teams)
        {
            t.ResetRound(t.Index == 0 ? healthA : healthB); EndSupport(t, false);
            t.Active.Present = true; float z = t.Index == 0 ? -3.4f : 3.4f; t.Active.Reset(new(0, 0, z), t.Index == 0 ? 0 : Mathf.Pi);
            t.Partner?.Reset(new(0, 0, z * 1.6f), t.Index == 0 ? 0 : Mathf.Pi);
        }
    }

    /// <summary>Slows the whole fight for a number of real (physics) frames.</summary>
    public void SlowMotion(float scale, int frames) { if (_slowLeft > 0 && TimeScale < scale) return; TimeScale = scale; _slowLeft = frames; }

    /// <summary>Called once per physics frame. Returns how far into the next tick rendering is (0..1 base).</summary>
    public float Advance(in InputFrame a, in InputFrame b)
    {
        _pending[0] = Merge(_pending[0], a); _pending[1] = Merge(_pending[1], b);
        if (_slowLeft > 0 && --_slowLeft == 0) TimeScale = 1;
        _accum += TimeScale; if (_accum < .999f) return _accum;
        _accum = Math.Max(0, _accum - 1); Step(_pending[0], _pending[1]); _pending[0] = _pending[1] = default; return _accum;
    }

    private readonly InputFrame[] _pending = new InputFrame[2];
    // presses made between slowed ticks must not get lost
    private static InputFrame Merge(InputFrame old, InputFrame now) => now with { Pressed = old.Pressed | now.Pressed };

    /// <summary>One simulation tick.</summary>
    public void Step(in InputFrame a, in InputFrame b)
    {
        Tick++;
        if (Cine != null) { StepCine(a, b); return; }
        if (Clash != null) { StepClash(a, b); return; }
        Span<FighterCommand> cmd = stackalloc FighterCommand[2];
        for (int i = 0; i < 2; i++)
        {
            var raw = i == 0 ? a : b; cmd[i] = Brains[i] is { } ai ? ai.Think(Teams[i].Active) : _parsers[i].Parse(raw);
            if (Frozen || Over) cmd[i] = default;
        }
        for (int i = 0; i < 2; i++)
        {
            var t = Teams[i]; t.Tick(Teams[1 - i].Active.IsHurt || Teams[1 - i].Active.Hitstop > 0);
            if (t.AwakenLeft > 0 && !Over && --t.AwakenLeft == 0) Emit(new(EvKind.AwakenEnd, t.Active));
        }
        // the order alternates so neither side owns ties
        int first = Tick & 1;
        for (int k = 0; k < 2; k++) { int i = first ^ k; Teams[i].Active.Tick(cmd[i]); if (Cine != null || Clash != null) return; TickSupport(Teams[i]); }
        for (int k = 0; k < 2; k++) { int i = first ^ k; Teams[i].Active.ResolveHits(); if (_role[i] != SupportRole.None) Teams[i].Partner!.ResolveHits(); }
        for (int i = 0; i < Shots.Count; i++) Shots[i].Tick(this);
        CollideShots(); Shots.RemoveAll(s => s.Dead);
        Separate(Teams[0].Active, Teams[1].Active);
        if (Over) OverFrames++; else Phases();
        if (Training && !Over) foreach (var t in Teams) if (Teams[1 - t.Index].Combo == 0) { t.Health = Math.Min(1, t.Health + .02f); if (t.Index == 1) t.SubCooldown.AsSpan().Clear(); }
    }

    private static void Separate(Fighter a, Fighter b)
    {
        if (a.State is FighterState.Throw or FighterState.NinjaMove || b.State is FighterState.Throw or FighterState.NinjaMove || a.Move is { PassThrough: true } || b.Move is { PassThrough: true }) return;
        if (Math.Abs(a.Pos.Y - b.Pos.Y) > 1.4f) return;
        var d = Geo.Flat(b.Pos - a.Pos); float l = d.Length(); const float min = .72f; if (l >= min) return;
        var n = l > .01f ? d / l : a.Forward; a.Pos -= n * (min - l) * .5f; b.Pos += n * (min - l) * .5f;
    }

    private void Phases()
    {
        for (int i = 0; i < 2 && BossPhases; i++)
        {
            var t = Teams[i]; if (PhaseTwoFor == i || !t.Active.Def.IsBoss || Brains[i] == null || t.Health >= .5f || t.Health <= 0 || t.Active.IsHurt) continue;
            PhaseTwoFor = i; t.Buffs.Attack *= 1.15f; Brains[i]!.Enrage(); t.Chakra = Math.Max(t.Chakra, 80); t.Active.Invuln = 40; SlowMotion(.35f, 30); Emit(new(EvKind.PhaseTwo, t.Active, Pos: t.Active.Pos));
        }
    }

    public void Knockout(Fighter by, Fighter down, Vector3 dir)
    {
        down.Hp = 0; down.Grounded = false; down.Vel = dir * 10 + new Vector3(0, 7.5f, 0); down.Enter(FighterState.KO, 0, new PoseKey[] { new(0, "blown", 7) });
        End(by.Team.Index); Emit(new(EvKind.Ko, by, down, down.Chest, dir, 1)); SlowMotion(.22f, 70);
    }

    public void End(int winner) { if (Over) return; Over = true; Winner = winner; OverFrames = 0; }

    /// <summary>The clock ran out: the healthier side wins, -1 for a draw.</summary>
    public void TimeUp() { float d = Teams[0].Health - Teams[1].Health; End(Math.Abs(d) < .001f ? -1 : d > 0 ? 0 : 1); }

    // ---------------------------------------------------------------- clashes
    public void StartClash(Fighter a, Fighter b, bool dash)
    {
        if (a.Team.Index == 1) (a, b) = (b, a);
        Clash = new ClashState { A = a, B = b, Dash = dash };
        if (dash) { var mid = (a.Pos + b.Pos) * .5f; mid.Y = 0; var n = Geo.Flat(b.Pos - a.Pos); n = n.LengthSquared() > .01f ? n.Normalized() : a.Forward; a.Pos = mid - n * .75f; b.Pos = mid + n * .75f; }
        a.Pos.Y = b.Pos.Y = 0; a.Grounded = b.Grounded = true; a.Yaw = a.AngleToFoe; b.Yaw = b.AngleToFoe;
        a.Hold(FighterState.Clash, dash ? (a.Def.Blade ? "slR1" : "palmR") : "thrust"); b.Hold(FighterState.Clash, dash ? (b.Def.Blade ? "slR1" : "palmR") : "thrust");
        Emit(new(EvKind.ClashStart, a, b, (a.Pos + b.Pos) * .5f + new Vector3(0, 1.2f, 0), Power: dash ? 0 : 1));
    }

    private void StepClash(in InputFrame a, in InputFrame b)
    {
        var c = Clash!; c.Frame++;
        for (int i = 0; i < 2; i++) if (Brains[i] is { } ai ? ai.Mashes() : ((i == 0 ? a : b).Pressed & Btn.Attack) != 0) c.Score[i]++;
        c.A.Frame++; c.B.Frame++; foreach (var f in new[] { c.A, c.B }) { f.Anim.Sequence(f.Frame, 1); f.SolveRig(); }
        if (c.Frame < c.Length) return;
        bool aWins = c.Score[0] == c.Score[1] ? Random.Chance(.5f) : c.Score[0] > c.Score[1]; var (w, l) = aWins ? (c.A, c.B) : (c.B, c.A);
        Clash = null; w.Release(); l.Release(); w.Team.Stats.ClashWins++; w.Team.Gain(10); foreach (var s in Shots) s.Dead = true;
        Emit(new(EvKind.ClashEnd, w, l, l.Chest, w.Forward, 1)); w.Hit(l, MoveLibrary.Get("clashWin"), l.Chest, unblockable: true);
    }

    // ---------------------------------------------------------------- ultimates
    public void StartCine(Fighter by, Fighter on)
    {
        Cine = new CineState { By = by, On = on, Length = CineLength(by.Def) }; by.Pos.Y = on.Pos.Y = 0; by.Grounded = on.Grounded = true; Shots.Clear(); foreach (var t in Teams) EndSupport(t, false);
        by.Hold(FighterState.UltimateCine, by.Def.IdlePose); on.Hold(FighterState.UltimateCine, "hunch"); TimeScale = 1; _slowLeft = 0; Emit(new(EvKind.UltCine, by, on, on.Pos, Text: by.Def.UltimateKey));
    }

    public static int CineLength(FighterDef d) => d.Index switch { 0 => 450, 1 => 480, 2 => 500, 3 => 480, 4 => 460, 5 => 460, _ => 560 };
    public void SkipCine() { if (Cine != null) Cine.Frame = Math.Max(Cine.Frame, Cine.Length - 1); }

    private void StepCine(in InputFrame a, in InputFrame b)
    {
        var c = Cine!; c.Frame++; int i = c.By.Team.Index;
        if (Brains[i] is { } ai ? ai.Mashes() : MashEnabled && ((i == 0 ? a : b).Pressed & Btn.Attack) != 0) c.Mash++;
        if (c.Frame < c.Length) return;
        Cine = null; var (by, on) = (c.By, c.On); by.Release(); on.Release();
        var mid = Geo.Flat(on.Pos) * .6f; var d = Geo.Forward(by.Yaw); by.Pos = mid - d * 2.6f; on.Pos = mid + d * 2.6f; by.Team.EndCombo();
        float dmg = 345 * by.Def.Power * c.Boost * (by.Team.Awakened ? 1.25f : 1) * by.Team.Buffs.Attack * DamageScale; by.Damage(on, dmg, 0); by.Team.Combo = 0;
        Emit(new(EvKind.UltEnd, by, on, on.Pos, d, dmg));
        if (on.Hp <= 0 && !Training) { by.Team.Stats.UltimateKo = true; Knockout(by, on, d); return; }
        if (Training) on.Hp = Math.Max(on.MaxHp * .05f, on.Hp);
        on.Grounded = true; on.Yaw = on.AngleToFoe; on.Enter(FighterState.Knockdown, 46, new PoseKey[] { new(0, "down", 2) });
    }

    // ---------------------------------------------------------------- projectiles
    public void ThrowShuriken(Fighter f, bool chakra)
    {
        var s = Spawn(f, chakra ? ShotKind.ChakraShuriken : ShotKind.Shuriken, chakra ? "pStarChakra" : "pStar", chakra ? 40 : 34, f.Chest + f.Forward * .6f, chakra ? .035f : .012f, .45f, 60);
        s.Vel.Y = Mathf.Clamp((f.Foe.Chest.Y - s.Pos.Y) / Math.Max(1, f.Distance) * s.Vel.Length(), -20, 20);
        if (chakra) s.HitsLeft = 2;
        Emit(new(EvKind.Shuriken, f, f.Foe, s.Pos, f.Forward, chakra ? 1 : 0));
    }

    private Projectile Spawn(Fighter f, ShotKind kind, string move, float speed, Vector3 pos, float homing, float radius, int life, float yaw = 0)
    {
        bool hot = f.Team.Awakened && kind >= ShotKind.SandFalcon;
        var p = new Projectile(++_shotId, kind, f, MoveLibrary.Get(move)) { Pos = pos, Yaw = f.Yaw + yaw, Homing = homing * (hot ? 1.4f : 1), Radius = radius * (hot ? 1.35f : 1), Life = life };
        p.Vel = Geo.Forward(p.Yaw) * speed; Shots.Add(p); return p;
    }

    public void FireJutsu(Fighter f)
    {
        var hand = f.Chest + f.Forward * .9f; string m = f.Def.JutsuMove; bool hot = f.Team.Awakened;
        switch (f.Def.Jutsu)
        {
            case JutsuKind.SandFalcon: for (int i = 0; i < (hot ? 2 : 1); i++) { var p = Spawn(f, ShotKind.SandFalcon, m, 21, hand + new Vector3(0, .5f, 0), .075f, .95f, 130, (i == 0 ? 1 : -1) * (hot ? .7f : .35f)); p.Delay = i * 12; } break;
            case JutsuKind.EmberBarrage: for (int i = 0; i < (hot ? 5 : 3); i++) { var p = Spawn(f, ShotKind.Fireball, m, 27, hand, .04f, .7f, 90, (i % 2 == 0 ? -1 : 1) * .16f * ((i + 1) / 2)); p.Delay = i * 7; } break;
            case JutsuKind.IceFangs: Spawn(f, ShotKind.IceFangs, m, 23, Geo.Flat(f.Pos) + f.Forward, .03f, 1.0f, 70); if (hot) foreach (int s in new[] { -1, 1 }) Spawn(f, ShotKind.IceFangs, m, 23, Geo.Flat(f.Pos) + f.Forward, .03f, 1.0f, 70, s * .4f); break;
            case JutsuKind.CrescentWave: Spawn(f, ShotKind.Crescent, m, 37, hand, .012f, 1.35f, 60); if (hot) Spawn(f, ShotKind.Crescent, m, 37, hand, .012f, 1.35f, 60).Delay = 12; break;
            case JutsuKind.ChainLightning: for (int i = 0; i < (hot ? 5 : 3); i++) { var p = Spawn(f, ShotKind.Lightning, m, 0, Geo.Flat(f.Foe.Pos), 0, 1.15f, 44); p.Delay = i * 13; } break;
            case JutsuKind.BladeCyclone: var c = Spawn(f, ShotKind.Cyclone, m, 13, Geo.Flat(f.Pos) + f.Forward * 1.2f, .05f, 1.25f, 130); c.HitsLeft = hot ? 9 : 6; c.HitGap = 7; break;
            case JutsuKind.VoidFalcon: Spawn(f, ShotKind.VoidFalcon, m, 17, hand + new Vector3(0, .4f, 0), .07f, 1.05f, 150, .5f); if (hot) Spawn(f, ShotKind.VoidFalcon, m, 17, hand + new Vector3(0, .4f, 0), .07f, 1.05f, 150, -.5f).Delay = 10; break;
        }
        Emit(new(EvKind.JutsuFire, f, f.Foe, hand, f.Forward, 1, Text: f.Def.Jutsu.ToString()));
    }

    public int ShotsLeft(Fighter owner, ShotKind kind) { int n = 0; foreach (var s in Shots) if (s.Owner == owner && s.Kind == kind && !s.Dead) n++; return n; }

    private void CollideShots()
    {
        for (int i = 0; i < Shots.Count; i++) for (int j = i + 1; j < Shots.Count; j++)
        {
            var (p, q) = (Shots[i], Shots[j]); if (p.Dead || q.Dead || p.Delay > 0 || q.Delay > 0 || p.Owner.Team == q.Owner.Team || p.Kind == ShotKind.Lightning || q.Kind == ShotKind.Lightning) continue;
            if (Geo.Flat(p.Pos - q.Pos).Length() > p.Radius + q.Radius || Math.Abs(p.Pos.Y - q.Pos.Y) > 2) continue;
            if (p.IsJutsu && q.IsJutsu)
            {
                bool ready = p.Owner.IsActive && q.Owner.IsActive && p.Owner.Grounded && q.Owner.Grounded && !p.Owner.IsHurt && !q.Owner.IsHurt && !Over;
                p.Dead = q.Dead = true; if (ready) { StartClash(p.Owner, q.Owner, false); return; }
                Emit(new(EvKind.ProjectileEnd, p.Owner, null, (p.Pos + q.Pos) * .5f, Power: 1, Move: p.Move));
            }
            else { if (!p.IsJutsu) p.Dead = true; if (!q.IsJutsu) q.Dead = true; Emit(new(EvKind.Block, p.Owner, q.Owner, (p.Pos + q.Pos) * .5f)); }
        }
    }

    /// <summary>-1 or 1 when a projectile is coming straight at the fighter: the side to curve around it, otherwise 0.</summary>
    public float ThreatSide(Fighter f)
    {
        foreach (var s in Shots)
        {
            if (s.Owner.Team == f.Team || s.Kind == ShotKind.Lightning || s.Delay > 0) continue;
            var d = Geo.Flat(f.Pos - s.Pos); if (d.Length() > 14 || Geo.Flat(s.Vel).Dot(d) <= 0) continue;
            return (s.Id & 1) == 0 ? 1 : -1;
        }
        return 0;
    }

    // ---------------------------------------------------------------- partner: assists, support drive, leader switch
    private void BringIn(Team t, SupportRole role, Vector3 pos)
    {
        var p = t.Partner!; pos.Y = 0; if (pos.Length() > Radius - .3f) pos = pos.Normalized() * (Radius - .3f);
        p.Present = true; p.Reset(pos, Geo.Angle(pos, Teams[1 - t.Index].Active.Pos)); p.Invuln = 9999; _role[t.Index] = role; _roleFrame[t.Index] = _roleMoves[t.Index] = 0; Emit(new(EvKind.AssistIn, p, Pos: pos, Power: role is SupportRole.Strike or SupportRole.Jutsu ? 0 : 1));
    }

    /// <summary>A spot beside the leader on the side away from the camera.</summary>
    private Vector3 FarSide(Fighter f, float side = 2.2f, float back = 1.2f) => f.Pos - CameraBack * back + CameraRight * (f.Team.Index == 0 ? side : -side);

    public bool CallAssist(Team t)
    {
        if (t.Partner == null || t.AssistCooldown > 0 || _role[t.Index] != SupportRole.None || Over || t.Active.State is FighterState.KO or FighterState.UltimateRush) { return false; }
        t.AssistCooldown = (int)(Team.AssistLength * t.Buffs.AssistCooldown); BringIn(t, t.Active.Distance > 7 ? SupportRole.Jutsu : SupportRole.Strike, FarSide(t.Active)); return true;
    }

    /// <summary>With a full team gauge the partner opens the foe up before the ultimate connects.</summary>
    public void TryLinkedUltimate(Fighter f)
    {
        var t = f.Team; if (t.DriveLeft <= 0 || t.Partner == null || _role[t.Index] != SupportRole.None) return;
        t.DriveLeft = 0; t.Gauge = 0; BringIn(t, SupportRole.Opener, t.Active.Foe.Pos + CameraRight * 1.8f);
    }

    public bool SupportShields(Fighter f) => _role[f.Team.Index] == SupportRole.Guard && f.IsActive;

    private void TickSupport(Team t)
    {
        int i = t.Index; var lead = t.Active; var foe = lead.Foe;
        if (_role[i] == SupportRole.None)
        {
            if (t.DriveLeft <= 0 || t.DriveUse > 0 || t.Partner == null || Over) return;
            bool dashing = foe.State == FighterState.ChakraDash && foe.Distance < 7, threat = foe.IsAttacking && foe.Distance < 3.4f || dashing && foe.Distance < 3.5f;
            if (lead.State == FighterState.Charge && threat) { t.DriveUse = 150; BringIn(t, SupportRole.Guard, lead.Pos + Geo.Flat(foe.Pos - lead.Pos).Normalized() * .9f); }
            else if (dashing && lead.IsFree) { t.DriveUse = 210; BringIn(t, SupportRole.DashCut, foe.Pos + foe.Forward * 1.6f + CameraRight * .8f); }
            return;
        }
        var p = t.Partner!; var role = _role[i]; int n = ++_roleFrame[i]; p.Invuln = 9999; var cmd = new FighterCommand();
        switch (role)
        {
            case SupportRole.Guard: cmd.GuardHeld = true; if (n > 55) { EndSupport(t, true); return; } break;
            case SupportRole.Jutsu: if (n == 8) cmd.Act = Act.Jutsu; if (n > 70) { EndSupport(t, true); return; } break;
            case SupportRole.Opener: if (n == 2) p.StartMove(MoveLibrary.Get("counterBlast") with { BreaksGuard = true, Startup = 8 }, FighterState.Attack); if (n > 44) { EndSupport(t, true); return; } break;
            case SupportRole.DashCut: if (n == 1) p.StartMove(p.Def.Kit.Dash with { BreaksGuard = true, Startup = 4, LaunchType = LaunchType.Blowback, KnockbackVector = new(0, 5, 12) }, FighterState.Attack); if (n > 44) { EndSupport(t, true); return; } break;
            default:
                if (n == 4) p.StartDash(0, false);
                else if (n > 4 && (p.IsAttacking || p.Distance < 3)) { cmd.Act = Act.Attack; cmd.Route = _roleMoves[i] >= 3 ? ComboRoute.Up : ComboRoute.Neutral; }
                if (p.IsAttacking && p.Frame == 1) _roleMoves[i]++;
                if (n > 150 || _roleMoves[i] >= 5 && p.Frame > p.Move?.CancelFrame || _roleMoves[i] > 0 && p.State is FighterState.Idle or FighterState.Fall) { EndSupport(t, true); return; }
                break;
        }
        p.Tick(cmd);
    }

    private void EndSupport(Team t, bool show)
    {
        _role[t.Index] = SupportRole.None; if (t.Partner is not { } p) return;
        if (show && p.Present) Emit(new(EvKind.AssistOut, p, Pos: p.Pos)); p.Present = false; p.Invuln = 0;
    }

    /// <summary>Swaps leader and partner, even in the middle of a combo. Health, chakra, substitutions and the combo belong to the team and carry over.</summary>
    public bool SwitchLeader(Team t)
    {
        if (t.Partner == null || Over) return false;
        if (t.SwitchCooldown > 0) return true;
        EndSupport(t, false); var old = t.Active; var next = t.Partner; var foe = old.Foe; bool combo = foe.IsHurt;
        t.Active = next; t.Partner = old; t.SwitchCooldown = Team.SwitchLength;
        var pos = combo ? foe.Pos - CameraBack * 3.4f + CameraRight * 1.5f : FarSide(old, 1.6f, 1.4f); pos.Y = 0; if (pos.Length() > Radius - .3f) pos = pos.Normalized() * (Radius - .3f);
        next.Present = true; next.Reset(pos, Geo.Angle(pos, foe.Pos)); Emit(new(EvKind.AssistOut, old, Pos: old.Pos)); old.Present = false; next.Invuln = 8;
        Emit(new(EvKind.Switch, next, old, pos)); if (combo) next.StartDash(0, true); return true;
    }
}
