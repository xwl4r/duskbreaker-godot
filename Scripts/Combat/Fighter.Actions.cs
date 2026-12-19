using System;
using Duskbreaker.Anim;
using Godot;

namespace Duskbreaker.Combat;

public sealed partial class Fighter
{
    private bool DashCancelReady => IsAttacking && Landed;
    private bool MoveCancelReady => IsAttacking && Landed && Frame >= Move!.Startup + 3;
    private bool NinjaReady => State == FighterState.NinjaMove && Frame >= 6;
    private bool AirFree => State is FighterState.Jump or FighterState.Fall;
    private bool FoeAirborne => !Foe.Grounded && Foe.IsHurt && Foe.Pos.Y > .3f;
    /// <summary>Partners act without paying chakra.</summary>
    private bool Gratis => !IsActive;

    /// <summary>Tries an intention now. Returns true when it was used up (done, or refused for good).</summary>
    private bool TryAct(Act a)
    {
        bool free = IsFree || NinjaReady;
        switch (a)
        {
            case Act.Attack: return TryAttack(free);
            case Act.Tilt:
                if (!(free || State == FighterState.ChakraDash || IsAttacking && State is not (FighterState.TiltAttack or FighterState.Grab) && Frame >= Move!.CancelFrame)) return false;
                if (_tiltCooldown > 0 || Pos.Y > .7f) return TryAttack(free);
                _tiltCooldown = 50; Plant(); Step = 0; StartMove(Def.Kit.Tilt, FighterState.TiltAttack); return true;
            case Act.Grab:
                if (!(free || MoveCancelReady) || Pos.Y > .7f) return false;
                Plant(); Step = 0; StartMove(MoveLibrary.Get("grab"), FighterState.Grab); return true;
            case Act.Counter:
                if (!free) return false;
                Plant(); Enter(FighterState.CounterStance, 0, new PoseKey(0, "guard", 3), new PoseKey(3, "seal", 4), new PoseKey(16, Def.IdlePose, 16));
                World.Emit(new(EvKind.JutsuSeal, this, Pos: Chest, Power: .5f)); return true;
            case Act.Jump: return TryJump(free);
            case Act.Dash: return TryDash(free);
            case Act.Shuriken: case Act.ChakraShuriken:
                if (!(free || AirFree || MoveCancelReady) || _throwCooldown > 0) return false;
                bool charged = a == Act.ChakraShuriken;
                if (charged && !Team.Spend(10)) { World.Emit(new(EvKind.NoChakra, this)); return true; }
                _throwCooldown = 22; Yaw = AngleToFoe;
                if (Pos.Y > .1f) { Grounded = false; _hover = 18; Vel.Y = 1; } else Plant();
                Enter(FighterState.Shuriken, charged ? 1 : 0, new PoseKey(0, "thr0", 4), new PoseKey(5, "thr1", 4)); return true;
            case Act.Jutsu:
                if (!(free || AirFree || MoveCancelReady)) return false;
                if (!Gratis && !Team.Spend(28)) { World.Emit(new(EvKind.NoChakra, this)); return true; }
                Yaw = AngleToFoe;
                if (Pos.Y > .1f) { Grounded = false; _hover = 36; Vel = default; } else Plant();
                Enter(FighterState.JutsuCast, 0, new(0, "seal1", 3), new(4, "seal2", 3), new(8, "seal3", 3), new(12, "seal", 3), new(18, CastPose, 4));
                World.Emit(new(EvKind.JutsuSeal, this, Pos: Pos, Power: 1, Text: Def.JutsuKey)); return true;
            case Act.Ultimate:
                if (!(free || MoveCancelReady)) return false;
                if (!Team.Spend(75)) { World.Emit(new(EvKind.NotReady, this)); return true; }
                Plant(); Enter(FighterState.UltimateRush, 0, new(0, "seal", 5), new(20, "dash", 5)); Yaw = AngleToFoe; World.SlowMotion(.35f, 18);
                World.Emit(new(EvKind.UltCharge, this, Pos: Pos, Text: Def.UltimateKey)); World.TryLinkedUltimate(this); return true;
            case Act.Assist: World.CallAssist(Team); return true;
            case Act.Switch: return (free || MoveCancelReady || AirFree) && World.SwitchLeader(Team);
            case Act.Substitute: TrySubstitute(); return true;
        }
        return true;
    }

