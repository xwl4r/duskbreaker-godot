using System;
using Duskbreaker.Anim;
using Godot;

namespace Duskbreaker.Combat;

/// <summary>
/// One fighter in the 60 Hz simulation. Knows nothing about nodes: views read its state, and it reports what happened through
/// <see cref="CombatWorld.Emit"/>. Actions are in Fighter.Actions.cs, hits in Fighter.Hits.cs.
/// </summary>
public sealed partial class Fighter
{
    public const int BufferFrames = 11; // 0.18 s
    public const float Gravity = 34, HurtGravity = 25, Dt = 1 / 60f;

    public readonly CombatWorld World;
    public readonly FighterDef Def;
    public readonly Team Team;
    public readonly PoseAnimator Anim;
    public readonly float Scale;

    public Vector3 Pos, Vel;
    public float Yaw, Guard = 100, Bank;
    public FighterState State { get; private set; } = FighterState.Idle;
    public int Frame;
    public int Hitstop, Invuln, ProjectileInvuln, CounterWindow, TrackFreeze;
    public bool Grounded = true, Present = true;
    public MoveData? Move { get; private set; }
    public bool Landed { get; private set; }
    public int Step { get; private set; }
    public ComboRoute Route { get; private set; }
    public int Flash;

    private FighterCommand _cmd;
    private Act _buffer;
    private int _bufferLeft, _hover, _duration, _runFrames, _guardCooldown, _tiltCooldown, _throwCooldown, _hitsDone, _chargeFrames, _jumps;
    private ComboRoute _bufferRoute;
    private Vector2 _bufferMove;
    private float _phase, _strafe, _ninjaAngle, _ninjaRadius, _ninjaArc;
    private Vector3 _goal, _ninjaFrom;
    private readonly (Vector3 Tip, Vector3 Base)[] _path = new (Vector3, Vector3)[5];
    private int _pathLength;
    private bool _ninjaBack, _armor, _bounce;

    public Fighter(CombatWorld world, FighterDef def, Team team)
    {
        (World, Def, Team) = (world, def, team); Scale = def.Scale;
        Anim = new PoseAnimator(new RigData(def.Id), Scale, def.IdlePose);
    }

    public float MaxHp => Def.Hp * Team.Buffs.MaxHp;
    public float Hp { get => Team.Health * MaxHp; set => Team.Health = Math.Max(0, value / MaxHp); }
    public Fighter Foe => World.Teams[1 - Team.Index].Active;
    public bool IsActive => Team.Active == this;
    public Vector3 Chest => Anim.World[RigData.Chest].Origin + new Vector3(0, .12f * Scale, 0);
    public Vector3 Forward => Geo.Forward(Yaw);
    public float Distance => Geo.Flat(Foe.Pos - Pos).Length();
    public float AngleToFoe => Geo.Angle(Pos, Foe.Pos);
    public bool IsHurt => State is FighterState.Hitstun or FighterState.Juggle or FighterState.Blowback or FighterState.WallSplat or FighterState.GuardBreak;
    public bool IsFree => State is FighterState.Idle or FighterState.Run or FighterState.Sprint or FighterState.Skid or FighterState.Guard or FighterState.Charge;
    public bool IsAttacking => Move != null && State is FighterState.Attack or FighterState.TiltAttack or FighterState.AirAttack or FighterState.Grab;
    public bool CanAwaken => !Team.AwakenUsed && Team.Health < .4f && Team.Chakra >= 99.5f;
    public int HurtFrames => IsHurt ? Math.Max(0, _duration - Frame) : 0;
    public int GuardFrames => State == FighterState.Guard ? Frame : 0;

    public void Reset(Vector3 pos, float yaw)
    {
        Pos = pos; Yaw = yaw; Vel = default; Guard = 100; Grounded = true; _bounce = _armor = false;
        Hitstop = Invuln = ProjectileInvuln = CounterWindow = TrackFreeze = Flash = 0;
        _buffer = Act.None; _hover = _guardCooldown = _tiltCooldown = _throwCooldown = 0; Step = 0; Enter(FighterState.Idle); SolveRig();
    }

    public void Enter(FighterState s, int duration = 0, params PoseKey[] keys)
    {
        if (State == FighterState.Guard && s != FighterState.Guard) _guardCooldown = 16;
        State = s; Frame = 0; _duration = duration; Anim.Lift = 0;
        if (s is not (FighterState.Attack or FighterState.TiltAttack or FighterState.AirAttack or FighterState.Grab)) { Move = null; Landed = false; }
        if (keys.Length > 0) Anim.Play(keys); else Anim.Stop();
        if (s == FighterState.Idle) _runFrames = 0;
    }

