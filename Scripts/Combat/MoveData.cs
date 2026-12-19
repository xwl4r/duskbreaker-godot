using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Duskbreaker.Combat;

/// <summary>Frame data of one move. All timings are whole frames at 60 Hz.</summary>
public sealed record MoveData
{
    public required string Id { get; init; }
    public int Startup { get; init; } = 7;
    public int Active { get; init; } = 3;
    public int Recovery { get; init; } = 16;
    /// <summary>First frame the move may be cancelled into the next hit of the string.</summary>
    public int CancelFrame { get; init; } = 13;
    public int Hitstun { get; init; } = 32;
    public int Blockstun { get; init; } = 14;
    public int Hitstop { get; init; } = 3;
    public float Damage { get; init; } = 16;
    public float GuardDamage { get; init; } = 7;
    /// <summary>X sideways, Y up, Z away from the attacker (m/s).</summary>
    public Vector3 KnockbackVector { get; init; } = new(0, 0, 3);
    public LaunchType LaunchType { get; init; } = LaunchType.Ground;
    public ImpactTier ImpactTier { get; init; } = ImpactTier.Light;
    public HitboxSocket HitboxSocket { get; init; } = HitboxSocket.RightHand;

    public float Reach { get; init; } = 1.5f;
    public float Radius { get; init; } = .42f;
    /// <summary>Extra hits after the first, <see cref="HitGap"/> frames apart.</summary>
    public int ExtraHits { get; init; }
    public int HitGap { get; init; } = 4;
    public string Windup { get; init; } = "wJabR";
    public string Strike { get; init; } = "jabR";
    public string? Follow { get; init; }
    public float StrikeFrames { get; init; } = 4;
    public float SpinY { get; init; }
    public float SpinX { get; init; }
    public float Hop { get; init; }
    public bool Air { get; init; }
    public bool Finisher { get; init; }
    public bool PassThrough { get; init; }
    public bool Blink { get; init; }
    public bool Armor { get; init; }
    public bool BreaksGuard { get; init; }
    public bool Pull { get; init; }
    public bool Slash => Sound == HitSound.Blade;
    public HitSound Sound { get; init; } = HitSound.Punch;
    public MoveFx Fx { get; init; }

    public int LastHitFrame => Startup + ExtraHits * HitGap;
    public int Total => LastHitFrame + Active + Recovery;
}

/// <summary>Every move in the game, built once. Pose names refer to assets/data/poses.json.</summary>
public static class MoveLibrary
{
    private static readonly Dictionary<string, MoveData> All = new();
    public static IReadOnlyDictionary<string, MoveData> Moves => All;
    public static MoveData Get(string id) => All[id];

    private const HitboxSocket RH = HitboxSocket.RightHand, LH = HitboxSocket.LeftHand, RF = HitboxSocket.RightFoot, LF = HitboxSocket.LeftFoot, WT = HitboxSocket.WeaponTip;

    private static void Add(MoveData m)
    {
        // hitstop and blockstun follow the impact tier unless a move overrides them
        int stop = m.ImpactTier switch { ImpactTier.Light => 3, ImpactTier.Medium => 5, ImpactTier.Heavy => 8, _ => 12 };
        All.Add(m.Id, m.Hitstop == 3 ? m with { Hitstop = stop } : m);
    }

    private static HitSound SoundOf(HitboxSocket s) => s switch { WT => HitSound.Blade, RF or LF => HitSound.Kick, _ => HitSound.Punch };

    private static MoveData L(string id, string w, string s, HitboxSocket sock, float dmg = 16, ImpactTier tier = ImpactTier.Light) => new()
    {
        Id = id, Windup = w, Strike = s, HitboxSocket = sock, Damage = dmg, ImpactTier = tier, Sound = SoundOf(sock),
        Reach = sock switch { WT => 2.0f, RF or LF => 1.65f, _ => 1.5f }, Radius = sock == WT ? .5f : .42f, GuardDamage = dmg * .42f,
    };

