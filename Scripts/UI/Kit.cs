using System;
using Duskbreaker.Audio;
using Duskbreaker.Controls;
using Duskbreaker.Core;
using Duskbreaker.Settings;
using Godot;

namespace Duskbreaker.UI;

/// <summary>Colours, fonts and small builders shared by every screen. Shapes are angled; focus is a clear gold border.</summary>
public static class Kit
{
    public static readonly Color Gold = new("ffc24d"), Paper = new("fff3dc"), Dim = new("b9a9c9"), Ink = new("120a1e"), Night = new("1d1230"), Ember = new("ff5a3c"), Frost = new("62d8ff"), Dusk = new("8f55ff");
    public const float Lean = .18f;

    private static Font? _body, _display; private static Theme? _theme;
    /// <summary>Changa for text. Languages it does not cover fall back to the device's own fonts.</summary>
    public static Font Body => _body ??= Chain("changa", 600);
    /// <summary>Rakkas for titles.</summary>
    public static Font Display => _display ??= Chain("rakkas", 0);

    private static Font Chain(string family, int weight)
    {
        Font One(string subset) { var f = GD.Load<FontFile>($"res://fonts/{family}-{subset}.woff2"); return weight == 0 ? f : new FontVariation { BaseFont = f, VariationOpentype = new Godot.Collections.Dictionary { [TextServerManager.GetPrimaryInterface().NameToTag("wght")] = weight } }; }
        var first = new FontVariation { BaseFont = One("latin") }; if (weight != 0) first.VariationOpentype = ((FontVariation)first.BaseFont).VariationOpentype;
        first.Fallbacks = new() { One("latin-ext"), One("arabic"), new SystemFont { FontNames = new[] { "Segoe UI", "Noto Sans", "Roboto", "sans-serif" }, FontWeight = 600, AllowSystemFallback = true } }; return first;
    }

    public static StyleBoxFlat Box(Color fill, Color? border = null, int width = 0, float padX = 22, float padY = 10, float lean = Lean, int radius = 3)
    {
        var s = new StyleBoxFlat { BgColor = fill, Skew = new(lean, 0), AntiAliasing = true, ContentMarginLeft = padX, ContentMarginRight = padX, ContentMarginTop = padY, ContentMarginBottom = padY };
        s.SetCornerRadiusAll(radius); if (border is { } b) { s.BorderColor = b; s.SetBorderWidthAll(width); } return s;
    }

    public static Theme Theme
    {
        get
        {
            if (_theme != null) return _theme;
            var t = _theme = new Theme { DefaultFont = Body, DefaultFontSize = 26 };
            t.SetStylebox("normal", "Button", Box(new Color(Night, .86f), new Color(1, 1, 1, .13f), 1)); t.SetStylebox("hover", "Button", Box(new Color("3a2358"), new Color(Gold, .55f), 2)); t.SetStylebox("pressed", "Button", Box(new Color("5a3414"), Gold, 2)); t.SetStylebox("disabled", "Button", Box(new Color(Ink, .6f)));
            var focus = Box(new Color(Gold, .14f), Gold, 4); focus.SetExpandMarginAll(5); t.SetStylebox("focus", "Button", focus);
            t.SetColor("font_color", "Button", Paper); t.SetColor("font_hover_color", "Button", Colors.White); t.SetColor("font_focus_color", "Button", Gold.Lerp(Colors.White, .35f)); t.SetColor("font_pressed_color", "Button", Gold); t.SetColor("font_disabled_color", "Button", new Color(Dim, .45f));
            t.SetColor("font_color", "Label", Paper); t.SetStylebox("panel", "PanelContainer", Box(new Color(Ink, .84f), new Color(1, 1, 1, .1f), 1, 26, 20, 0, 6));
            var bar = new StyleBoxFlat { BgColor = new Color(Gold, .75f) }; bar.SetCornerRadiusAll(4); bar.ContentMarginLeft = bar.ContentMarginRight = 4; foreach (var n in new[] { "grabber", "grabber_highlight", "grabber_pressed" }) t.SetStylebox(n, "VScrollBar", bar); t.SetStylebox("scroll", "VScrollBar", new StyleBoxFlat { BgColor = new Color(1, 1, 1, .08f), ContentMarginLeft = 4, ContentMarginRight = 4 });
            return t;
        }
    }