    /// <summary>Ends an action: idle on the ground, fall in the air.</summary>
    private void Settle() { if (Grounded) { Pos.Y = 0; Enter(FighterState.Idle); } else Enter(FighterState.Fall); }

    public void Tick(in FighterCommand cmd)
    {
        _cmd = cmd;
        if (cmd.Act != Act.None && (cmd.Act != Act.Substitute || IsHurt)) { _buffer = cmd.Act; _bufferLeft = BufferFrames; _bufferRoute = cmd.Route; _bufferMove = cmd.Move; }
        if (Flash > 0) Flash--;
        if (Hitstop > 0)
        {
            // the dash cancel and the substitution are the only actions that cut through hitstop; anything else stays buffered
            if (_buffer is Act.Dash or Act.Substitute && TryAct(_buffer)) { _buffer = Act.None; Hitstop = 0; }
            else { Hitstop--; SolveRig(); return; }
        }
        if (Invuln > 0) Invuln--;
        if (ProjectileInvuln > 0) ProjectileInvuln--;
        if (CounterWindow > 0) CounterWindow--;
        if (TrackFreeze > 0) TrackFreeze--;
        if (_guardCooldown > 0) _guardCooldown--;
        if (_tiltCooldown > 0) _tiltCooldown--;
        if (_throwCooldown > 0) _throwCooldown--;
        if (_hover > 0) _hover--;
        if (State != FighterState.Guard) Guard = Math.Min(100, Guard + .24f);
        if (_buffer != Act.None && (TryAct(_buffer) || --_bufferLeft <= 0)) _buffer = Act.None;
        Frame++;
        UpdateState();
        Integrate();
        Animate();
        SolveRig();
    }

    public void SolveRig()
    {
        float look = 0, pitch = 0;
        if (State is FighterState.Idle or FighterState.Guard && Present)
        {
            look = Mathf.Clamp(Geo.Delta(Yaw, AngleToFoe), -.5f, .5f);
            pitch = Mathf.Clamp(-Mathf.Atan2(Foe.Pos.Y - Pos.Y, Math.Max(.5f, Distance)), -.4f, .4f);
        }
        Anim.Solve(Pos, Yaw, Grounded, Vel.Dot(Forward), Vel.Y, World.Time, look, pitch);
        if (Move is not { } m || Frame < m.Startup - 4) { _pathLength = 0; return; }
        Array.Copy(_path, 0, _path, 1, _path.Length - 1); _path[0] = Anim.Socket(m.HitboxSocket); _pathLength = Math.Min(_path.Length, _pathLength + 1);
    }

    private void Turn(float yaw, float rate) => Yaw += Geo.Delta(Yaw, yaw) * Math.Min(1, rate);

    private void Friction(float perSecond) { float k = Mathf.Exp(-perSecond * Dt); Vel.X *= k; Vel.Z *= k; }

    private void UpdateState()
    {
        float speed = Def.Speed * (Team.Awakened ? 1.18f : 1), stick = Math.Min(1, _cmd.Move.Length());
        switch (State)
        {
            case FighterState.Idle: case FighterState.Run: case FighterState.Sprint: case FighterState.Skid: case FighterState.Guard: case FighterState.Charge:
                Locomotion(speed, stick); break;
            case FighterState.Jump: case FighterState.Fall:
                if (stick > .15f) { float s = speed * .9f; Vel.X = Mathf.Lerp(Vel.X, _cmd.Move.X * s, .07f); Vel.Z = Mathf.Lerp(Vel.Z, _cmd.Move.Y * s, .07f); }
                Turn(stick > .3f ? Mathf.Atan2(_cmd.Move.X, _cmd.Move.Y) : AngleToFoe, .13f); Friction(.5f);
                if (State == FighterState.Jump && Vel.Y < 0 && (!Anim.Playing || Frame > 24)) { Anim.Stop(); State = FighterState.Fall; }
                break;
            case FighterState.NinjaMove: UpdateNinja(); break;
            case FighterState.ChakraDash: UpdateDash(); break;
            case FighterState.BackDash: Friction(3.5f); Turn(AngleToFoe, .4f); if (Frame >= 17) { Vel *= .3f; Settle(); } break;
            case FighterState.Attack: case FighterState.TiltAttack: case FighterState.AirAttack: case FighterState.Grab: UpdateAttack(); break;
            case FighterState.Throw: UpdateThrow(); break;
            case FighterState.Shuriken:
                Friction(8); if (Frame == 7) World.ThrowShuriken(this, _duration == 1);
                if (Frame >= 20) Settle();
                break;
            case FighterState.JutsuCast:
                Friction(12); if (Frame < 20) Turn(AngleToFoe, .5f);
                if (Frame == 21) World.FireJutsu(this);
                if (Frame >= 46) Settle();
                break;
            case FighterState.UltimateRush: UpdateRush(); break;
            case FighterState.CounterStance: Friction(14); Turn(AngleToFoe, .3f); if (Frame >= 32) Settle(); break;
            case FighterState.Hitstun: Friction(7); if (Frame >= _duration) Settle(); break;
            case FighterState.GuardBreak: Friction(7); if (Frame >= _duration) Settle(); break;
            case FighterState.Juggle: Friction(1); break;
            case FighterState.Blowback: Friction(.35f); break;
            case FighterState.WallSplat:
                Vel = Frame < 26 || Grounded ? default : new Vector3(0, -3, 0);
                if (Frame >= _duration) { Pos.Y = 0; Grounded = true; Enter(FighterState.Knockdown, 24, new PoseKey(0, "down", 7)); }
                break;
            case FighterState.Knockdown:
                Friction(6); if (Frame >= _duration) { Enter(FighterState.Getup, 17, new PoseKey(0, "tuck", 7), new PoseKey(6, "land", 9)); Invuln = 26; }
                break;
            case FighterState.Getup: Friction(10); if (Frame >= 17) Enter(FighterState.Idle); break;
            case FighterState.AirRecovery: Friction(1); if (Grounded && Frame > 8 || Frame > 40) Settle(); break;
            case FighterState.AwakenCut: UpdateAwaken(); break;
            case FighterState.KO: Friction(Grounded ? 6 : .3f); break;
        }
    }

