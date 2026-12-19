using System;
using System.Collections.Generic;
using Duskbreaker.Combat;
using Duskbreaker.Settings;
using Godot;

namespace Duskbreaker.Controls;

/// <summary>
/// Controller bindings and raw reading. Triggers count as pressed from the analog axis (0..1 or -1..1 pads) or from the digital button that
/// Android sends for L2/R2, whichever arrives.
/// </summary>
public sealed class PadMap
{
    public const int L2 = 100, R2 = 101;
    public const float TriggerPoint = .35f;
    public static readonly (Btn Button, string Key, int Default)[] Actions =
    {
        (Btn.Attack, "at", (int)JoyButton.X), (Btn.Jump, "jp", (int)JoyButton.A), (Btn.Throw, "th", (int)JoyButton.B), (Btn.Chakra, "ck", (int)JoyButton.Y), (Btn.Guard, "gd", (int)JoyButton.RightShoulder),
        (Btn.Assist, "sp", (int)JoyButton.LeftShoulder), (Btn.Jutsu, "ju", L2), (Btn.Ultimate, "ul", R2), (Btn.Dash, "ds", (int)JoyButton.RightStick), (Btn.Pause, "pause", (int)JoyButton.Start),
    };
    private readonly Dictionary<Btn, int> _code = new();
    private static readonly HashSet<(int Device, int Axis)> Signed = new();

    public int this[Btn b] => _code[b];

    public void Load() { foreach (var (b, key, d) in Actions) _code[b] = GameSettings.File.GetValue("pad", key, d).AsInt32(); Glyphs.Stale(); }
    public void Reset() { foreach (var (b, _, d) in Actions) _code[b] = d; Store(); }

    /// <summary>Gives a button to an action; whatever held it before takes the old one, so nothing is left unbound.</summary>
    public void Bind(Btn b, int code) { int old = _code[b]; foreach (var (other, _, _) in Actions) if (other != b && _code[other] == code) _code[other] = old; _code[b] = code; Store(); }
    private void Store() { Glyphs.Stale(); foreach (var (b, key, _) in Actions) GameSettings.File.SetValue("pad", key, _code[b]); GameSettings.Save(); }

    /// <summary>Pulls are 0..1 whatever range the pad reports. A pad that ever rests below zero uses -1..1.</summary>
    public static float Normalize(int device, int axis, float v) { if (v < -.2f) Signed.Add((device, axis)); return Signed.Contains((device, axis)) ? (v + 1) * .5f : Math.Max(0, v); }

    public static float Trigger(int device, int code) { var axis = code == L2 ? JoyAxis.TriggerLeft : JoyAxis.TriggerRight; return Normalize(device, (int)axis, Input.GetJoyAxis(device, axis)); }

    public static bool Down(int device, int code)
    {
        if (code is L2 or R2) return Trigger(device, code) > TriggerPoint || DigitalTriggers && Input.IsJoyButtonPressed(device, (JoyButton)(code == L2 ? 15 : 16));
        if (code is >= 11 and <= 14) return Input.IsJoyButtonPressed(device, (JoyButton)code) || Hat(device, code);
        return Input.IsJoyButtonPressed(device, (JoyButton)code);
    }

    /// <summary>Godot's Android input sends KEYCODE_BUTTON_L2/R2 as buttons 15 and 16; elsewhere those numbers are the mic button and a paddle.</summary>
    public static readonly bool DigitalTriggers = OS.HasFeature("android");

    // some pads send the D-pad as two extra axes
    private static bool Hat(int device, int code) => code switch { 11 => Input.GetJoyAxis(device, (JoyAxis)7) < -.5f, 12 => Input.GetJoyAxis(device, (JoyAxis)7) > .5f, 13 => Input.GetJoyAxis(device, (JoyAxis)6) < -.5f, _ => Input.GetJoyAxis(device, (JoyAxis)6) > .5f };