    /// <summary>The largest font size up to <paramref name="size"/> at which the text fits the width.</summary>
    public static int Fit(Font f, string text, int size, float width) { float w = f.GetStringSize(text, HorizontalAlignment.Left, -1, size).X; return w <= width ? size : Math.Max(12, (int)(size * width / w)); }
    public static Label Text(string text, int size = 26, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left, bool display = false, bool wrap = false)
    {
        var l = new Label { Text = text, HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore }; l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", color ?? Paper); if (display) l.AddThemeFontOverride("font", Display);
        l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, .55f)); l.AddThemeConstantOverride("shadow_offset_y", 2); if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; } return l;
    }

    public static Button Button(string text, Action press, float width = 0, bool primary = false, int size = 28)
    {
        var b = new MenuButton { Text = text, Primary = primary, FontSize = size, CustomMinimumSize = new(width, 68) };
        b.Pressed += () => { SfxManager.Play("ui_select"); press(); }; Ticks(b); return b;
    }

    /// <summary>Motion at full strength? Reduced motion snaps every animation.</summary>
    public static bool Animated => GraphicsSettings.Motion >= .5f;
    public static float Ease(float t) { t = Mathf.Clamp(t, 0, 1); return 1 - (1 - t) * (1 - t) * (1 - t); }

    /// <summary>The move sound for keyboard and controller focus.</summary>
    public static void Ticks(Control c) => c.FocusEntered += () => { if (InputRouter.Device != InputDevice.Touch) SfxManager.Play("ui_move", -8); };

    public static VBoxContainer Column(int gap = 12, params Control[] items) => Fill(new VBoxContainer(), gap, items);
    public static HBoxContainer Row(int gap = 12, params Control[] items) => Fill(new HBoxContainer(), gap, items);
    private static T Fill<T>(T box, int gap, Control[] items) where T : BoxContainer { box.AddThemeConstantOverride("separation", gap); foreach (var c in items) box.AddChild(c); return box; }
    public static Control Gap(float w = 0, float h = 0, bool grow = false) => new() { CustomMinimumSize = new(w, h), MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = grow ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill, SizeFlagsVertical = grow ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill };
    public static PanelContainer Panel(Control inside, float width = 0) { var p = new PanelContainer { CustomMinimumSize = new(width, 0) }; p.AddChild(inside); return p; }
    public static ScrollContainer Scroll(Control inside) { var s = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill }; inside.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; s.AddChild(inside); return s; }
    /// <summary>Portraits have wide borders; every use shows the same crop around the head.</summary>
    public static Vector2 FaceUv(Vector2 v) => new(.17f + .66f * v.X, .33f + .66f * v.Y);
    public static TextureRect Picture(string path, float size) => new() { Texture = new AtlasTexture { Atlas = GD.Load<Texture2D>(path), Region = new(new Vector2(.17f, .33f) * 256, Vector2.One * .66f * 256) }, CustomMinimumSize = new(size, size), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = Control.MouseFilterEnum.Ignore };

    /// <summary>Places a control with anchors (0..1) and offsets in pixels.</summary>
    public static T At<T>(this T c, float l, float t, float r, float b, float ol = 0, float ot = 0, float or = 0, float ob = 0) where T : Control
    {
        (c.AnchorLeft, c.AnchorTop, c.AnchorRight, c.AnchorBottom) = (l, t, r, b); (c.OffsetLeft, c.OffsetTop, c.OffsetRight, c.OffsetBottom) = (ol, ot, or, ob); c.GrowHorizontal = l == r ? l < .01f ? Control.GrowDirection.End : l > .99f ? Control.GrowDirection.Begin : Control.GrowDirection.Both : Control.GrowDirection.Both; c.GrowVertical = t == b ? t < .01f ? Control.GrowDirection.End : t > .99f ? Control.GrowDirection.Begin : Control.GrowDirection.Both : Control.GrowDirection.Both; return c;
    }

    /// <summary>Space taken by notches and rounded corners, in interface units: left, top, right, bottom.</summary>
    public static Vector4 Safe(Control c)
    {
        if (!OS.HasFeature("mobile")) return default; var win = DisplayServer.WindowGetSize(); var r = DisplayServer.GetDisplaySafeArea(); if (win.X <= 0 || win.Y <= 0 || r.Size.X <= 0) return default;
        var view = c.GetViewportRect().Size; float kx = view.X / win.X, ky = view.Y / win.Y; return new(Math.Max(0, r.Position.X * kx), Math.Max(0, r.Position.Y * ky), Math.Max(0, (win.X - r.End.X) * kx), Math.Max(0, (win.Y - r.End.Y) * ky));
    }
}

/// <summary>A setting with a few choices: left and right change it, a press goes to the next one.</summary>
public partial class Stepper : Button
{
    private readonly string _label; private readonly Func<string> _value; private readonly Action<int> _move;
    public Stepper() : this("", () => "", _ => { }) { }
    public Stepper(string label, Func<string> value, Action<int> move) { (_label, _value, _move) = (label, value, move); CustomMinimumSize = new(0, 66); SizeFlagsHorizontal = SizeFlags.ExpandFill; Kit.Ticks(this); }

