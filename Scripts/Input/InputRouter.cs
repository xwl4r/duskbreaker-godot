using System;
using Duskbreaker.Combat;
using Duskbreaker.Settings;
using Godot;

namespace Duskbreaker.Controls;

public enum InputDevice { Keyboard, Gamepad, Touch }

/// <summary>Merges keyboard, controller and touch into one frame of input per tick, and knows which device was used last.</summary>
public partial class InputRouter : Node
{
    public static readonly PadMap Pad = new();
    public static InputDevice Device { get; private set; } = InputDevice.Keyboard;
    public static bool PlayStation { get; private set; }
    public static int PadId { get; private set; } = -1;
    public static string PadName => PadId >= 0 ? Input.GetJoyName(PadId) : "";
    public static event Action? DeviceChanged;
    /// <summary>true when a controller was plugged in or paired, false when it was lost.</summary>
    public static event Action<bool>? PadConnected;
    public static InputRouter? Instance { get; private set; }

    private static readonly (Btn Button, Key Key)[] Keyboard = { (Btn.Attack, Key.J), (Btn.Jump, Key.K), (Btn.Throw, Key.L), (Btn.Chakra, Key.I), (Btn.Guard, Key.Shift), (Btn.Assist, Key.E), (Btn.Jutsu, Key.N), (Btn.Ultimate, Key.M), (Btn.Dash, Key.Space), (Btn.Pause, Key.Escape) };
    private Btn _was, _latched, _touchHeld, _touchPressed; private Vector2 _touchStick;

    public static string KeyName(Btn b) { foreach (var (x, k) in Keyboard) if (x == b) return k == Key.Escape ? "Esc" : k.ToString(); return "?"; }

    public override void _Ready()
    {
        Instance = this; ProcessMode = ProcessModeEnum.Always; Pad.Load(); PadMap.ApplyLayout(Layout);
        if (DisplayServer.IsTouchscreenAvailable()) Device = InputDevice.Touch;
        Input.JoyConnectionChanged += OnJoy; foreach (int id in Input.GetConnectedJoypads()) Adopt(id);
    }

    public override void _ExitTree() { Input.JoyConnectionChanged -= OnJoy; if (Instance == this) Instance = null; }

    public static int Layout { get => Math.Clamp(GameSettings.File.GetValue("pad", "layout", 0).AsInt32(), 0, PadMap.Layouts - 1); set { GameSettings.File.SetValue("pad", "layout", value); GameSettings.Save(); PadMap.ApplyLayout(value); } }

    private static void Adopt(int id) { Glyphs.Stale(); PadId = id; PlayStation = PadMap.IsPlayStation(Input.GetJoyName(id)); }

    private void OnJoy(long device, bool connected)
    {
        if (connected) { Adopt((int)device); Use(InputDevice.Gamepad); PadConnected?.Invoke(true); return; }
        if (device != PadId) return;
        PadId = -1; foreach (int id in Input.GetConnectedJoypads()) Adopt(id);
        if (PadId < 0) { Use(DisplayServer.IsTouchscreenAvailable() ? InputDevice.Touch : InputDevice.Keyboard); PadConnected?.Invoke(false); }
    }

    private static void Use(InputDevice d) { if (Device == d) return; Glyphs.Stale(); Device = d; DeviceChanged?.Invoke(); }

    public override void _Input(InputEvent e)
    {
        switch (e)
        {
            case InputEventScreenTouch or InputEventScreenDrag: Use(InputDevice.Touch); break;
            case InputEventKey { Pressed: true, Echo: false } k: Use(InputDevice.Keyboard); foreach (var (b, key) in Keyboard) if (k.PhysicalKeycode == key) _latched |= b; break;
            case InputEventJoypadButton { Pressed: true } j: Own(j.Device); foreach (var (b, _, _) in PadMap.Actions) if (Pad[b] == (int)j.ButtonIndex) _latched |= b; break;
            case InputEventJoypadMotion m when Math.Abs(m.AxisValue) > .5f && !(m.Axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight && m.AxisValue < 0): Own(m.Device); break;
        }
    }

    private static void Own(int device) { if (device != PadId) { Adopt(device); DeviceChanged?.Invoke(); } Use(InputDevice.Gamepad); }

    /// <summary>The on-screen controls report here.</summary>
    public void Touch(Vector2 stick, Btn held, Btn pressed) { _touchStick = stick; _touchHeld = held; _touchPressed |= pressed; }

    /// <summary>Input for one tick. The camera axes turn the stick into world movement.</summary>
    public InputFrame Read(Vector3 right, Vector3 forward)
    {
        var held = _touchHeld; var stick = _touchStick;
        foreach (var (b, k) in Keyboard) if (Input.IsPhysicalKeyPressed(k)) held |= b;
        var keys = new Vector2((Down(Key.D, Key.Right) ? 1 : 0) - (Down(Key.A, Key.Left) ? 1 : 0), (Down(Key.W, Key.Up) ? 1 : 0) - (Down(Key.S, Key.Down) ? 1 : 0)); if (keys != default) stick = keys.Normalized();
        if (PadId >= 0) { foreach (var (b, _, _) in PadMap.Actions) if (PadMap.Down(PadId, Pad[b])) held |= b; var s = PadMap.Stick(PadId); if (s.LengthSquared() > stick.LengthSquared()) stick = s; }
        var pressed = held & ~_was | _latched & ~_was | _touchPressed; _was = held; _latched = _touchPressed = Btn.None;
        var w = right * stick.X + forward * stick.Y; return new InputFrame(new(w.X, w.Z), stick, held, pressed);
        static bool Down(Key a, Key b) => Input.IsPhysicalKeyPressed(a) || Input.IsPhysicalKeyPressed(b);
    }

    /// <summary>Forgets presses made while a menu was open.</summary>
    public void Flush() { _latched = _touchPressed = Btn.None; _was = (Btn)~0; }

    public static void Rumble(float weak, float strong, float seconds)
    {
        if (!GameSettings.Vibration) return; float k = GraphicsSettings.Motion;
        if (Device == InputDevice.Gamepad && PadId >= 0) Input.StartJoyVibration(PadId, weak * k, strong * k, seconds); else if (Device == InputDevice.Touch) Input.VibrateHandheld((int)(seconds * 1000 * Math.Min(1, weak + strong) * k));
    }
}