    public static Vector2 Stick(int device)
    {
        var s = new Vector2(Input.GetJoyAxis(device, JoyAxis.LeftX), -Input.GetJoyAxis(device, JoyAxis.LeftY)); float l = s.Length(); s = l < .22f ? default : s / l * Math.Min(1, (l - .22f) / .7f);
        var d = new Vector2((Down(device, 14) ? 1 : 0) - (Down(device, 13) ? 1 : 0), (Down(device, 11) ? 1 : 0) - (Down(device, 12) ? 1 : 0)); return d != default ? d.Normalized() : s;
    }

    // ---------------------------------------------------------------- DualSense and DualShock on Android
    public const int Layouts = 3;
    /// <summary>
    /// Android names a controller, it does not give an SDL id, so Godot builds the id from the first 16 letters of the name. The three layouts cover
    /// the ways phones expose a Sony pad: 0 the vendor key layout, 1 the plain kernel driver (□/△ swapped, triggers on axes 2 and 5), 2 bare HID order.
    /// </summary>
    private static readonly string[] Maps =
    {
        "a:b0,b:b1,x:b2,y:b3,back:b4,guide:b5,start:b6,leftstick:b7,rightstick:b8,leftshoulder:b9,rightshoulder:b10,dpup:b11,dpdown:b12,dpleft:b13,dpright:b14,leftx:a0,lefty:a1,rightx:a2,righty:a3,lefttrigger:a4,righttrigger:a5",
        "a:b0,b:b1,x:b3,y:b2,back:b4,guide:b5,start:b6,leftstick:b7,rightstick:b8,leftshoulder:b9,rightshoulder:b10,dpup:b11,dpdown:b12,dpleft:b13,dpright:b14,leftx:a0,lefty:a1,rightx:a3,righty:a4,lefttrigger:a2,righttrigger:a5",
        "a:b1,b:b17,x:b0,y:b2,back:b15,guide:b5,start:b16,leftstick:b4,rightstick:b6,leftshoulder:b3,rightshoulder:b18,lefttrigger:b9,righttrigger:b10,dpup:b11,dpdown:b12,dpleft:b13,dpright:b14,leftx:a0,lefty:a1,rightx:a2,righty:a3",
    };
    private static readonly string[] Names = { "DualSense Wireless Controller", "DualSense Edge Wireless Controller", "Sony Interactive Entertainment DualSense Wireless Controller", "Sony Interactive Entertainment Wireless Controller", "Sony Computer Entertainment Wireless Controller", "PS5 Controller", "PS4 Controller", "Wireless Controller" };
    // SDL ids of DualSense (0ce6), DualSense Edge (0df2) and DualShock 4 (05c4, 09cc) over Bluetooth
    private static readonly string[] SdlIds = { "050000004c050000e60c000000006800", "050000004c050000e60c0000fffe3f00", "050000004c050000e60c0000df870000", "050000004c050000f20d000000006800", "050000004c050000c405000000006800", "050000004c050000cc09000000006800", "050000004c050000cc090000fffe3f00" };

    public static string GuidOf(string name) { string s = ""; for (int i = 0; i < Math.Min(16, name.Length); i++) s += ((int)name[i]).ToString("x2"); return s; }

    public static void ApplyLayout(int layout)
    {
        if (!DigitalTriggers) return; // desktop Godot ships correct DualSense mappings
        foreach (var n in Names) Input.AddJoyMapping($"{GuidOf(n)},{n},{Maps[layout]},platform:Android,", true);
        foreach (var id in SdlIds) Input.AddJoyMapping($"{id},Sony Controller,{Maps[layout]},platform:Android,", true);
    }

    public static bool IsPlayStation(string name) { foreach (var k in new[] { "dualsense", "dualshock", "ps5", "ps4", "sony", "wireless controller", "playstation" }) if (name.Contains(k, StringComparison.OrdinalIgnoreCase)) return !name.Contains("xbox", StringComparison.OrdinalIgnoreCase); return false; }
}