    private static MoveData Fin(string id, string w, string s, HitboxSocket sock, MoveFx fx, LaunchType type = LaunchType.Blowback) =>
        L(id, w, s, sock, 56, ImpactTier.Finisher) with
        {
            Startup = 12, Active = 4, Recovery = 22, CancelFrame = 34, Finisher = true, Fx = fx, LaunchType = type, Radius = .65f, GuardDamage = 26, Blockstun = 20,
            Reach = sock == WT ? 2.15f : 1.85f, StrikeFrames = 5,
            KnockbackVector = type switch { LaunchType.Bounce => new(0, -16, 5), LaunchType.Slam => new(0, -20, 3), _ => new(0, 6.5f, 17) },
        };

    private static MoveData Launcher(string id, string w, string s, HitboxSocket sock) => L(id, w, s, sock, 26, ImpactTier.Medium) with
    { Startup = 9, CancelFrame = 17, LaunchType = LaunchType.Launch, KnockbackVector = new(0, 12.2f, .8f), Hitstun = 60, Radius = .55f };

    private static MoveData Aerial(string id, string w, string s, HitboxSocket sock) => L(id, w, s, sock, 17) with
    { Air = true, Startup = 7, CancelFrame = 13, Reach = sock == WT ? 2.1f : 1.8f, Radius = .6f, KnockbackVector = new(0, 2.4f, .7f), Hitstun = 44 };

    private static MoveData AirEnd(string id, string w, string s, HitboxSocket sock, MoveFx fx) => Fin(id, w, s, sock, fx, LaunchType.Slam) with
    { Air = true, Startup = 10, Radius = .75f, Reach = sock == WT ? 2.2f : 2.0f };

    private static MoveData Flurry(string id, string w, string s, string alt, HitboxSocket sock, int hits) => L(id, w, s, sock, 7) with
    { Startup = 6, ExtraHits = hits - 1, HitGap = 4, Follow = alt, CancelFrame = 6 + (hits - 1) * 4 + 5, Hitstop = 1, KnockbackVector = new(0, 0, 1.2f), StrikeFrames = 3, GuardDamage = 3 };

