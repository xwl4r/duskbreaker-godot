using Godot;

namespace Duskbreaker.Combat;

public enum FighterState
{
    Idle, Run, Sprint, Skid, NinjaMove, Jump, Fall, ChakraDash, BackDash, Attack, TiltAttack, AirAttack, Grab, Throw, JutsuCast,
    UltimateRush, UltimateCine, Guard, CounterStance, Hitstun, Juggle, Blowback, WallSplat, GuardBreak, Knockdown, AirRecovery,
    Getup, AwakenCut, KO, Charge, Shuriken, Clash,
}

public enum LaunchType { Ground, Launch, Blowback, Bounce, Slam, Trip }
public enum ImpactTier { Light, Medium, Heavy, Finisher }
public enum HitboxSocket { RightHand, LeftHand, RightFoot, LeftFoot, WeaponTip }
public enum ComboRoute { Neutral, Up, Down, Side }
public enum HitSound { Punch, Kick, Blade }
public enum MoveFx { None, Sand, Fire, Ice, Shadow, Lightning, Wind, Void }

/// <summary>A resolved player intention. Raw buttons become one of these in <see cref="CommandParser"/>; the AI emits them directly.</summary>
public enum Act
{
    None, Attack, Tilt, Jump, Dash, Shuriken, ChakraShuriken, Jutsu, Ultimate, Grab, Counter, Assist, Switch, Substitute,
}

[System.Flags]
public enum Btn
{
    None = 0, Attack = 1, Jump = 2, Throw = 4, Chakra = 8, Guard = 16, Assist = 32, Jutsu = 64, Ultimate = 128, Dash = 256, Pause = 512,
}

/// <summary>Raw input for one 60 Hz tick. <c>Move</c> is already in world space (x, z), <c>Stick</c> is the raw stick (y up).</summary>
public readonly record struct InputFrame(Vector2 Move, Vector2 Stick, Btn Held, Btn Pressed);

/// <summary>What a fighter is asked to do this tick.</summary>
public struct FighterCommand
{
    public Vector2 Move;
    public ComboRoute Route;
    public bool GuardHeld, ChargeHeld, AttackPressed;
    public Act Act;
}

public enum EvKind
{
    Hit, Block, PerfectGuard, GuardBreak, CounterTrigger, WallSplat, GroundImpact, Ko, Swing, Dash, NinjaMove, Jump, Land, Step,
    SprintStart, Skid, Substitute, ClashStart, ClashEnd, JutsuSeal, JutsuFire, Shuriken, ProjectileEnd, AwakenStart, AwakenBurst,
    AwakenEnd, UltCharge, UltCine, UltEnd, UltBlocked, AssistIn, AssistOut, Switch, Ukemi, FinisherName, CounterHit, NoChakra,
    NoSubs, NotReady, DriveReady, PhaseTwo, Say,
}

public readonly record struct CombatEvent(EvKind Kind, Fighter? A = null, Fighter? B = null, Vector3 Pos = default, Vector3 Dir = default,
    float Power = 0, ImpactTier Tier = ImpactTier.Light, MoveData? Move = null, string? Text = null);

/// <summary>Multipliers a run can change: survival cards and Eclipse's second phase.</summary>
public sealed class BuffSet
{
    public float ChakraRate = 1, Jutsu = 1, Attack = 1, MaxHp = 1, Leech, AssistCooldown = 1;
    public int MaxSubs = 4;
    public bool IronParry, FreeDash;
    public BuffSet Clone() => (BuffSet)MemberwiseClone();
}

/// <summary>Small deterministic generator, so a match replays identically from its seed and inputs.</summary>
public sealed class SimRandom(uint seed)
{
    private uint _s = seed == 0 ? 0x9E3779B9u : seed;
    public uint Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s; }
    public float Value() => (Next() & 0xFFFFFF) / 16777216f;
    public float Range(float a, float b) => a + (b - a) * Value();
    public int Int(int n) => (int)(Next() % (uint)n);
    public bool Chance(float p) => Value() < p;
}

public static class Geo
{
    public static float Angle(Vector3 from, Vector3 to) => Mathf.Atan2(to.X - from.X, to.Z - from.Z);
    public static Vector3 Forward(float yaw) => new(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
    public static Vector3 Flat(Vector3 v) => new(v.X, 0, v.Z);
    public static float Delta(float from, float to) => Mathf.AngleDifference(from, to);

    /// <summary>Shortest distance between segments ab and cd; <paramref name="onAb"/> is the closest point on ab.</summary>
    public static float SegmentDistance(Vector3 a, Vector3 b, Vector3 c, Vector3 d, out Vector3 onAb)
    {
        Vector3 d1 = b - a, d2 = d - c, r = a - c;
        float aa = d1.Dot(d1), e = d2.Dot(d2), f = d2.Dot(r), s, t;
        const float eps = 1e-7f;
        if (aa <= eps && e <= eps) { s = t = 0; }
        else if (aa <= eps) { s = 0; t = Mathf.Clamp(f / e, 0, 1); }
        else
        {
            float cc = d1.Dot(r);
            if (e <= eps) { t = 0; s = Mathf.Clamp(-cc / aa, 0, 1); }
            else
            {
                float bb = d1.Dot(d2), den = aa * e - bb * bb;
                s = den > eps ? Mathf.Clamp((bb * f - cc * e) / den, 0, 1) : 0;
                t = (bb * s + f) / e;
                if (t < 0) { t = 0; s = Mathf.Clamp(-cc / aa, 0, 1); }
                else if (t > 1) { t = 1; s = Mathf.Clamp((bb - cc) / aa, 0, 1); }
            }
        }
        onAb = a + d1 * s;
        return onAb.DistanceTo(c + d2 * t);
    }
}
