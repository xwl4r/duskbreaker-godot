using System.Linq;
using Godot;

namespace Duskbreaker.Combat;

public enum JutsuKind { SandFalcon, EmberBarrage, IceFangs, CrescentWave, ChainLightning, BladeCyclone, VoidFalcon }

/// <param name="Text">prefix of the i18n keys for name, title, jutsu, ultimate and description</param>
public sealed record FighterDef(int Index, string Id, string English, Color Element, float Scale, float Bulk, float Hp, float Speed, float Power,
    string IdlePose, string WinPose, bool Blade, JutsuKind Jutsu, string JutsuMove, MoveFx Fx, AiStyle Style, ComboKit Kit)
{
    public const int EclipseIndex = 6;
    public bool IsBoss => Index == EclipseIndex;
    public string NameKey => IsBoss ? "shadow" : $"f{Index}n";
    public string TitleKey => $"f{Index}t";
    public string JutsuKey => $"f{Index}j";
    public string UltimateKey => $"f{Index}u";
    public string AboutKey => $"f{Index}d";
    public string RouteKey(ComboRoute r) => $"c{Index}{"nuds"[(int)r]}";
    public string Portrait => $"res://img/{Id}.webp";
    public string Model => $"res://assets/models/{Id}.glb";
}

public enum AiStyle { Balanced, Rush, Defense, Flank, Range }

public static class Roster
{
    public static readonly FighterDef[] All =
    {
        new(0, "haitham", "Kael", new("ffb52e"), 1f, 1f, 1450, 10.2f, 1.09f, "idle", "winUp", false, JutsuKind.SandFalcon, "pSand", MoveFx.Sand, AiStyle.Balanced,
            new("jR jL hR nL leap kR bR fSandN", "jR eL lift", "sR hL leap nR tR fSandD", "kR jL tL kL tR fSandS", "aK aL aT aP zSand", "tiltSand", "dashKick")),
        new(1, "jamra", "Kaya", new("ff5a1c"), .96f, .88f, 1450, 11.2f, 1.18f, "idleF", "winUp", false, JutsuKind.EmberBarrage, "pFire", MoveFx.Fire, AiStyle.Rush,
            new("kR kL nR flKick tR handstand fFireN", "kL nR liftKick", "sL sR handstand heli fFireD", "tR tL bR kL kR fFireS", "aK aL aH aT zFire", "tiltFire", "dashKick")),
        new(2, "ghaith", "Torin", new("62d8ff"), 1.1f, 1.2f, 1450, 9.2f, .92f, "idleB", "win", false, JutsuKind.IceFangs, "pIce", MoveFx.Ice, AiStyle.Defense,
            new("jR hL eR hR butt fIceN", "nR eL liftElbow", "stomp tackle axe fIceD", "bR hL tackle lariat fIceS", "aP aQ aN aP zIce", "tiltIce", "dashTackle")),
        new(3, "layl", "Vane", new("b46cff"), 1f, .95f, 1410, 10.6f, 1.11f, "idleS", "winS", true, JutsuKind.CrescentWave, "pCrescent", MoveFx.Shadow, AiStyle.Flank,
            new("xR xL xT xLeap xU flStab xL fShadowN", "xL xT liftBlade", "xW xT xD xS fShadowD", "xP xR xP xL fShadowS", "aX aY aU aZ zShadow", "tiltShadow", "dashStab")),
        new(4, "raad", "Zane", new("ff4f9a"), 1.04f, 1f, 1460, 10f, 1.09f, "idleS", "winS", true, JutsuKind.ChainLightning, "pBolt", MoveFx.Lightning, AiStyle.Range,
            new("xT xL xR xU kR xS fBoltN", "xR xT liftBlade", "xW flStab xD xLeap fBoltD", "xR xS kL xL xU fBoltS", "aX aU aY aZ zBolt", "tiltBolt", "dashStab")),
        new(5, "reem", "Mira", new("4dffb0"), .95f, .88f, 1430, 11.4f, 1.15f, "idleF", "winUp", false, JutsuKind.BladeCyclone, "pCyclone", MoveFx.Wind, AiStyle.Balanced,
            new("hR hL bR kL flRing tR bL fWindN", "kR hL liftKick", "sL heli hR leap fWindD", "tL bR tR hL fWindS", "aP aK aQ aH zWind", "tiltWind", "dashKick")),
        new(6, "eclipse", "Eclipse", new("8f55ff"), 1.04f, 1f, 1480, 10.6f, 1.07f, "idle", "win", true, JutsuKind.VoidFalcon, "pVoid", MoveFx.Void, AiStyle.Balanced,
            new("xU xR xD kR flClaw xP xS fVoidN", "xD nL liftBlade", "xW axe xLeap xU fVoidD", "xS xP tL xT fVoidS", "aU aX aT aY zVoid", "tiltVoid", "dashStab")),
    };

    public static FighterDef Get(string id) => All.First(d => d.Id == id);
}