    static MoveLibrary()
    {
        const ImpactTier med = ImpactTier.Medium, heavy = ImpactTier.Heavy;
        const LaunchType trip = LaunchType.Trip;
        // ---- fists
        Add(L("jR", "wJabR", "jabR", RH)); Add(L("jL", "wJabL", "jabL", LH));
        Add(L("pR", "wJabR", "palmR", RH, 19, med)); Add(L("pL", "wJabL", "palmL", LH, 19, med));
        Add(L("hR", "wHookR", "hookR", RH, 18) with { Startup = 8, CancelFrame = 14 }); Add(L("hL", "wHookL", "hookL", LH, 18) with { Startup = 8, CancelFrame = 14 });
        Add(L("eR", "wElb", "elbow", RH, 20, med) with { Startup = 8, CancelFrame = 15, Reach = 1.35f, Radius = .55f }); Add(L("eL", "wElbL", "elbowL", LH, 20, med) with { Startup = 8, CancelFrame = 15, Reach = 1.35f, Radius = .55f });
        Add(L("bR", "wBackR", "backR", RH, 20, med) with { Startup = 9, CancelFrame = 16, SpinY = -1, StrikeFrames = 7, Radius = .5f }); Add(L("bL", "wBackL", "backL", LH, 20, med) with { Startup = 9, CancelFrame = 16, SpinY = 1, StrikeFrames = 7, Radius = .5f });
        Add(L("butt", "wButt", "butt", RH, 24, heavy) with { Startup = 10, CancelFrame = 19, Reach = 1.25f, Radius = .7f }); Add(L("tackle", "wElb", "tackleR", RH, 26, heavy) with { Startup = 10, CancelFrame = 19, Reach = 1.4f, Radius = .7f });
        Add(L("lariat", "wHookR", "hookR", RH, 25, heavy) with { Startup = 11, CancelFrame = 20, SpinY = 1, StrikeFrames = 9, Reach = 1.6f, Radius = .55f });
        // ---- legs
        Add(L("nR", "wKickR", "kneeR", RF, 18, med) with { Reach = 1.3f, Hop = .1f, Radius = .6f }); Add(L("nL", "wKickL", "kneeL", LF, 18, med) with { Reach = 1.3f, Hop = .1f, Radius = .6f });
        Add(L("kR", "wKickR", "kickR", RF, 17) with { Startup = 8, CancelFrame = 14, Radius = .55f }); Add(L("kL", "wKickL", "kickL", LF, 17) with { Startup = 8, CancelFrame = 14, Radius = .55f });
        Add(L("sR", "wSweepR", "sweepR", RF, 18) with { Startup = 8, CancelFrame = 15, LaunchType = trip, Hitstun = 38, Radius = .55f }); Add(L("sL", "wSweepL", "sweepL", LF, 18) with { Startup = 8, CancelFrame = 15, LaunchType = trip, Hitstun = 38, Radius = .55f });
        Add(L("tR", "wKickR", "spinK", RF, 21, med) with { Startup = 9, CancelFrame = 17, SpinY = 1, StrikeFrames = 8, Hop = .35f, Radius = .6f }); Add(L("tL", "wKickL", "spinKL", LF, 21, med) with { Startup = 9, CancelFrame = 17, SpinY = -1, StrikeFrames = 8, Hop = .35f, Radius = .6f });
        Add(L("axe", "wAxeR", "axeR", RF, 23, heavy) with { Startup = 11, CancelFrame = 19, Radius = .6f }); Add(L("stomp", "wSweepL", "stomp", LF, 21, heavy) with { Startup = 11, CancelFrame = 19, LaunchType = trip, Hitstun = 40, Reach = 1.6f, Radius = .9f, Fx = MoveFx.Ice });
        Add(L("handstand", "wSweepR", "hsK", RF, 14, med) with { Startup = 9, ExtraHits = 1, HitGap = 6, CancelFrame = 22, Radius = .75f }); Add(L("heli", "hsK", "heli", RF, 11) with { Startup = 8, ExtraHits = 2, HitGap = 6, CancelFrame = 26, SpinY = 2, StrikeFrames = 20, Radius = .8f });
        Add(L("leap", "tuck", "sweepR", RF, 22, med) with { Startup = 15, CancelFrame = 22, Hop = .85f, LaunchType = trip, Hitstun = 40, Reach = 1.7f, Radius = .6f });
        // ---- blades
        Add(L("xR", "slR0", "slR1", WT, 16)); Add(L("xL", "slL0", "slL1", WT, 16));
        Add(L("xU", "slU0", "slU1", WT, 18, med) with { Startup = 8, CancelFrame = 14 }); Add(L("xD", "slD0", "slD1", WT, 20, med) with { Startup = 9, CancelFrame = 15 });
        Add(L("xT", "wStab", "stab", WT, 17) with { Reach = 2.1f }); Add(L("xW", "wLowSl", "lowSl", WT, 18) with { Startup = 8, CancelFrame = 15, LaunchType = trip, Hitstun = 38 });
        Add(L("xS", "slR0", "spinSl", WT, 13, med) with { Startup = 8, ExtraHits = 1, HitGap = 7, CancelFrame = 22, SpinY = 1, StrikeFrames = 13, Hop = .2f });
        Add(L("xP", "wThru", "thru", WT, 21, med) with { Startup = 8, CancelFrame = 17, Reach = 2.4f, PassThrough = true, Radius = .8f });
        Add(L("xLeap", "tuck", "lowSl", WT, 22, med) with { Startup = 15, CancelFrame = 22, Hop = .9f, LaunchType = trip, Hitstun = 40 });
        // ---- flurries
        Add(Flurry("flJab", "wJabR", "jabR", "jabL", RH, 6)); Add(Flurry("flKick", "wKickR", "kickRh", "kickRl", RF, 6) with { Radius = .6f }); Add(Flurry("flHook", "wHookR", "hookR", "hookL", RH, 5) with { HitGap = 5, CancelFrame = 31, Damage = 10 });
        Add(Flurry("flRing", "wHookR", "hookR", "backL", RH, 6) with { Sound = HitSound.Blade, Reach = 1.7f, Radius = .55f }); Add(Flurry("flStab", "wStab", "stab", "stabB", WT, 6)); Add(Flurry("flClaw", "slR0", "slR1", "slL1", WT, 7));
        // ---- launchers
        Add(Launcher("lift", "wUp", "upper", RH)); Add(Launcher("liftKick", "wUp", "flipK", RF) with { Hop = .75f, Reach = 1.6f, StrikeFrames = 8, Radius = .75f }); Add(Launcher("liftBlade", "slU0", "slU1", WT)); Add(Launcher("liftElbow", "wElb", "upper", RH) with { Damage = 32, Radius = .65f });
        // ---- air
        Add(Aerial("aK", "wKickR", "airK", RF)); Add(Aerial("aL", "wKickL", "airKL", LF)); Add(Aerial("aT", "wKickR", "spinK", RF) with { SpinY = 1, StrikeFrames = 8 });
        Add(Aerial("aH", "hsK", "heli", RF) with { ExtraHits = 1, HitGap = 6, CancelFrame = 20, SpinY = 1, StrikeFrames = 14, Damage = 11, Radius = .8f }); Add(Aerial("aP", "wHookR", "hookR", RH)); Add(Aerial("aQ", "wHookL", "hookL", LH)); Add(Aerial("aN", "wKickR", "kneeR", RF) with { Radius = .7f });
        Add(Aerial("aX", "slR0", "slR1", WT)); Add(Aerial("aY", "slL0", "slL1", WT)); Add(Aerial("aU", "slU0", "slU1", WT)); Add(Aerial("aZ", "slR0", "spinSl", WT) with { ExtraHits = 1, HitGap = 6, CancelFrame = 20, SpinY = 1, StrikeFrames = 12, Damage = 12 });
        Add(AirEnd("zSand", "wAxeR", "axeR", RF, MoveFx.Sand) with { SpinX = 1, StrikeFrames = 8 }); Add(AirEnd("zFire", "wAxeR", "dive", RF, MoveFx.Fire) with { SpinX = 1, StrikeFrames = 8 }); Add(AirEnd("zIce", "wHam", "hammer", RH, MoveFx.Ice));
        Add(AirEnd("zShadow", "slD0", "slD1", WT, MoveFx.Shadow) with { SpinX = 1, StrikeFrames = 8 }); Add(AirEnd("zBolt", "slD0", "slD1", WT, MoveFx.Lightning)); Add(AirEnd("zWind", "hsK", "heli", RF, MoveFx.Wind) with { SpinY = 2, StrikeFrames = 14 }); Add(AirEnd("zVoid", "slU0", "slD1", WT, MoveFx.Void) with { SpinX = 1, StrikeFrames = 8 });
        Add(Aerial("dive", "jump", "dive", RF) with { Startup = 10, Damage = 34, ImpactTier = heavy, LaunchType = trip, KnockbackVector = new(0, 4, 4), Hitstun = 40, CancelFrame = 22, Radius = .75f });
        // ---- after a chakra dash
        Add(L("dashKick", "dash", "dashK", RF, 24, med) with { Startup = 8, CancelFrame = 15, Hop = .45f, Radius = .7f }); Add(L("dashTackle", "dash", "tackleR", RH, 28, heavy) with { Startup = 8, CancelFrame = 15, Radius = .75f }); Add(L("dashStab", "wThru", "stab", WT, 24, med) with { Startup = 8, CancelFrame = 15 });
        // ---- route finishers (neutral, down, side); the up route ends in the air string
        Add(Fin("fSandN", "wThr", "thrust", RH, MoveFx.Sand)); Add(Fin("fSandD", "wAxeR", "axeR", RF, MoveFx.Sand, LaunchType.Bounce) with { Hop = .5f, Startup = 14 }); Add(Fin("fSandS", "wKickR", "spinK", RF, MoveFx.Sand) with { SpinY = 1, Hop = .45f, StrikeFrames = 8 });
        Add(Fin("fFireN", "wClap", "clap", RH, MoveFx.Fire)); Add(Fin("fFireD", "wAxeR", "axeR", RF, MoveFx.Fire, LaunchType.Bounce) with { SpinX = 1, Hop = .7f, Startup = 14, StrikeFrames = 8 }); Add(Fin("fFireS", "wKickL", "spinKL", LF, MoveFx.Fire) with { SpinY = -1, Hop = .6f, StrikeFrames = 8 });
        Add(Fin("fIceN", "wHam", "pound", RH, MoveFx.Ice) with { Damage = 62, Radius = .9f }); Add(Fin("fIceD", "wHam", "hammer", RH, MoveFx.Ice, LaunchType.Bounce) with { Startup = 14, Damage = 62, Radius = .8f }); Add(Fin("fIceS", "wClap", "clap", RH, MoveFx.Ice) with { Startup = 13, Damage = 60 });
        Add(Fin("fShadowN", "wThru", "thru", WT, MoveFx.Shadow) with { PassThrough = true, Radius = .9f }); Add(Fin("fShadowD", "slD0", "slD1", WT, MoveFx.Shadow, LaunchType.Bounce) with { Hop = .4f }); Add(Fin("fShadowS", "slR0", "spinSl", WT, MoveFx.Shadow) with { SpinY = 2, Hop = .4f, StrikeFrames = 12 });
        Add(Fin("fBoltN", "slD0", "slD1", WT, MoveFx.Lightning) with { Hop = .5f }); Add(Fin("fBoltD", "wLowSl", "lowSl", WT, MoveFx.Lightning, LaunchType.Bounce) with { Hop = .7f, Startup = 14 }); Add(Fin("fBoltS", "slR0", "spinSl", WT, MoveFx.Lightning) with { SpinY = 2, StrikeFrames = 12 });
        Add(Fin("fWindN", "wClap", "clap", RH, MoveFx.Wind) with { Sound = HitSound.Blade }); Add(Fin("fWindD", "wSweepR", "heli", RF, MoveFx.Wind, LaunchType.Bounce) with { SpinY = 2, StrikeFrames = 16, Radius = .9f }); Add(Fin("fWindS", "wKickL", "spinKL", LF, MoveFx.Wind) with { SpinY = -1, Hop = .6f, StrikeFrames = 8 });
        Add(Fin("fVoidN", "slU0", "slD1", WT, MoveFx.Void) with { Hop = .5f, SpinY = 1, StrikeFrames = 9 }); Add(Fin("fVoidD", "wHam", "pound", RH, MoveFx.Void, LaunchType.Bounce) with { Radius = .9f }); Add(Fin("fVoidS", "wThru", "thru", WT, MoveFx.Void) with { PassThrough = true, Radius = .9f });
        // ---- tilt attacks (flick + attack), one per fighter
        Add(L("tiltSand", "wThru", "slashFeint", RH, 46, heavy) with { Strike = "hookR", Startup = 13, Recovery = 18, CancelFrame = 24, Blink = true, Fx = MoveFx.Sand, Hitstun = 44, Radius = .7f });
        Add(L("tiltFire", "wUp", "flipK", RF, 48, heavy) with { Startup = 9, Recovery = 22, CancelFrame = 23, LaunchType = LaunchType.Launch, KnockbackVector = new(0, 13, 1), Hop = 1.1f, Fx = MoveFx.Fire, Radius = 1.0f, StrikeFrames = 8, Hitstun = 60 });
        Add(L("tiltIce", "wElb", "tackleR", RH, 58, heavy) with { Startup = 16, Recovery = 22, CancelFrame = 30, Armor = true, BreaksGuard = true, Fx = MoveFx.Ice, Reach = 1.6f, Radius = .9f, Hitstun = 50, KnockbackVector = new(0, 0, 8) });
        Add(L("tiltShadow", "wStab", "slR1", WT, 44, heavy) with { Startup = 11, Recovery = 18, CancelFrame = 22, Blink = true, Fx = MoveFx.Shadow, Hitstun = 44 });
        Add(L("tiltBolt", "wStab", "stab", WT, 44, heavy) with { Startup = 10, Recovery = 18, CancelFrame = 21, Fx = MoveFx.Lightning, Reach = 3.2f, Radius = .8f, Hitstun = 62, KnockbackVector = new(0, 0, 1) });
        Add(L("tiltWind", "wClap", "hold", RH, 40, heavy) with { Startup = 12, Recovery = 16, CancelFrame = 22, Pull = true, Fx = MoveFx.Wind, Reach = 4.6f, Radius = 3.2f, Hitstun = 56, KnockbackVector = new(0, 0, -13) });
        Add(L("tiltVoid", "wThru", "spinSl", WT, 54, heavy) with { Startup = 13, Recovery = 20, CancelFrame = 26, PassThrough = true, SpinY = 1, StrikeFrames = 9, Fx = MoveFx.Void, Radius = 1.0f, Reach = 2.5f, Hitstun = 50, LaunchType = trip });
        // ---- shared
        Add(L("grab", "wThr", "thrust", RH, 34, heavy) with { Startup = 10, Active = 3, Recovery = 22, CancelFrame = 99, BreaksGuard = true, Radius = .6f, LaunchType = LaunchType.Blowback, KnockbackVector = new(0, 6, 13) });
        Add(L("counterBlast", "wThr", "palmR", RH, 46, ImpactTier.Finisher) with { Startup = 5, Recovery = 18, CancelFrame = 16, Radius = 1.4f, Reach = 2.4f, Hitstun = 84, KnockbackVector = new(0, 0, 6) });
        Add(L("dashHit", "dash", "dash", RH, 10) with { Startup = 1, KnockbackVector = new(0, 0, 1), Hitstun = 34 });
        // ---- projectiles and bursts reuse the same frame data
        Add(Proj("pStar", 9, ImpactTier.Light)); Add(Proj("pStarChakra", 20, med) with { Hitstun = 36 });
        Add(Proj("pSand", 96, ImpactTier.Finisher, MoveFx.Sand) with { LaunchType = LaunchType.Blowback, KnockbackVector = new(0, 7, 15) });
        Add(Proj("pFire", 34, med, MoveFx.Fire) with { Hitstun = 40 }); Add(Proj("pIce", 88, heavy, MoveFx.Ice) with { LaunchType = LaunchType.Launch, KnockbackVector = new(0, 12, 1) });
        Add(Proj("pCrescent", 88, heavy, MoveFx.Shadow) with { LaunchType = LaunchType.Blowback, KnockbackVector = new(0, 6, 14) }); Add(Proj("pBolt", 32, heavy, MoveFx.Lightning) with { Hitstun = 44 });
        Add(Proj("pCyclone", 13, ImpactTier.Light, MoveFx.Wind) with { KnockbackVector = new(0, 4, 0), LaunchType = LaunchType.Launch, Hitstun = 40 }); Add(Proj("pVoid", 102, ImpactTier.Finisher, MoveFx.Void) with { LaunchType = LaunchType.Bounce, KnockbackVector = new(0, -14, 5) });
        Add(Proj("burst", 24, heavy) with { LaunchType = LaunchType.Blowback, KnockbackVector = new(0, 6, 14) }); Add(Proj("clashWin", 64, ImpactTier.Finisher) with { LaunchType = LaunchType.Blowback, KnockbackVector = new(0, 6, 16) });
    }