    public static Stepper Of(string label, string[] choices, Func<int> get, Action<int> set) => new(label, () => choices[Math.Clamp(get(), 0, choices.Length - 1)], d => set((get() + d + choices.Length) % choices.Length));

    private void Step(int d) { SfxManager.Play("ui_toggle", -4); _move(d); QueueRedraw(); }
    public override void _GuiInput(InputEvent e)
    {
        int way = IsLayoutRtl() ? -1 : 1;
        if (e.IsActionPressed("ui_left", true)) { Step(-way); AcceptEvent(); } else if (e.IsActionPressed("ui_right", true)) { Step(way); AcceptEvent(); } else if (e.IsActionPressed("ui_accept")) { Step(1); AcceptEvent(); }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } m && new Rect2(default, Size).HasPoint(m.Position)) Step(Math.Abs(m.Position.X - Size.X * .5f) < Size.X * .12f ? -1 : 1); // the arrow near the middle goes back, in both reading directions
    }

    public override void _Draw()
    {
        var f = Kit.Body; bool rtl = IsLayoutRtl(); float y = Size.Y * .5f + 10, pad = 24, right = Size.X * .46f; var col = HasFocus() ? Kit.Gold : Kit.Paper;
        float lw = Size.X * .5f - pad - 12; DrawString(f, new(rtl ? Size.X * .5f + 12 : pad, y), _label, rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left, lw, Kit.Fit(f, _label, 27, lw), Kit.Paper);
        float x = rtl ? pad : Size.X - right - pad; DrawString(f, new(x + 24, y), _value(), HorizontalAlignment.Center, right - 48, Kit.Fit(f, _value(), 27, right - 48), col);
        float cy = Size.Y * .5f; foreach (int s in new[] { -1, 1 }) { float cx = s < 0 ? x + 8 : x + right - 8; DrawColoredPolygon(new Vector2[] { new(cx + s * 8, cy), new(cx - s * 5, cy - 9), new(cx - s * 5, cy + 9) }, col); }
    }
}

/// <summary>A 0..100% setting drawn as an angled bar. Left and right change it, a tap or drag sets it.</summary>
public partial class Level : Button
{
    private readonly string _label; private readonly Func<float> _get; private readonly Action<float> _set; private bool _drag;
    public Level() : this("", () => 0, _ => { }) { }
    public Level(string label, Func<float> get, Action<float> set) { (_label, _get, _set) = (label, get, set); CustomMinimumSize = new(0, 66); SizeFlagsHorizontal = SizeFlags.ExpandFill; Kit.Ticks(this); }

    private Rect2 Bar => new(IsLayoutRtl() ? 110 : Size.X * .5f, Size.Y * .5f - 9, Size.X * .5f - 110, 18);
    private void Put(float v) { v = Mathf.Clamp(Mathf.Snapped(v, .05f), 0, 1); if (Math.Abs(v - _get()) < .001f) return; _set(v); QueueRedraw(); SfxManager.Play("ui_toggle", -8); }
    public override void _GuiInput(InputEvent e)
    {
        int way = IsLayoutRtl() ? -1 : 1; if (e.IsActionPressed("ui_left", true)) { Put(_get() - .05f * way); AcceptEvent(); } else if (e.IsActionPressed("ui_right", true)) { Put(_get() + .05f * way); AcceptEvent(); }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } m) { _drag = m.Pressed; if (_drag) To(m.Position); } else if (e is InputEventMouseMotion mm && _drag) To(mm.Position);
    }
    private void To(Vector2 p) { var r = Bar; if (p.X < r.Position.X - 30 || p.X > r.End.X + 30) return; float u = (p.X - r.Position.X) / r.Size.X; Put(IsLayoutRtl() ? 1 - u : u); }

    public override void _Draw()
    {
        var f = Kit.Body; bool rtl = IsLayoutRtl(); float y = Size.Y * .5f + 10, v = _get(); var r = Bar; DrawString(f, new(rtl ? Size.X * .5f : 24, y), _label, rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left, Size.X * .5f - 30, 27, Kit.Paper);
        Slab(r, new Color(1, 1, 1, .12f)); if (v > 0) Slab(rtl ? new(r.End.X - r.Size.X * v, r.Position.Y, r.Size.X * v, r.Size.Y) : new(r.Position, new(r.Size.X * v, r.Size.Y)), HasFocus() ? Kit.Gold : Kit.Gold.Darkened(.18f));
        DrawString(f, new(rtl ? 20 : Size.X - 94, y), $"{Mathf.RoundToInt(v * 100)}%", HorizontalAlignment.Center, 76, 24, Kit.Dim);
    }
    private void Slab(Rect2 r, Color c) { float k = 4; DrawColoredPolygon(new Vector2[] { new(r.Position.X + k, r.Position.Y), new(r.End.X + k, r.Position.Y), new(r.End.X - k, r.End.Y), new(r.Position.X - k, r.End.Y) }, c); }
}

