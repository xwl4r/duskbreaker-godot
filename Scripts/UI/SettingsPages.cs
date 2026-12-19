using System;
using System.Linq;
using Duskbreaker.Combat;
using Duskbreaker.Controls;
using Duskbreaker.Core;
using Duskbreaker.Settings;
using Godot;

namespace Duskbreaker.UI;

public partial class SettingsPage : Page
{
    private static readonly string[] Tabs = { "gfx", "audio", "ctl", "lang" }; private static int _tab; private bool _advanced; private Control? _tabButton;
    protected override float Shade => .58f;

    protected override void Build()
    {
        Header(Loc.T("set")); var tabs = Kit.Column(14); for (int i = 0; i < Tabs.Length; i++) { int t = i; var b = Kit.Button(Loc.T(Tabs[i]), () => { _tab = t; Rebuild(); }, 320, i == _tab); tabs.AddChild(b); if (i == _tab) First = _tabButton = b; }
        tabs.AddChild(Kit.Gap(h: 20)); tabs.AddChild(Kit.Button(Loc.T("about"), () => G.Open(new AboutPage()), 320)); var col = Kit.Column(10); switch (_tab) { case 0: Graphics(col); break; case 1: Sound(col); break; case 2: Controls(col); break; default: Languages(col); break; }
        AddChild(Kit.Row(34, tabs, Kit.Panel(Kit.Scroll(col))).At(.06f, 0, .94f, 1, 0, 140, 0, -40)); ((Control)GetChild(GetChildCount() - 1)).GetChild<Control>(1).SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    /// <summary>L1/R1 and Q/E change the tab from anywhere on the page, since Steppers and Levels keep left and right for themselves.</summary>
    public override void _UnhandledInput(InputEvent e)
    {
        int d = e switch { InputEventJoypadButton { Pressed: true } j => j.ButtonIndex == JoyButton.LeftShoulder ? -1 : j.ButtonIndex == JoyButton.RightShoulder ? 1 : 0, InputEventKey { Pressed: true, Echo: false } k => k.PhysicalKeycode == Key.Q ? -1 : k.PhysicalKeycode == Key.E ? 1 : 0, _ => 0 };
        if (d == 0 || !IsVisibleInTree()) return; GetViewport().SetInputAsHandled(); Audio.SfxManager.Play("ui_select"); _tab = (_tab + d + Tabs.Length) % Tabs.Length; Rebuild(); First = _tabButton;
    }

    private void Graphics(VBoxContainer col)
    {
        string[] presets = { Loc.T("g_low"), Loc.T("g_med"), Loc.T("g_high"), Loc.T("g_ultra"), Loc.T("g_custom") };
        col.AddChild(new Stepper(Loc.T("g_preset"), () => presets[(int)GraphicsSettings.Preset], d => { int p = (int)GraphicsSettings.Preset; GraphicsSettings.SetPreset((QualityPreset)(p == 4 ? d > 0 ? 0 : 3 : (p + d + 4) % 4)); Refresh(); }));
        col.AddChild(Stepper.Of(Loc.T("g_fpst"), GraphicsSettings.FpsChoices.Select(f => f.ToString()).ToArray(), () => GraphicsSettings.Fps, GraphicsSettings.SetFps));
        var adv = Kit.Button($"{(_advanced ? "▾" : Loc.Rtl ? "◂" : "▸")}  {Loc.T("adv")}", () => { _advanced = !_advanced; Rebuild(); }); col.AddChild(adv); if (!_advanced) return;
        foreach (var o in GraphicsSettings.Advanced) col.AddChild(Stepper.Of(Loc.T(o.LabelKey), o.Choices.Select(c => Loc.T(c)).ToArray(), o.Get, v => { o.Set(v); Refresh(); }));
    }
    private void Refresh() { foreach (var s in FindChildren("*", "Button", true, false)) if (s is Stepper t) t.QueueRedraw(); }

    private static void Sound(VBoxContainer col)
    {
        string[] names = { "master", "music", "sfx", "voice" }; for (int i = 0; i < 4; i++) { int b = i; col.AddChild(new Level(Loc.T(names[i]), () => GameSettings.Volumes[b], v => { GameSettings.Volumes[b] = v; GameSettings.Commit(); if (b == 3) Audio.VoiceManager.Say("haitham", "atk_light_1", Audio.VoiceManager.Priority.Attack); else if (b == 2) Audio.SfxManager.Play("hit_medium"); })); }
    }

    private void Controls(VBoxContainer col)
    {
        string[] onOff = { Loc.T("off"), Loc.T("on") }; void Put(Action a) { a(); GameSettings.Commit(); }
        col.AddChild(Stepper.Of(Loc.T("ctl"), new[] { Loc.T("csim"), Loc.T("cpro") }, () => GameSettings.TouchMode, v => Put(() => GameSettings.TouchMode = v))); col.AddChild(Stepper.Of(Loc.T("tsz"), new[] { Loc.T("tsS"), Loc.T("tsN"), Loc.T("tsL") }, () => GameSettings.TouchSize, v => Put(() => GameSettings.TouchSize = v)));
        col.AddChild(Stepper.Of(Loc.T("vib"), onOff, () => GameSettings.Vibration ? 1 : 0, v => Put(() => GameSettings.Vibration = v == 1))); col.AddChild(Stepper.Of(Loc.T("qte"), onOff, () => GameSettings.UltimateMash ? 1 : 0, v => Put(() => GameSettings.UltimateMash = v == 1)));
        col.AddChild(Kit.Button(Loc.T("ct_test"), () => G.Open(new ControllerPage())));
    }

    private static void Languages(VBoxContainer col)
    {
        var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill }; grid.AddThemeConstantOverride("h_separation", 26); grid.AddThemeConstantOverride("v_separation", 16); col.AddChild(grid);
        foreach (var (code, name) in Loc.Languages) { var b = Kit.Button(name, () => { GameSettings.Language = code; GameSettings.Commit(); Loc.Load(code); }, 280, code == Loc.Language); b.SizeFlagsHorizontal = SizeFlags.ExpandFill; grid.AddChild(b); }
    }
}

