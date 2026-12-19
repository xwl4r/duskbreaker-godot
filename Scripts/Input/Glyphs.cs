using Duskbreaker.Combat;
using Duskbreaker.Core;
using Godot;

namespace Duskbreaker.Controls;

/// <summary>What to call a button on the device in the player's hands.</summary>
public static class Glyphs
{
    /// <summary>Changes whenever a button name could have changed (device, pad type, bindings); Loc.T keeps its cache by it.</summary>
    public static int Version { get; private set; }
    public static void Stale() => Version++;

    private static readonly string[] Ps = { "✕", "○", "□", "△", "Create", "PS", "Options", "L3", "R3", "L1", "R1", "↑", "↓", "←", "→", "Mic", "", "", "", "", "Touchpad" };
    private static readonly string[] Xb = { "A", "B", "X", "Y", "View", "Xbox", "Menu", "LS", "RS", "LB", "RB", "↑", "↓", "←", "→", "Share" };

    public static string Pad(int code) => code switch
    {
        PadMap.L2 => InputRouter.PlayStation ? "L2" : "LT", PadMap.R2 => InputRouter.PlayStation ? "R2" : "RT",
        _ => (InputRouter.PlayStation ? Ps : Xb) is var t && code >= 0 && code < t.Length && t[code].Length > 0 ? t[code] : $"#{code}",
    };

    private static readonly (string Mark, Btn Button, string Key)[] Marks = { ("a", Btn.Attack, "at"), ("c", Btn.Chakra, "ck"), ("j", Btn.Jump, "jp"), ("g", Btn.Guard, "gd"), ("s", Btn.Guard, "sw"), ("t", Btn.Throw, "th"), ("d", Btn.Dash, "ds"), ("u", Btn.Jutsu, "ju"), ("x", Btn.Ultimate, "ul") };

    public static string Inline(string mark)
    {
        foreach (var (m, b, key) in Marks) if (m == mark) return InputRouter.Device switch { InputDevice.Gamepad => $"({Pad(InputRouter.Pad[b])})", InputDevice.Keyboard => $"[{InputRouter.KeyName(b)}]", _ => $"«{Loc.T(key)}»" };
        return mark;
    }
}
