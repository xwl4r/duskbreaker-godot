using System;
using Duskbreaker.Anim;
using Godot;

namespace Duskbreaker.Combat;

public enum HitResult { Miss, Hit, Blocked, Countered }

public sealed partial class Fighter
{
    public const int PerfectGuardFrames = 8, CounterFrames = 14, GuardBreakFrames = 132, ComboLimit = 80;
    private const float BodyRadius = .4f;

    /// <summary>False right after dropping guard, so tapping guard repeatedly does not give free parries.</summary>
    public bool PerfectReady { get; private set; } = true;
    public bool PerfectWindow => State == FighterState.Guard && PerfectReady && Frame <= PerfectGuardFrames;

    /// <summary>The body as a capsule axis: low legs to head, following the pose.</summary>
    public (Vector3 Low, Vector3 High) Body
    {
        get
        {
            var hip = Anim.World[RigData.Hips].Origin; var head = Anim.World[RigData.HeadB].Origin;
            return (Grounded ? new Vector3(hip.X, Pos.Y + .25f, hip.Z) : hip.Lerp(Anim.World[RigData.ShinL].Origin, .8f), head + new Vector3(0, .1f, 0));
        }
    }

    public bool Faces(Fighter other) => Math.Abs(Geo.Delta(Yaw, Geo.Angle(Pos, other.Pos))) < 1.35f;

    /// <summary>Runs the active frames of the current move against the foe.</summary>
    public void ResolveHits()
    {
        if (!IsAttacking || Hitstop > 0 || Move is not { } m || Frame < m.Startup || Frame > m.LastHitFrame + m.Active - 1) return;
        int index = Math.Min(m.ExtraHits, (Frame - m.Startup) / Math.Max(1, m.HitGap));
        if (index < _hitsDone) return;
        var foe = Foe; var (tip, root) = Anim.Socket(m.HitboxSocket);
        bool touch = Sweeps(foe, m, tip, root, out var at);
        if (!touch) return;
        _hitsDone = index + 1; bool last = index == m.ExtraHits;
        var hit = last ? m : m with { LaunchType = LaunchType.Ground, ImpactTier = ImpactTier.Light, Damage = Math.Min(m.Damage, 13), Hitstop = Math.Min(m.Hitstop, 2), Finisher = false, KnockbackVector = m.Air ? m.KnockbackVector : new(0, 0, 1) };
        if (m.Id == "grab" && foe.State != FighterState.Guard && foe.Grounded && foe.Invuln == 0 && foe.State is not (FighterState.Knockdown or FighterState.Getup or FighterState.CounterStance or FighterState.AwakenCut or FighterState.KO or FighterState.UltimateCine))
        {
            foe.Enter(FighterState.Hitstun, 90, new PoseKey(0, "jug", 8)); foe.Hitstop = 0; Enter(FighterState.Throw, 0, new(0, "thrust", 4), new(8, "hold", 8), new(22, "pound", 5), new(38, Def.IdlePose, 10));
            World.Emit(new(EvKind.Hit, this, foe, at, Forward, 6, ImpactTier.Medium, m)); return;
        }
        Hit(foe, hit, at);
    }