    private string CastPose => Def.Jutsu switch
    {
        JutsuKind.IceFangs => "stomp", JutsuKind.ChainLightning => "slD1", JutsuKind.CrescentWave => "slR1", JutsuKind.SandFalcon => "jabL",
        JutsuKind.VoidFalcon => "palmL", JutsuKind.BladeCyclone => "hookR", _ => "thrust",
    };

    private void Plant() { Grounded = true; Pos.Y = 0; Vel.Y = 0; }

    // ---------------------------------------------------------------- attacks
    private bool TryAttack(bool free)
    {
        if (IsAttacking) return State != FighterState.Grab && Frame >= Move!.CancelFrame && NextHit();
        bool dash = State == FighterState.ChakraDash;
        if ((free || dash || AirFree) && FoeAirborne && Distance < 4.2f && (Foe.Pos.Y > .8f || !Grounded)) { StartAir(); return true; }
        if (dash) { Plant(); Step = 0; Route = _bufferRoute; StartMove(Def.Kit.Dash, FighterState.Attack); return true; }
        if (free) { Plant(); Step = 0; Route = _bufferRoute; StartMove(Def.Kit[Route][0], FighterState.Attack); return true; }
        if (AirFree) { Step = 0; StartMove(MoveLibrary.Get("dive"), FighterState.AirAttack); return true; }
        return false;
    }

    private void StartAir() { Route = ComboRoute.Up; Step = 0; Grounded = false; _hover = 30; StartMove(Def.Kit.Air[0], FighterState.AirAttack); }

    /// <summary>Next hit of the string. A held direction branches into that route; the up route continues in the air.</summary>
    private bool NextHit()
    {
        var m = Move!; if (m.Finisher || m.Id == "dive") return false;
        if (State == FighterState.AirAttack)
        {
            if (Step + 1 >= Def.Kit.Air.Length || !FoeAirborne && !Landed) return false;
            Step++; _hover = 30; StartMove(Def.Kit.Air[Step], FighterState.AirAttack); return true;
        }
        if (m.LaunchType == LaunchType.Launch) { if (!FoeAirborne) return false; StartAir(); return true; }
        if (State == FighterState.TiltAttack || m == Def.Kit.Dash) { Route = _bufferRoute; Step = 0; StartMove(Def.Kit[Route][0], FighterState.Attack); return true; }
        var list = Def.Kit[Route]; int next = Step + 1;
        if (_bufferRoute != Route && _bufferRoute != ComboRoute.Neutral && Step >= 1)
        {
            Route = _bufferRoute; list = Def.Kit[Route]; next = Route == ComboRoute.Up ? list.Length - 1 : Math.Min(list.Length - 1, Step);
        }
        if (next >= list.Length) return false;
        Plant(); Step = next; StartMove(list[next], FighterState.Attack); return true;
    }

    public void StartMove(MoveData m, FighterState state)
    {
        // anticipation into the windup, a quintic snap into the strike, then overshoot during the follow-through
        var keys = new PoseKey[m.ExtraHits > 0 && m.Follow != null ? m.ExtraHits + 2 : 2];
        int strike = Math.Max(2, m.Startup - 3);
        keys[0] = new(0, m.Windup, Math.Max(2.5f, strike * .85f)); keys[1] = new(strike, m.Strike, m.StrikeFrames, m.SpinY, m.SpinX);
        for (int i = 2; i < keys.Length; i++) keys[i] = new(m.Startup + (i - 1) * m.HitGap - 3, i % 2 == 0 ? m.Follow! : m.Strike, 3);
        Enter(state, 0, keys); Move = m; Landed = false; _hitsDone = 0; _pathLength = 0; _armor = m.Armor;
        if (TrackFreeze == 0) Yaw = AngleToFoe;
        if (m.Air) Grounded = false;
        World.Emit(new(EvKind.Swing, this, Pos: Chest, Tier: m.ImpactTier, Move: m));
    }