    private static MoveData Proj(string id, float dmg, ImpactTier tier, MoveFx fx = MoveFx.None) => new()
    { Id = id, Damage = dmg, ImpactTier = tier, Fx = fx, GuardDamage = dmg * .35f, Hitstun = 30, KnockbackVector = new(0, 0, 2), Sound = HitSound.Punch };
}

/// <summary>The four combo routes, air string and specials of one fighter.</summary>
public sealed class ComboKit
{
    public readonly MoveData[] Neutral, Up, Down, Side, Air;
    public readonly MoveData Tilt, Dash;

    public ComboKit(string neutral, string up, string down, string side, string air, string tilt, string dash)
    {
        (Neutral, Up, Down, Side, Air) = (Parse(neutral), Parse(up), Parse(down), Parse(side), Parse(air));
        (Tilt, Dash) = (MoveLibrary.Get(tilt), MoveLibrary.Get(dash));
    }

    private static MoveData[] Parse(string s) => s.Split(' ').Select(MoveLibrary.Get).ToArray();
    public MoveData[] this[ComboRoute r] => r switch { ComboRoute.Up => Up, ComboRoute.Down => Down, ComboRoute.Side => Side, _ => Neutral };
    public IEnumerable<MoveData> Every() => Neutral.Concat(Up).Concat(Down).Concat(Side).Concat(Air).Append(Tilt).Append(Dash).Distinct();
}