    /// <summary>Swept capsule test: the limb this frame, and the path its tip travelled since the last frame.</summary>
    private bool Sweeps(Fighter foe, MoveData m, Vector3 tip, Vector3 root, out Vector3 at)
    {
        at = foe.Chest; if (!foe.Present) return false;
        float dist = Distance, dy = Math.Abs(foe.Pos.Y - Pos.Y);
        if (m.Pull) return dist < m.Reach && dy < 2 && Faces(foe);
        if (m.PassThrough && dist < 1.5f && dy < 1.4f) return true;
        var (low, high) = foe.Body; float reach = (m.Radius + BodyRadius) * 1.02f;
        if (m.Reach > 2.3f) tip += Forward * (m.Reach - 2.1f); // thrusts that throw their element ahead of the weapon
        float best = Geo.SegmentDistance(root, tip, low, high, out at);
        // first active frame: everything since the strike began; later frames: one step back
        int back = Frame == m.Startup ? _pathLength : Math.Min(2, _pathLength);
        for (int i = 1; i < back; i++)
        {
            var (p, q) = (_path[i - 1], _path[i]);
            float d = Geo.SegmentDistance(q.Tip, p.Tip, low, high, out var c); if (d < best) { best = d; at = c; }
            d = Geo.SegmentDistance(q.Base, q.Tip, low, high, out c); if (d < best) { best = d; at = c; }
            d = Geo.SegmentDistance((q.Tip + q.Base) * .5f, (p.Tip + p.Base) * .5f, low, high, out c); if (d < best) { best = d; at = c; }
        }
        at = at.Lerp(foe.Chest, .35f); return best < reach;
    }

    /// <summary>Deals a hit and puts the foe in the matching reaction.</summary>
    public HitResult Hit(Fighter foe, MoveData m, Vector3 at, bool unblockable = false, Projectile? shot = null)
    {
        if (foe.Invuln > 0 || !foe.Present || World.Over || foe.State is FighterState.Knockdown or FighterState.Getup or FighterState.KO or FighterState.UltimateCine or FighterState.AwakenCut or FighterState.Clash) return HitResult.Miss;
        var dir = Geo.Flat(foe.Pos - (shot?.Pos ?? Pos)); dir = dir.LengthSquared() > .01f ? dir.Normalized() : Forward;

        if (foe.State == FighterState.CounterStance && foe.Frame <= CounterFrames && !unblockable) { foe.TriggerCounter(this, shot != null); return HitResult.Countered; }
        if (!unblockable && World.SupportShields(foe)) { World.Emit(new(EvKind.Block, foe.Team.Partner, this, foe.Chest, -dir, 1, m.ImpactTier, m)); if (shot == null) Hitstop = 3; return HitResult.Blocked; }
        if (foe.State == FighterState.Guard && !unblockable && Math.Abs(Geo.Delta(foe.Yaw, Mathf.Atan2(-dir.X, -dir.Z))) < 1.35f)
        {
            if (foe.PerfectWindow) { foe.PerfectGuard(this, shot != null, at, dir); return HitResult.Blocked; }
            if (!m.BreaksGuard) { Blocked(foe, m, at, dir, shot != null); return HitResult.Blocked; }
            foe.BreakGuard(this, at, dir); if (shot == null) Landed = true; return HitResult.Hit;
        }
        if (foe._armor && foe.IsAttacking && foe.Frame <= foe.Move!.LastHitFrame && m.ImpactTier < ImpactTier.Finisher && !unblockable)
        {
            foe._armor = false; foe.Hp = Math.Max(1, foe.Hp - m.Damage * .5f); foe.Flash = 6; Hitstop = foe.Hitstop = 4; World.Emit(new(EvKind.Block, foe, this, at, -dir, 1, ImpactTier.Heavy, m)); return HitResult.Blocked;
        }

        bool counter = !World.Training && (foe.IsAttacking && foe.Frame < foe.Move!.Startup || foe.State == FighterState.Charge || foe.State == FighterState.JutsuCast && foe.Frame < 21);
        bool jutsu = shot is { IsJutsu: true };
        float scale = m.Finisher ? Math.Max(.6f, 1 - .011f * Team.Combo) : Math.Max(.24f, 1 - .028f * Team.Combo);
        float dmg = m.Damage * scale * Def.Power * (Team.Awakened ? 1.25f : 1) * (counter ? 1.2f : 1) * Team.Buffs.Attack * (jutsu ? Team.Buffs.Jutsu : 1) * World.DamageScale;
        if (counter) { Team.Stats.Counters++; World.Emit(new(EvKind.CounterHit, this, foe, at)); }
        Damage(foe, dmg, jutsu ? 0 : 1.1f);
        if (shot == null) { Landed = true; Hitstop = m.Hitstop; }
        foe.Hitstop = m.Hitstop; foe.Flash = m.ImpactTier >= ImpactTier.Heavy ? 6 : 3; foe._hover = 0; foe._bounce = false; foe.Yaw = Mathf.Atan2(-dir.X, -dir.Z); foe._buffer = Act.None;
        World.Emit(new(EvKind.Hit, this, foe, at, dir, dmg, m.ImpactTier, m));
        if (m.Finisher && Landed) { World.Emit(new(EvKind.FinisherName, this, foe, Text: Def.RouteKey(State == FighterState.AirAttack ? ComboRoute.Up : Route))); World.SlowMotion(.4f, 8); }
        if (foe.Hp <= 0 && !World.Training) { World.Knockout(this, foe, dir); return HitResult.Hit; }
        if (World.Training) foe.Hp = Math.Max(foe.MaxHp * .05f, foe.Hp);
        React(foe, m, dir); return HitResult.Hit;
    }