    private void UpdateAttack()
    {
        var m = Move!; bool air = !Grounded; float dist = Distance;
        Anim.Lift = m.Hop > 0 && !air ? m.Hop * Mathf.Sin(Mathf.Pi * Mathf.Clamp(Frame / (m.LastHitFrame + 9f), 0, 1)) : 0;
        if (Frame < m.Startup)
        {
            int left = m.Startup - Frame; bool tracks = TrackFreeze == 0;
            if (m.Blink && Frame == m.Startup - 4 && tracks && dist < 9) { Blink(1.2f); return; }
            if (m.PassThrough && dist < 8 && tracks)
            {
                if (Frame == 1) _goal = Foe.Pos + Geo.Forward(AngleToFoe) * 1.9f;
                var v = Geo.Flat(_goal - Pos) / (left + 2) * 60; Vel.X = Mathf.Clamp(v.X, -42, 42); Vel.Z = Mathf.Clamp(v.Z, -42, 42);
            }
            else if (tracks && !m.Pull && dist < (Step == 0 && !air && Team.Combo == 0 ? 4.2f : 8))
            {
                float stand = Math.Max(.78f, m.Reach - .72f), v = Mathf.Clamp((dist - stand) / left * 60, -5, 32); Yaw = AngleToFoe;
                Vel.X = Forward.X * v; Vel.Z = Forward.Z * v;
            }
            else { float v = m.Pull ? 0 : 7; Vel.X = Forward.X * v; Vel.Z = Forward.Z * v; }
            if (air)
            {
                float ty = Foe.Pos.Y + (m.LaunchType == LaunchType.Slam ? .35f : 0); bool dive = m.Id == "dive";
                Vel.Y = Mathf.Clamp((ty - Pos.Y) / left * 60, dive ? -24 : -22, dive ? 6 : 22); _hover = Math.Max(_hover, 12);
            }
        }
        else { Friction(m.PassThrough && Frame < m.Startup + 4 ? 5 : 13); if (air && Frame == m.Startup && m.Id != "dive") Vel.Y = 1; }
        if (Frame >= m.Total) Settle();
        else if (Landed && Grounded && Frame > m.CancelFrame + 8 && _cmd.Move.Length() > .5f) Settle(); // a landed move may walk out of its tail
    }

    private void Blink(float behind)
    {
        World.Emit(new(EvKind.AssistOut, this, Pos: Pos, Dir: Forward, Text: "blink"));
        Pos = Inside(Foe.Pos + Geo.Forward(AngleToFoe) * behind); Yaw = AngleToFoe; Vel = default; _pathLength = 0;
        World.Emit(new(EvKind.AssistIn, this, Pos: Pos, Text: "blink"));
    }

    private static Vector3 Inside(Vector3 p, float margin = .2f)
    {
        p.Y = 0; float r = p.Length(), max = CombatWorld.Radius - margin; return r > max ? p / r * max : p;
    }

    // ---------------------------------------------------------------- mobility
    private bool TryJump(bool free)
    {
        if (State == FighterState.Blowback)
        {
            if (Frame < 14 || Pos.Y < .25f) return false;
            Enter(FighterState.AirRecovery, 0, new(0, "tuck", 12, SpinX: -1), new(16, "back", 9)); Vel = new(Vel.X * .2f, 5.4f, Vel.Z * .2f); Invuln = 22; _hover = 0; _bounce = false;
            World.Emit(new(EvKind.Ukemi, this, Pos: Chest)); return true;
        }
        bool cancel = MoveCancelReady && Grounded;
        if (free && (State != FighterState.NinjaMove || Frame >= 20) || cancel)
        {
            var mv = _bufferMove; float rel = mv.Length() < .4f ? 0 : Geo.Delta(AngleToFoe, Mathf.Atan2(mv.X, mv.Y));
            if (!cancel && Math.Abs(rel) > .85f) { StartNinja(rel); return true; }
            bool chase = FoeAirborne; Enter(FighterState.Jump); Grounded = false; Vel.Y = chase ? 14 : 12.2f; _jumps = 1;
            if (chase) { var d = Geo.Flat(Foe.Pos - Pos) * 2.2f; Vel.X = d.X; Vel.Z = d.Z; }
            World.Emit(new(EvKind.Jump, this, Pos: Pos)); return true;
        }
        if (!AirFree || _jumps <= 0 || Frame <= 7) return false;
        _jumps--; Enter(FighterState.Jump, 0, new PoseKey(0, "tuck", 12, SpinX: 1), new PoseKey(16, "fall", 12)); Vel.Y = 11; World.Emit(new(EvKind.Jump, this, Pos: Pos, Power: 1)); return true;
    }