    private void Locomotion(float speed, float stick)
    {
        if (_cmd.GuardHeld && !_cmd.ChargeHeld)
        {
            if (State != FighterState.Guard) { PerfectReady = _guardCooldown == 0; Enter(FighterState.Guard, 0, new PoseKey(0, "guard", 4)); }
            Turn(AngleToFoe, .25f); Friction(10);
            if (stick > .3f) { Vel.X = _cmd.Move.X * 1.8f; Vel.Z = _cmd.Move.Y * 1.8f; }
            return;
        }
        if (_cmd.ChargeHeld && (Team.Chakra < 100 || CanAwaken))
        {
            if (State != FighterState.Charge) { Enter(FighterState.Charge, 0, new PoseKey(0, "charge", 9), new PoseKey(18, "chargeUp", 22)); _chargeFrames = 0; }
            Team.Gain(.5f * Team.Buffs.ChakraRate); _chargeFrames++; Friction(12); Turn(AngleToFoe, .1f);
            if (CanAwaken && _chargeFrames > 20) StartAwakening();
            return;
        }
        if (State is FighterState.Guard or FighterState.Charge) Enter(FighterState.Idle);
        if (State == FighterState.Skid)
        {
            Friction(6.5f); if (Frame >= 13 || stick > .5f && Frame > 6) Enter(FighterState.Idle);
            return;
        }
        if (stick < .15f)
        {
            if (State == FighterState.Sprint) { StartSkid(); return; }
            if (State != FighterState.Idle) Enter(FighterState.Idle);
            Friction(13); Turn(AngleToFoe, .2f); Bank = Mathf.Lerp(Bank, 0, .2f); return;
        }
        float dir = Mathf.Atan2(_cmd.Move.X, _cmd.Move.Y); bool walk = stick < .62f && Distance < 8;
        if (State == FighterState.Sprint && Math.Abs(Geo.Delta(Mathf.Atan2(Vel.X, Vel.Z), dir)) > 2.1f) { StartSkid(); return; }
        _runFrames = walk ? 0 : _runFrames + 1;
        if (State == FighterState.Idle) { int keep = _runFrames; Enter(FighterState.Run); _runFrames = keep; }
        if (State == FighterState.Sprint && walk) Enter(FighterState.Run);
        if (State == FighterState.Run && _runFrames >= 30) { Enter(FighterState.Sprint); World.Emit(new(EvKind.SprintStart, this, Pos: Pos, Dir: Vel)); }
        bool sprint = State == FighterState.Sprint;
        float top = speed * stick * (sprint ? 1.42f : 1), accel = sprint ? .16f : .3f;
        Vel.X = Mathf.Lerp(Vel.X, Mathf.Sin(dir) * top, accel); Vel.Z = Mathf.Lerp(Vel.Z, Mathf.Cos(dir) * top, accel);
        _strafe = walk ? Geo.Delta(AngleToFoe, dir) : 0; if (Math.Abs(_strafe) < .5f) _strafe = 0;
        Bank = Mathf.Lerp(Bank, Mathf.Clamp(Geo.Delta(Yaw, dir) * -.9f, -.5f, .5f), .2f);
        Turn(_strafe != 0 ? AngleToFoe : dir, .28f);
        float before = _phase; _phase += Geo.Flat(Vel).Length() * 1.5f * Dt / (sprint ? 1.12f : 1);
        if (Mathf.FloorToInt(before / Mathf.Pi) != Mathf.FloorToInt(_phase / Mathf.Pi)) World.Emit(new(EvKind.Step, this, Pos: Pos, Dir: Vel, Power: sprint ? 1 : .4f));
    }

