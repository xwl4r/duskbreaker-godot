using System;
using System.Collections.Generic;
using Duskbreaker.Combat;
using Duskbreaker.Controls;
using Duskbreaker.Core;
using Duskbreaker.Settings;
using Godot;

namespace Duskbreaker.UI;

/// <summary>
/// On-screen controls: a floating stick on the left, buttons on the right. Simple gives every action its own button; Pro uses the
/// chakra button and combinations like a controller. Hidden while a controller or keyboard is in use.
/// </summary>
public partial class TouchPad : Control
{
    private sealed record Key(Btn Button, string Label, Vector2 At, float Radius, Color Tint); // At: distance from the lower right corner
    private static readonly Key[] Simple =
    {
        new(Btn.Attack, "at", new(150, 150), 88, Kit.Ember), new(Btn.Jump, "jp", new(322, 92), 58, Kit.Frost), new(Btn.Dash, "ds", new(312, 226), 58, Kit.Gold), new(Btn.Jutsu, "ju", new(206, 330), 60, Kit.Dusk), new(Btn.Ultimate, "ul", new(70, 338), 60, new Color("ff4f9a")),
        new(Btn.Guard, "gd", new(452, 92), 58, new Color("8dff85")), new(Btn.Throw, "th", new(440, 222), 48, Kit.Dim), new(Btn.Chakra, "ck", new(338, 356), 50, new Color("3fa8ff")), new(Btn.Assist, "sp", new(466, 338), 46, Kit.Gold),
    };
    private static readonly Key[] Pro =
    {
        new(Btn.Attack, "at", new(252, 132), 72, Kit.Ember), new(Btn.Jump, "jp", new(118, 106), 66, Kit.Frost), new(Btn.Throw, "th", new(112, 252), 60, Kit.Dim), new(Btn.Chakra, "ck", new(256, 290), 70, new Color("3fa8ff")), new(Btn.Guard, "gd", new(404, 104), 62, new Color("8dff85")), new(Btn.Assist, "sp", new(402, 252), 54, Kit.Gold),
    };

    private readonly Battle _b; private readonly Dictionary<int, Btn> _fingers = new(); private int _stickFinger = -1; private Vector2 _origin, _knob; private Btn _held, _pressed; private Vector4 _safe; private readonly Dictionary<(string, int, int), int> _fit = new(); // measured label sizes
    public TouchPad() : this(null!) { }
    public TouchPad(Battle b) => _b = b;
    private static float K => GameSettings.TouchSize switch { 0 => .84f, 2 => 1.18f, _ => 1 };
    private static Key[] Keys => GameSettings.TouchMode == 1 ? Pro : Simple;
    private Vector2 Spot(Key k) => new(Size.X - k.At.X * K - 20 - _safe.Z, Size.Y - k.At.Y * K - 10 - _safe.W);
    private Rect2 PauseSpot => new(Size.X * .5f - 40, 104 + _safe.Y, 80, 60);
    private bool Live => InputRouter.Device == InputDevice.Touch && _b.Phase is not (BattlePhase.Done or BattlePhase.Intro);