/// <summary>Base of every full-screen page. Rebuilt when the language or the input device changes.</summary>
public abstract partial class Page : Control
{
    protected Game G => Game.Instance;
    protected Control? First;
    /// <summary>Darkness behind the page, over the 3D stage.</summary>
    protected virtual float Shade => .0f;
    /// <summary>Gradient from the left edge (share of the width) and from the bottom (pixels) behind the text.</summary>
    protected virtual (float Side, float Bottom) Fade => (0, 0);

    public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); Theme = Kit.Theme; ProcessMode = ProcessModeEnum.Always; Rebuild(); Loc.Changed += Rebuild; InputRouter.DeviceChanged += OnDevice; Enter(); }
    public override void _ExitTree() { Loc.Changed -= Rebuild; InputRouter.DeviceChanged -= OnDevice; }
    public override void _Notification(int what) { if (what == NotificationVisibilityChanged && Visible && IsInsideTree()) Callable.From(Enter).CallDeferred(); }

    /// <summary>Page change: the page slides in from the reading direction and fades up (~0.2 s) while its buttons follow one after another.</summary>
    private ulong _entered;
    public void Enter()
    {
        if (!IsInsideTree() || !Kit.Animated || Time.GetTicksMsec() - _entered < 120) return; _entered = Time.GetTicksMsec(); int n = 0; foreach (var c in Focusables()) if (c is MenuButton m) m.Enter(.025f * Math.Min(n++, 8));
        var t = CreateTween().SetParallel(); t.TweenProperty(this, "modulate:a", 1f, .2f).From(0f); t.TweenProperty(this, "position:x", 0f, .2f).From(Loc.Rtl ? -48f : 48f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }
    protected void Pulse(Color c) => AddChild(new Flash(c));

    private int _left = -1;
    /// <summary>Hides the page under a newer one and remembers where the focus was.</summary>
    public void Leave() { _left = FocusIndex(); Visible = false; }
    private int FocusIndex() { var f = GetViewport().GuiGetFocusOwner(); return f != null && IsAncestorOf(f) ? Focusables().IndexOf(f) : -1; }

    public void Rebuild()
    {
        int keep = FocusIndex(); if (keep < 0) keep = _left; if (Visible) _left = -1;
        foreach (var c in GetChildren()) { RemoveChild(c); c.QueueFree(); } LayoutDirection = Loc.Rtl ? LayoutDirectionEnum.Rtl : LayoutDirectionEnum.Ltr; First = null;
        if (Shade > 0) AddChild(new ColorRect { Color = new Color(.03f, .015f, .06f, Shade), MouseFilter = MouseFilterEnum.Stop }.At(0, 0, 1, 1)); var (side, bottom) = Fade; if (side > 0 || bottom > 0) AddChild(new Scrim(side, bottom, false).At(0, 0, 1, 1)); Build(); var all = Focusables(); if (keep >= 0 && keep < all.Count) First = all[keep]; Callable.From(Aim).CallDeferred();
    }

    private Godot.Collections.Array<Control> Focusables() { var list = new Godot.Collections.Array<Control>(); Walk(this); return list; void Walk(Node n) { foreach (var c in n.GetChildren()) { if (c is Control { FocusMode: FocusModeEnum.All } k) list.Add(k); Walk(c); } } }

    /// <summary>Gives the gold border a starting place, except on touch screens.</summary>
    public void Aim() { if (!IsInsideTree() || !IsVisibleInTree()) return; var f = First is { } x && IsInstanceValid(x) ? x : Focusables() is { Count: > 0 } l ? l[0] : null; if (InputRouter.Device == InputDevice.Touch) { if (GetViewport().GuiGetFocusOwner() is { } o && IsAncestorOf(o)) o.ReleaseFocus(); } else if (GetViewport().GuiGetFocusOwner() is not { } now || !IsAncestorOf(now)) f?.GrabFocus(); }

    private void OnDevice() => Callable.From(Aim).CallDeferred();
    protected abstract void Build();
    public virtual void Back() => G.Back();

    protected Control Header(string title, bool back = true)
    {
        var safe = Kit.Safe(this); var row = Kit.Row(24); if (back) { var b = Kit.Button(Loc.Rtl ? "›" : "‹", Back, 96, size: 44); b.TooltipText = Loc.T("back"); row.AddChild(b); }
        row.AddChild(Kit.Text(title, 52, Kit.Gold, display: true)); AddChild(row.At(0, 0, 1, 0, 40 + safe.X, 26 + safe.Y, -40 - safe.Z)); return row;
    }
}