    private void StartSkid() { Enter(FighterState.Skid, 0, new PoseKey(0, "skid", 5)); World.Emit(new(EvKind.Skid, this, Pos: Pos, Dir: Vel)); }

    private void Integrate()
    {
        if (State is FighterState.UltimateCine or FighterState.Clash) { Vel = default; return; }
        if (State is FighterState.NinjaMove) { ClampToArena(false); return; } // placed on its arc
        if (Grounded) { Vel.Y = 0; Pos.Y = 0; }
        else if (State is FighterState.ChakraDash or FighterState.WallSplat) { }
        else if (_hover > 0) { if (State == FighterState.AirAttack && Frame > Move!.Startup || IsHurt) Vel.Y *= .875f; }
        else Vel.Y -= (IsHurt || State == FighterState.KO ? HurtGravity : Gravity) * Dt;
        Pos += Vel * Dt;
        if (Pos.Y <= 0 && !Grounded && Vel.Y <= 0) TouchGround();
        else if (Pos.Y < 0) Pos.Y = 0;
        ClampToArena(true);
    }

    private void TouchGround()
    {
        float vy = Vel.Y; Pos.Y = 0;
        if (State is FighterState.Juggle or FighterState.Blowback or FighterState.KO)
        {
            if (_bounce)
            {
                _bounce = false; World.Emit(new(EvKind.GroundImpact, this, Pos: Pos, Power: 1)); Vel = new(Vel.X * .4f, 8.4f, Vel.Z * .4f);
                if (State != FighterState.KO) Enter(FighterState.Juggle, 60, new PoseKey(0, "jug", 8));
                return;
            }
            if (vy < -9)
            {
                World.Emit(new(EvKind.GroundImpact, this, Pos: Pos, Power: Math.Min(1.2f, -vy / 17)));
                Vel = new(Vel.X * .55f, vy < -15 ? 4.6f : 3.2f, Vel.Z * .55f); Anim.Play(new PoseKey(Frame, "blown", 9)); return;
            }
            Grounded = true; Vel.Y = 0; World.Emit(new(EvKind.Land, this, Pos: Pos, Power: 1));
            if (State == FighterState.KO) Anim.Play(new PoseKey(Frame, "down", 8)); else Enter(FighterState.Knockdown, 28, new PoseKey(0, "down", 7));
            return;
        }
        Grounded = true; Vel.Y = 0; _jumps = 0; World.Emit(new(EvKind.Land, this, Pos: Pos, Power: .4f));
        if (State is FighterState.Jump or FighterState.Fall or FighterState.AirRecovery) Enter(FighterState.Idle);
    }

    private void ClampToArena(bool solid)
    {
        var flat = Geo.Flat(Pos); float r = flat.Length(); if (r <= CombatWorld.Radius) return;
        var n = flat / r; Pos.X = n.X * CombatWorld.Radius; Pos.Z = n.Z * CombatWorld.Radius; if (!solid) return;
        float outward = Vel.Dot(n); if (outward <= 0) return;
        if (State == FighterState.Blowback && outward > 6 && Foe.Team.WallSplats < 2)
        {
            Foe.Team.WallSplats++; Vel = default; Yaw = Mathf.Atan2(-n.X, -n.Z); if (Hp > 18) Hp -= 18;
            Hitstop = 8; Pos.Y = Math.Max(Pos.Y, .35f); Grounded = false;
            Enter(FighterState.WallSplat, 58, new PoseKey(0, "hitF", 4), new PoseKey(26, "hunch", 14)); World.Emit(new(EvKind.WallSplat, this, Foe, Chest, -n, 1));
        }
        else { Vel.X -= n.X * outward; Vel.Z -= n.Z * outward; }
    }

    private void Animate()
    {
        if (Anim.Playing) { Anim.Sequence(Frame, IsAttacking && Team.Awakened ? 1.15f : 1); return; }
        switch (State)
        {
            case FighterState.Run: case FighterState.Sprint:
                Anim.Toward(Anim.Run(Def.IdlePose, _phase, Bank, _strafe, Def.Bulk > 1.1f, State == FighterState.Sprint, Def.Blade), 26); break;
            case FighterState.Jump: Anim.Toward(PoseLibrary.Get("jump"), 14); break;
            case FighterState.Fall: Anim.Toward(PoseLibrary.Get("fall"), 12); break;
            case FighterState.Guard: Anim.Toward(PoseLibrary.Get("guard"), 24); break;
            default: Anim.Toward(Anim.Idle(Def.IdlePose, World.Time, Team.Index * 2), 11); break;
        }
    }
}