    public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; LayoutDirection = LayoutDirectionEnum.Ltr; Resafe(); }
    public void Resafe() => _safe = Kit.Safe(this);

    public override void _Input(InputEvent e)
    {
        if (e is InputEventScreenTouch t)
        {
            if (!t.Pressed) { Release(t.Index); return; }
            if (_b.Phase == BattlePhase.Intro) { _pressed |= Btn.Attack; return; }
            if (PauseSpot.Grow(14).HasPoint(t.Position)) { _pressed |= Btn.Pause; return; }
            // during an ultimate the whole screen counts as tapping
            if (_b.World.Cine != null || _b.World.Clash != null) { _pressed |= Btn.Attack; return; }
            if (Hit(t.Position) is { } k) { _fingers[t.Index] = k; _pressed |= k; InputRouter.Rumble(.15f, 0, .012f); }
            else if (t.Position.X < Size.X * .45f && _stickFinger < 0) { _stickFinger = t.Index; _origin = t.Position; _knob = default; }
        }
        else if (e is InputEventScreenDrag d)
        {
            if (d.Index == _stickFinger) { _knob = d.Position - _origin; float max = 92 * K; if (_knob.Length() > max * 1.35f) _origin = d.Position - _knob.Normalized() * max * 1.35f; _knob = _knob.LimitLength(max); }
            else if (_fingers.TryGetValue(d.Index, out var was) && Hit(d.Position) is { } now && now != was) { _fingers[d.Index] = now; _pressed |= now; } // sliding onto another button presses it
        }
    }
    private void Release(int i) { _fingers.Remove(i); if (i == _stickFinger) { _stickFinger = -1; _knob = default; } }
    private Btn? Hit(Vector2 p) { Btn? best = null; float near = 1.28f; foreach (var k in Keys) { float d = p.DistanceTo(Spot(k)) / (k.Radius * K); if (d < near) { near = d; best = k.Button; } } return best; }

    public override void _Process(double delta)
    {
        Visible = Live; if (!Live && _fingers.Count > 0) { _fingers.Clear(); _stickFinger = -1; _knob = default; }
        _held = Btn.None; foreach (var b in _fingers.Values) _held |= b; var s = _knob / (92 * K); if (s.Length() < .16f) s = default; InputRouter.Instance?.Touch(new(s.X, -s.Y), _held, _pressed); _pressed = Btn.None; if (Visible) QueueRedraw();
    }
    public override void _ExitTree() => InputRouter.Instance?.Touch(default, Btn.None, Btn.None);
    public override void _Notification(int what) { if (what == NotificationPaused) { _fingers.Clear(); _stickFinger = -1; _knob = default; } }

    public override void _Draw()
    {
        var pause = PauseSpot; DrawRect(new(pause.Position + new Vector2(24, 14), new(10, 32)), new Color(1, 1, 1, .6f)); DrawRect(new(pause.Position + new Vector2(46, 14), new(10, 32)), new Color(1, 1, 1, .6f)); if (_b.World.Cine != null) return;
        var home = _stickFinger >= 0 ? _origin : new Vector2(190 * K + _safe.X, Size.Y - 190 * K - _safe.W); float r = 92 * K; DrawCircle(home, r, new Color(Kit.Ink, .35f)); DrawArc(home, r, 0, Mathf.Tau, 48, new Color(1, 1, 1, _stickFinger >= 0 ? .55f : .25f), 3, true); DrawCircle(home + _knob, 42 * K, new Color(Kit.Gold, _stickFinger >= 0 ? .75f : .35f));
        var t = _b.World.Teams[0]; var hurt = t.Active.IsHurt;
        foreach (var k in Keys)
        {
            bool on = (_held & k.Button) != 0, off = k.Button switch { Btn.Jutsu => t.Chakra < 28, Btn.Ultimate => t.Chakra < 75, Btn.Assist => t.Partner == null || t.AssistCooldown > 0, Btn.Guard when hurt => t.Subs == 0, _ => false }; var p = Spot(k); float q = k.Radius * K * (on ? .93f : 1), a = off ? .35f : 1;
            DrawCircle(p, q, new Color(k.Tint.Lerp(Kit.Ink, on ? .25f : .72f), .62f * a)); DrawArc(p, q, 0, Mathf.Tau, 40, new Color(k.Tint, (on ? 1 : .75f) * a), on ? 6 : 3, true);
            string s = Loc.T(k.Button == Btn.Guard && hurt ? "sw" : k.Label); int size = (int)(26 * K); if (!_fit.TryGetValue((s, size, (int)q), out int fit)) _fit[(s, size, (int)q)] = fit = Kit.Fit(Kit.Body, s, size, (int)q * 1.7f); size = fit; DrawString(Kit.Body, p + new Vector2(-q, size * .36f), s, HorizontalAlignment.Center, q * 2, size, new Color(1, 1, 1, a));
        }
    }
}
