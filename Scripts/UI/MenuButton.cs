using Duskbreaker.Controls;
using Godot;

namespace Duskbreaker.UI;

/// <summary>
/// The menu button: an angled slab with an accent edge. Focus or hover makes it grow from its leading edge, slide out and light an underline
/// and glow; a press squeezes it. Everything is a transform or a draw call, so no font is ever re-rasterised. Reduced motion snaps the changes.
/// </summary>
public partial class MenuButton : Button
{
    public bool Primary; public int FontSize = 28;
    private float _on, _down, _in = 1, _delay; private bool _hot, _held; private string _fitText = ""; private float _fitWidth; private int _fitSize;

    public MenuButton()
    {
        foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty { ContentMarginLeft = 26, ContentMarginRight = 26, ContentMarginTop = 10, ContentMarginBottom = 10 });
        foreach (var c in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color", "font_disabled_color" }) AddThemeColorOverride(c, Colors.Transparent); // the text is drawn here, so it can slide
        AddThemeFontSizeOverride("font_size", 28); SetProcess(false);
        FocusEntered += Wake; FocusExited += Wake; MouseEntered += Wake; MouseExited += Wake; ButtonDown += () => { _held = true; Wake(); }; ButtonUp += () => { _held = false; Wake(); }; Resized += () => PivotOffset = new(IsLayoutRtl() ? Size.X : 0, Size.Y * .5f);
    }

    private bool Lit => !Disabled && ((HasFocus() && InputRouter.Device != InputDevice.Touch) || IsHovered());
    private void Wake() { _hot = Lit; if (!Kit.Animated) { _on = _hot ? 1 : 0; _down = _held ? 1 : 0; Apply(); QueueRedraw(); } else SetProcess(true); }

    /// <summary>Slides in from the leading side after <paramref name="delay"/> seconds.</summary>
    public void Enter(float delay) { if (!Kit.Animated) return; _in = 0; _delay = delay; SetProcess(true); QueueRedraw(); }

    private void Apply() { float s = 1 + .05f * Kit.Ease(_on) - .035f * _down; Scale = new(s, s); }

    public override void _Process(double delta)
    {
        float d = (float)delta; _hot = Lit; bool busy = false;
        if (_delay > 0) { _delay -= d; busy = true; } else if (_in < 1) { _in = Mathf.Min(1, _in + d * 4.5f); busy = true; }
        float on = Mathf.MoveToward(_on, _hot ? 1 : 0, d * 7), dn = Mathf.MoveToward(_down, _held ? 1 : 0, d * 14); if (on != _on || dn != _down) { _on = on; _down = dn; Apply(); busy = true; }
        QueueRedraw(); if (!busy) SetProcess(false);
    }

    public override void _Draw()
    {
        bool rtl = IsLayoutRtl(); float w = Size.X, h = Size.Y, e = Kit.Ease(_on), a = Kit.Ease(_in), lean = h * .2f, dir = rtl ? -1 : 1; float slide = dir * (e * 12 - (1 - a) * 90);
        Vector2 P(float x, float y) => new(rtl ? w - x + slide : x + slide, y);
        var baseC = Primary ? new Color("b4441f") : Kit.Night; var left = baseC.Lerp(Primary ? new Color("e0662f") : new Color("4a2c70"), e) with { A = (Primary ? .96f : .88f) * a }; var right = baseC.Lerp(Colors.Black, .25f).Lerp(Kit.Dusk, e * .18f) with { A = (Primary ? .9f : .8f) * a };
        if (Disabled) { left = new Color(Kit.Ink, .6f * a); right = left; }
        if (e > .01f) for (int g = 2; g >= 1; g--) { float o = g * 7; DrawColoredPolygon(new[] { P(lean - o, -o), P(w + o, -o), P(w - lean + o, h + o), P(-o, h + o) }, new Color(Kit.Gold, .07f * e * (3 - g))); }
        DrawPolygon(new[] { P(lean, 0), P(w, 0), P(w - lean, h), P(0, h) }, new[] { left, right, right, left });
        float bw = 8 + 6 * e; var edge = Disabled ? new Color(Kit.Dim, .3f * a) : Primary || e > .3f ? Kit.Gold with { A = a } : new Color(Kit.Dim, .55f * a); DrawColoredPolygon(new[] { P(lean, 0), P(lean + bw, 0), P(bw, h), P(0, h) }, edge);
        if (e > .01f) { float u = (w - lean) * e; DrawColoredPolygon(new[] { P(0, h - 4), P(u, h - 4), P(u - 4 * lean / h, h), P(0, h) }, new Color(Kit.Gold, .95f)); }
        else if (Primary) DrawColoredPolygon(new[] { P(0, h - 3), P(w - lean, h - 3), P(w - lean - 3 * lean / h, h), P(0, h) }, new Color(Kit.Gold, .55f * a));
        float pad = w < 170 ? 10 + lean : 30 + lean, avail = w - pad * 2 - 6; int size = FitSize(avail); var f = Kit.Body; var col = (Disabled ? new Color(Kit.Dim, .5f) : Kit.Paper.Lerp(Colors.White, e * .6f).Lerp(Kit.Gold, _down * .7f)) with { A = a };
        var align = Alignment; float tx = rtl ? (align == HorizontalAlignment.Left ? w - pad - avail : pad) : pad; if (align == HorizontalAlignment.Center) tx = pad + 3;
        DrawString(f, new(tx + slide + (rtl ? 0 : bw * .5f), h * .5f + size * .34f), Text, rtl && align == HorizontalAlignment.Left ? HorizontalAlignment.Right : align, avail, size, col);
    }

    private int FitSize(float avail) { if (_fitText != Text || _fitWidth != avail || _fitSize == 0) { _fitText = Text; _fitWidth = avail; _fitSize = Kit.Fit(Kit.Body, Text, FontSize, avail); } return _fitSize; }
}

/// <summary>A dark gradient from the left or right edge and from the bottom, so text never sits on the busy scenery.</summary>
public partial class Scrim : Control
{
    private readonly float _side, _bottom; private readonly bool _right;
    public Scrim() : this(0, 0, false) { }
    public Scrim(float side, float bottom, bool right) { (_side, _bottom, _right) = (side, bottom, right); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw()
    {
        var dark = new Color(.03f, .015f, .06f, .82f); var clear = dark with { A = 0 }; float w = Size.X, h = Size.Y;
        if (_side > 0) { float x = w * _side; if (_right) DrawPolygon(new Vector2[] { new(w - x, 0), new(w, 0), new(w, h), new(w - x, h) }, new[] { clear, dark, dark, clear }); else DrawPolygon(new Vector2[] { new(0, 0), new(x, 0), new(x, h), new(0, h) }, new[] { dark, clear, clear, dark }); }
        if (_bottom > 0) DrawPolygon(new Vector2[] { new(0, h - _bottom), new(w, h - _bottom), new(w, h), new(0, h) }, new[] { clear, clear, dark with { A = .7f }, dark with { A = .7f } });
    }
}

/// <summary>A short colour flash over the whole screen, used when a choice is confirmed.</summary>
public partial class Flash : ColorRect
{
    public Flash() : this(Colors.White) { }
    public Flash(Color c) { Color = c; MouseFilter = MouseFilterEnum.Ignore; ZIndex = 50; Modulate = new Color(1, 1, 1, Kit.Animated ? .55f : .12f); this.At(0, 0, 1, 1); }
    public override void _Ready() { var t = CreateTween(); t.TweenProperty(this, "modulate:a", 0f, Kit.Animated ? .26f : .12f); t.TweenCallback(Callable.From(QueueFree)); }
}
