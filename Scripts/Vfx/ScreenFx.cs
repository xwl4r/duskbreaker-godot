using System;
using Duskbreaker.Core;
using Duskbreaker.Settings;
using Godot;

namespace Duskbreaker.Vfx;

/// <summary>Full-screen accents: colour flash, ink impact frames, speed lines, letterbox. Calm mode softens or drops them.</summary>
public partial class ScreenFx : CanvasLayer
{
    private readonly ColorRect _flash = new() { Color = new(1, 1, 1, 0) }, _lines = new(), _impact = new(), _top = new() { Color = new(.01f, .005f, .02f) }, _bottom = new() { Color = new(.01f, .005f, .02f) };
    private ShaderMaterial _lineMat = null!, _impactMat = null!;
    private float _flashLeft, _decay = 4, _line, _lineWant, _impactLeft, _box, _boxWant;

    private ulong _styled = ulong.MaxValue; private int _warm = 4; // both overlays are drawn at zero power for the first frames, so their shaders are ready before the first heavy hit

    public override void _Ready()
    {
        Layer = 1; ProcessMode = ProcessModeEnum.Always; _lineMat = Res.Mat("Screen/speed_lines"); _impactMat = Res.Mat("Screen/impact_frame"); _lines.Material = _lineMat; _impact.Material = _impactMat;
        foreach (var r in new[] { _lines, _impact, _flash, _top, _bottom }) { r.MouseFilter = Control.MouseFilterEnum.Ignore; AddChild(r); r.SetAnchorsPreset(Control.LayoutPreset.FullRect); }
        _impact.Visible = _lines.Visible = false;
    }

    /// <summary>Halved on purpose: a full-screen white wash hides the fighters.</summary>
    public void Flash(Color c, float strength = .8f, float decay = 4) { float s = strength * .5f * (GraphicsSettings.Calm ? .25f : 1); if (s < _flashLeft) return; _flash.Color = c with { A = s }; _flashLeft = s; _decay = decay * strength; }
    /// <summary>A few frames of paper-and-ink. Skipped entirely in calm mode.</summary>
    public void Impact(float seconds, bool invert = false, Color? paper = null) { if (GraphicsSettings.Calm) return; if (_styled == Engine.GetProcessFrames()) { _impactLeft = Math.Max(_impactLeft, seconds); return; } _impactLeft = seconds; _impactMat.Param("invert", invert ? 1f : 0f); _impactMat.Param("paper", paper ?? new Color(1, .95f, .86f)); }
    /// <summary>An impact frame whose look wins over a plain <see cref="Impact"/> asked for in the same frame.</summary>
    public void Punch(float seconds, bool invert) { if (GraphicsSettings.Calm) return; Impact(seconds, invert); _styled = Engine.GetProcessFrames(); }
    public void Lines(float power, Color? tint = null) { _lineWant = power * GraphicsSettings.Motion; if (tint is { } t) _lineMat.Param("tint", t); }
    /// <summary>Lines that jump in and fade by themselves.</summary>
    public void LineBurst(float power, Color tint) { _line = Math.Max(_line, power * GraphicsSettings.Motion); _lineMat.Param("tint", tint); }
    public void Letterbox(bool on) => _boxWant = on ? 1 : 0;
    public void Clear() { _flashLeft = _line = _lineWant = _impactLeft = 0; _boxWant = 0; }

    public override void _Process(double delta)
    {
        float d = (float)delta; _flashLeft = Mathf.MoveToward(_flashLeft, 0, d * _decay); _flash.Color = _flash.Color with { A = _flashLeft }; _flash.Visible = _flashLeft > 0;
        _line = Mathf.MoveToward(_line, _lineWant, d * 4); _lines.Visible = _line > .01f; if (_lines.Visible) { var s = GetViewport().GetVisibleRect().Size; _lineMat.Param("aspect", s.X / Math.Max(1, s.Y)); _lineMat.Param("power", _line); }
        _impactLeft -= d; _impact.Visible = _impactLeft > 0; _impactMat.Param("power", _impactLeft > 0 ? 1f : 0f); if (_warm > 0) { _warm--; _impact.Visible = _lines.Visible = true; _lineMat.Param("power", _line); }
        _box = Mathf.MoveToward(_box, _boxWant, d * 3.5f); float h = .085f * _box; _top.Visible = _bottom.Visible = _box > 0; _top.AnchorBottom = h; _top.OffsetBottom = 0; _bottom.AnchorTop = 1 - h; _bottom.OffsetTop = 0;
    }
}