    public void Damage(Fighter foe, float dmg, float chakra)
    {
        foe.Hp -= dmg; Team.Combo++; Team.ComboGrace = 14; Team.ComboDamage += dmg; Team.Stats.Damage += dmg; Team.Stats.BestCombo = Math.Max(Team.Stats.BestCombo, Team.Combo); foe.Team.Stats.HitsTaken++;
        Team.Gain(chakra); foe.Team.Gain(.7f);
        if (Team.Buffs.Leech > 0) Team.Health = Math.Min(1, Team.Health + dmg * Team.Buffs.Leech / MaxHp);
        if (Team.AddGauge(1.5f + dmg * .022f)) World.Emit(new(EvKind.DriveReady, Team.Active));
        if (foe.Team.AddGauge(1f + dmg * .016f)) World.Emit(new(EvKind.DriveReady, foe));
    }

    private void React(Fighter foe, MoveData m, Vector3 dir)
    {
        var side = new Vector3(dir.Z, 0, -dir.X); var k = m.KnockbackVector; var v = dir * k.Z + side * k.X; v.Y = k.Y; var type = m.LaunchType;
        if (Team.Combo >= ComboLimit) { type = LaunchType.Blowback; v = dir * 15 + new Vector3(0, 7, 0); foe.Invuln = 45; } // every string ends
        switch (type)
        {
            case LaunchType.Launch:
                foe.Grounded = false; foe.Vel = v; foe.Enter(FighterState.Juggle, m.Hitstun, new PoseKey(0, "jug", 5)); break;
            case LaunchType.Blowback:
                foe.Grounded = false; foe.Vel = v; foe.Enter(FighterState.Blowback, 60, new PoseKey(0, "blown", 6, SpinX: m.Finisher ? -1 : 0)); break;
            case LaunchType.Bounce: case LaunchType.Slam:
                foe.Grounded = false; foe.Pos.Y = Math.Max(foe.Pos.Y, .5f); foe.Vel = v; foe._bounce = type == LaunchType.Bounce; foe.Enter(type == LaunchType.Bounce ? FighterState.Juggle : FighterState.Blowback, 60, new PoseKey(0, "down", 5)); break;
            case LaunchType.Trip when foe.Grounded:
                foe.Enter(FighterState.Hitstun, m.Hitstun, new PoseKey(0, "trip", 5), new PoseKey(12, "hunch", 12), new PoseKey(28, foe.Def.IdlePose, 12)); foe.Vel = dir * Math.Max(1.5f, k.Z); foe.Anim.Jolt("trip", .7f); break;
            default:
                if (!foe.Grounded || foe.Pos.Y > .3f)
                {
                    foe.Grounded = false; foe.Vel = new(dir.X * .7f, Grounded ? 4.5f : 2.4f, dir.Z * .7f); foe._hover = Grounded ? 0 : 24; if (!Grounded) _hover = Math.Max(_hover, 24);
                    string p = Team.Combo % 2 == 0 ? "jug" : "hitF"; foe.Enter(FighterState.Juggle, 60, new PoseKey(0, p, 5)); break;
                }
                string pose = m.ImpactTier == ImpactTier.Finisher ? "gut" : (m.HitboxSocket, Team.Combo % 3) switch
                { (HitboxSocket.LeftHand or HitboxSocket.LeftFoot, 0) => "duckB", (HitboxSocket.LeftHand or HitboxSocket.LeftFoot, _) => "faceB", (_, 0) => "duck", (_, 1) when m.ImpactTier >= ImpactTier.Medium => "gut", _ => "faceA" };
                foe.Pos.Y = 0; foe.Grounded = true; foe.Enter(FighterState.Hitstun, m.Hitstun, new(0, pose, 6), new(10, "hunch", 12), new(Math.Max(22, m.Hitstun - 14), foe.Def.IdlePose, 14)); foe.Vel = v with { Y = 0 }; foe.Anim.Jolt(pose, .75f); break;
        }
    }