/// <summary>Live controller test and button remapping.</summary>
public partial class ControllerPage : Page
{
    private Btn _waiting; private float _left; private bool _armed; private Label _status = null!; private PadView _view = null!;
    protected override float Shade => .62f;

    protected override void Build()
    {
        Header(Loc.T("ct")); _status = Kit.Text("", 24, Kit.Dim, HorizontalAlignment.Center); _view = new PadView { CustomMinimumSize = new(640, 400) }; var left = Kit.Column(14, Kit.Text(Loc.T("ct_test"), 34, Kit.Gold, display: true), _status, _view);
        var right = Kit.Column(9, Kit.Text(Loc.T("ct_remap"), 34, Kit.Gold, display: true)); foreach (var (b, key, _) in PadMap.Actions) { var row = Kit.Button("", () => Wait(b), 560); row.Alignment = HorizontalAlignment.Left; row.CustomMinimumSize = new(560, 46); row.Text = $"{Loc.T(key)}   —   {(_waiting == b ? "…" : Glyphs.Pad(InputRouter.Pad[b]))}"; right.AddChild(row); if (_waiting == b) First = row; }
        right.AddChild(Kit.Button(Loc.T("ct_reset"), () => { InputRouter.Pad.Reset(); Rebuild(); }, 560)); if (OS.HasFeature("android")) right.AddChild(Stepper.Of(Loc.T("ct_layout"), new[] { "1", "2", "3" }, () => InputRouter.Layout, v => InputRouter.Layout = v));
        AddChild(Kit.Row(34, Kit.Panel(left, 720), Kit.Panel(Kit.Scroll(right), 640)).At(.5f, 0, .5f, 1, -700, 130, 700, -30));
    }

    private void Wait(Btn b) { if (InputRouter.PadId < 0) { G.Toast(Loc.T("ct_none")); return; } (_waiting, _left, _armed) = (b, 6, false); Rebuild(); }
    private void Stop() { _waiting = Btn.None; Rebuild(); InputRouter.Instance?.Flush(); }