    private void StartNinja(float rel)
    {
        _ninjaBack = Math.Abs(rel) > 2.3f; _ninjaFrom = Pos; _ninjaRadius = Math.Max(1.4f, Distance); _ninjaAngle = Geo.Angle(Foe.Pos, Pos);
        float side = -Math.Sign(rel); _ninjaArc = side * Math.Min(1.5f, 4.4f / _ninjaRadius); _goal = Pos - Geo.Forward(AngleToFoe) * 4.6f;
        ProjectileInvuln = 16; Grounded = false; Vel = default;
        if (_ninjaBack) Enter(FighterState.NinjaMove, 0, new(0, "tuck", 17, SpinX: -1), new(20, "land", 6));
        else Enter(FighterState.NinjaMove, 0, new(0, side > 0 ? "skid" : "dashK", 5), new(8, "fall", 7), new(18, "land", 5));
        World.Emit(new(EvKind.NinjaMove, this, Pos: Pos, Power: _ninjaBack ? 1 : 0));
    }

    private void UpdateNinja()
    {
        int total = _ninjaBack ? 26 : 22; float t = Math.Min(1, Frame / (float)total), e = 1 - (1 - t) * (1 - t); var old = Pos;
        Pos = _ninjaBack ? _ninjaFrom.Lerp(_goal, e) : Geo.Flat(Foe.Pos) + Geo.Forward(_ninjaAngle + _ninjaArc * e) * _ninjaRadius;
        Pos.Y = 4 * t * (1 - t) * (_ninjaBack ? 1.15f : .6f); Vel = (Pos - old) * 60; Turn(AngleToFoe, .5f);
        if (Frame < total) return;
        Plant(); Vel = Geo.Flat(Vel) * .3f; World.Emit(new(EvKind.Land, this, Pos: Pos, Power: .3f)); Enter(FighterState.Idle);
    }

    private bool TryDash(bool free)
    {
        bool cancel = DashCancelReady;
        if (!(free || AirFree || cancel || State is FighterState.Shuriken or FighterState.CounterStance)) return false;
        if (CounterWindow <= 0 && !Team.Buffs.FreeDash && !Gratis && !Team.Spend(8)) { World.Emit(new(EvKind.NoChakra, this)); return true; }
        var mv = _bufferMove; float aim = AngleToFoe, rel = mv.Length() < .35f || cancel ? 0 : Geo.Delta(aim, Mathf.Atan2(mv.X, mv.Y));
        if (Math.Abs(rel) > 1.9f)
        {
            Enter(FighterState.BackDash, 0, new(0, "skid", 4), new(11, "land", 6)); Vel = Geo.Forward(aim + rel) * 31; Invuln = Math.Max(Invuln, 9); Yaw = aim; if (Pos.Y < .05f) Plant();
            World.Emit(new(EvKind.Dash, this, Pos: Pos, Dir: Vel)); return true;
        }
        StartDash(rel, cancel); return true;
    }

    public void StartDash(float curve, bool cancel)
    {
        Hitstop = 0; Enter(FighterState.ChakraDash, 0, new PoseKey(0, "dash", 4));
        // leave on an arc: the stick bends it, and an incoming projectile bends it on its own
        float bend = cancel || Distance < 3 ? 0 : Math.Abs(curve) > .3f ? Mathf.Clamp(curve, -1.15f, 1.15f) : World.ThreatSide(this) * .95f;
        Yaw = AngleToFoe + bend; Invuln = Math.Max(Invuln, 3); if (bend != 0) ProjectileInvuln = Math.Max(ProjectileInvuln, 12);
        World.Emit(new(EvKind.Dash, this, Foe, Pos, Forward, cancel ? 1 : .6f));
    }

    private void UpdateDash()
    {
        var foe = Foe; if (Pos.Y > .05f || foe.Pos.Y > .6f) Grounded = false;
        float d = Distance, turn = (TrackFreeze > 0 ? 0 : Frame < 5 ? .03f : .135f + Frame * .004f) * (d < 4 ? 2 : 1);
        Yaw += Mathf.Clamp(Geo.Delta(Yaw, AngleToFoe), -turn, turn);
        Vel = Forward * (Team.Awakened ? 39 : 34); Vel.Y = Grounded ? 0 : Mathf.Clamp((foe.Pos.Y - Pos.Y) * 12, -22, 22);
        if (d < 1.45f && Math.Abs(foe.Pos.Y - Pos.Y) < 1.3f)
        {
            if (foe.State == FighterState.ChakraDash && IsActive) { World.StartClash(this, foe, true); return; }
            if (!foe.Grounded && foe.IsHurt) { StartAir(); return; } // air chase
            Vel = default;
            if (CounterWindow > 0) { CounterWindow = 0; Plant(); Step = 0; Route = ComboRoute.Neutral; StartMove(Def.Kit.Dash, FighterState.Attack); return; }
            if (foe.State != FighterState.Guard) Hit(foe, MoveLibrary.Get("dashHit"), Chest);
            if (State == FighterState.ChakraDash) EndDash();
        }
        else if (Frame > 36) EndDash();
    }