    private void Blocked(Fighter foe, MoveData m, Vector3 at, Vector3 dir, bool ranged)
    {
        foe.Guard -= m.GuardDamage * (Def.Id == "ghaith" ? 1.45f : 1); foe.Hitstop = 2; if (!ranged) { Hitstop = 2; Landed = false; }
        foe.Vel = dir * 4; World.Emit(new(EvKind.Block, foe, this, at, -dir, foe.Guard / 100, m.ImpactTier, m));
        foe.Frame = Math.Max(foe.Frame, PerfectGuardFrames + 1); foe._guardCooldown = m.Blockstun;
        if (foe.Guard <= 0) foe.BreakGuard(this, at, dir);
    }

    private void BreakGuard(Fighter by, Vector3 at, Vector3 dir)
    {
        Guard = 60; Plant(); Vel = dir * 3; Hitstop = by.Hitstop = 8; by.Team.Stats.GuardBreaks++;
        Enter(FighterState.GuardBreak, GuardBreakFrames, new PoseKey(0, "gbrk", 8), new PoseKey(110, Def.IdlePose, 20)); World.Emit(new(EvKind.GuardBreak, by, this, at, dir, 1));
    }

    private void PerfectGuard(Fighter by, bool ranged, Vector3 at, Vector3 dir)
    {
        PerfectReady = false; Guard = 100; Team.Gain(Team.Buffs.IronParry ? 30 : 15); if (Team.Buffs.IronParry) Hp = Math.Min(MaxHp, Hp + 100);
        Team.Stats.Parries++; Hitstop = 6; World.Emit(new(EvKind.PerfectGuard, this, by, at, -dir, 1));
        if (ranged || by.Distance > 3.6f) return;
        by.Hitstop = 6; by._buffer = Act.None;
        if (by.Pos.Y > .3f) { by.Grounded = false; by.Vel = new(-dir.X * 2, 3, -dir.Z * 2); by.Enter(FighterState.Juggle, 40, new PoseKey(0, "jug", 5)); }
        else { by.Plant(); by.Enter(FighterState.Hitstun, 36, new(0, "hunch", 6), new(18, by.Def.IdlePose, 14)); by.Vel = -dir * 5; }
    }

    private void TriggerCounter(Fighter by, bool ranged)
    {
        Team.Stats.Parries++; Team.Gain(10); Invuln = 20; World.SlowMotion(.25f, 34); World.Emit(new(EvKind.CounterTrigger, this, by, Chest, Forward, 1));
        if (ranged && Distance > 4) { Enter(FighterState.Idle); return; }
        by._buffer = Act.None; by.Plant(); by.Vel = default; by.Enter(FighterState.Hitstun, 40, new PoseKey(0, "gut", 8)); by.Hitstop = 0;
        Yaw = AngleToFoe; Step = 0; StartMove(MoveLibrary.Get("counterBlast"), FighterState.Attack);
    }
}