    public override void _Process(double delta)
    {
        int id = InputRouter.PadId; _view.QueueRedraw(); _status.Text = _waiting != Btn.None ? Loc.T("ct_press", Loc.T(PadMap.Actions.First(a => a.Button == _waiting).Key)) : id < 0 ? Loc.T("ct_none") : InputRouter.PadName; if (_waiting == Btn.None) return;
        if ((_left -= (float)delta) <= 0 || id < 0) { Stop(); return; }
        bool any = false; foreach (int code in Enumerable.Range(0, 21).Where(c => !(PadMap.DigitalTriggers && c is 15 or 16)).Append(PadMap.L2).Append(PadMap.R2)) { if (!PadMap.Down(id, code)) continue; any = true; if (!_armed) break; InputRouter.Pad.Bind(_waiting, code); Audio.SfxManager.Play("ui_select"); Stop(); return; }
        if (!any) _armed = true; // the press that opened the prompt must be released first
    }
    // while waiting, controller buttons are only being captured
    public override void _Input(InputEvent e) { if (_waiting != Btn.None && e is InputEventJoypadButton or InputEventJoypadMotion && _waiting != Btn.None) GetViewport().SetInputAsHandled(); }
    public override void Back() { if (_waiting != Btn.None) Stop(); else base.Back(); }
}

/// <summary>A drawn controller whose parts light up as they are used.</summary>
public partial class PadView : Control
{
    public PadView() { MouseFilter = MouseFilterEnum.Ignore; LayoutDirection = LayoutDirectionEnum.Ltr; }
    public override void _Draw()
    {
        int id = InputRouter.PadId; var c = new Vector2(Size.X * .5f, 210); bool On(int code) => id >= 0 && PadMap.Down(id, code); var body = new Color("2a1a44"); var f = Kit.Body;
        DrawColoredPolygon(new Vector2[] { c + new Vector2(-210, -80), c + new Vector2(210, -80), c + new Vector2(270, 20), c + new Vector2(250, 150), c + new Vector2(180, 160), c + new Vector2(110, 70), c + new Vector2(-110, 70), c + new Vector2(-180, 160), c + new Vector2(-250, 150), c + new Vector2(-270, 20) }, body);
        void Key(Vector2 at, float r, int code) { bool on = On(code); DrawCircle(c + at, r, on ? Kit.Gold : new Color(1, 1, 1, .12f)); DrawString(f, c + at + new Vector2(-40, 7), Glyphs.Pad(code), HorizontalAlignment.Center, 80, 20, on ? Kit.Ink : Kit.Paper); }
        Key(new(160, 22), 22, 0); Key(new(204, -20), 22, 1); Key(new(116, -20), 22, 2); Key(new(160, -62), 22, 3); Key(new(-160, -62), 20, 11); Key(new(-160, 18), 20, 12); Key(new(-200, -22), 20, 13); Key(new(-120, -22), 20, 14); Key(new(-56, -44), 18, 4); Key(new(56, -44), 18, 6);
        foreach (var (s, code) in new[] { (-1, 9), (1, 10) }) { bool on = On(code); DrawStyleBox(Kit.Box(on ? Kit.Gold : new Color(1, 1, 1, .14f), lean: 0), new(c.X + s * 160 - 55, c.Y - 118, 110, 28)); DrawString(f, new(c.X + s * 160 - 55, c.Y - 97), Glyphs.Pad(code), HorizontalAlignment.Center, 110, 19, on ? Kit.Ink : Kit.Paper); }
        foreach (var (s, code) in new[] { (-1, PadMap.L2), (1, PadMap.R2) }) { float v = id >= 0 ? Math.Max(PadMap.Trigger(id, code), On(code) ? 1 : 0) : 0; var r = new Rect2(c.X + s * 160 - 55, c.Y - 178, 110, 44); DrawRect(r, new Color(1, 1, 1, .12f)); DrawRect(new(r.Position.X, r.End.Y - 44 * v, 110, 44 * v), Kit.Gold); DrawString(f, r.Position + new Vector2(0, 30), $"{Glyphs.Pad(code)} {v:0.00}", HorizontalAlignment.Center, 110, 18, Kit.Paper); }
        foreach (var (s, x, y, code) in new[] { (-1, JoyAxis.LeftX, JoyAxis.LeftY, 7), (1, JoyAxis.RightX, JoyAxis.RightY, 8) }) { var at = c + new Vector2(s * 74, 34); var v = id >= 0 ? new Vector2(Input.GetJoyAxis(id, x), Input.GetJoyAxis(id, y)) : default; DrawCircle(at, 36, new Color(0, 0, 0, .5f)); DrawArc(at, 36, 0, Mathf.Tau, 32, On(code) ? Kit.Gold : new Color(1, 1, 1, .3f), 3, true); DrawCircle(at + v * 18, 20, v.Length() > .22f || On(code) ? Kit.Gold : Kit.Dim); }
    }
}