    private void EndDash() { Vel *= .25f; Vel.Y = 0; if (Pos.Y < .05f) Plant(); Step = 0; Settle(); }

    private void TrySubstitute()
    {
        if (!IsHurt || State == FighterState.GuardBreak || World.SubstitutionLocked) return;
        if (!Team.SpendSub()) { World.Emit(new(EvKind.NoSubs, this)); return; }
        var foe = Foe; var old = Pos; Pos = Inside(foe.Pos - foe.Forward * 1.8f, .4f);
        Vel = default; Grounded = true; _hover = 0; _bounce = false; Invuln = 20; Enter(FighterState.Idle); Yaw = AngleToFoe;
        foe.TrackFreeze = 12; foe.Hitstop = Math.Max(foe.Hitstop, 5); foe.Team.EndCombo(); CounterWindow = 33; // 0.55 s
        World.Emit(new(EvKind.Substitute, this, foe, old, Pos - old));
    }

    // ---------------------------------------------------------------- throw, ultimate, awakening
    private void UpdateThrow()
    {
        var foe = Foe; Friction(16);
        if (Frame < 26)
        {
            if (foe.State != FighterState.Hitstun) { Settle(); return; }
            foe.Pos = Pos + Forward * .35f + new Vector3(0, 1.25f * Mathf.SmoothStep(3, 14, Frame), 0); foe.Grounded = false; foe.Vel = default; foe._hover = 4; foe.Frame = 0; foe.Yaw = Yaw + Mathf.Pi / 2;
        }
        else if (Frame == 26)
        {
            foe.Pos = Inside(Pos + Forward * 1.2f) + new Vector3(0, .5f, 0);
            Hit(foe, MoveLibrary.Get("grab") with { Id = "throw", Damage = 60, ImpactTier = ImpactTier.Finisher, Hitstop = 10, Fx = Def.Fx }, foe.Chest);
        }
        else if (Frame > 46) Settle();
    }

    private void UpdateRush()
    {
        var foe = Foe;
        if (Frame < 20) { Friction(20); Yaw = AngleToFoe; Invuln = 2; return; }
        Yaw += Mathf.Clamp(Geo.Delta(Yaw, AngleToFoe), -.085f, .085f); Vel = Forward * 30;
        if (Distance < 1.4f && foe.Pos.Y < 1.8f && foe.Invuln <= 0 && foe.State is not (FighterState.Knockdown or FighterState.Getup or FighterState.AwakenCut or FighterState.KO))
        {
            if (foe.State == FighterState.Guard && foe.Faces(this))
            {
                Enter(FighterState.Idle); Vel = Forward * -8; Hit(foe, MoveLibrary.Get("counterBlast") with { GuardDamage = 55, Damage = 20 }, foe.Chest); World.Emit(new(EvKind.UltBlocked, this, foe)); return;
            }
            World.StartCine(this, foe); return;
        }
        if (Frame > 96) Enter(FighterState.Idle);
    }

    private void StartAwakening()
    {
        Team.AwakenUsed = true; Plant(); Vel = default; Invuln = 80; Enter(FighterState.AwakenCut, 0, new(0, "charge", 12), new(24, "chargeUp", 4), new(54, Def.IdlePose, 14));
        World.Emit(new(EvKind.AwakenStart, this, Pos: Pos)); World.SlowMotion(.5f, 20);
    }

    private void UpdateAwaken()
    {
        Friction(20);
        if (Frame == 26)
        {
            Team.AwakenLeft = 18 * 60; Team.Chakra = 100; Guard = 100; World.Emit(new(EvKind.AwakenBurst, this, Pos: Pos));
            if (Distance < 6) Hit(Foe, MoveLibrary.Get("burst"), Foe.Chest, unblockable: true);
        }
        if (Frame >= 70) Enter(FighterState.Idle);
    }

    /// <summary>Holds the fighter for a cinematic or a clash.</summary>
    public void Hold(FighterState s, string pose) { Vel = default; _hover = 0; _buffer = Act.None; Hitstop = 0; Enter(s, 0, new PoseKey(0, pose, 6)); }
    public void Release() { if (State is FighterState.Clash or FighterState.UltimateCine) Settle(); }
}
