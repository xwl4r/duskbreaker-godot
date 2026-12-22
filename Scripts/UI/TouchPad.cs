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
    private sealed record Key(Btn Button, string Label, int Ring, float Angle, float Radius, Color Tint); // Ring 0 is the main attack; 1 and 2 are arcs around it, Angle in degrees from straight left (180) to straight up (90)
    private const float Inner = 196, Outer = 338;
    private static readonly Key[] Simple =
    {
        new(Btn.Attack, "at", 0, 0, 100, Kit.Ember), new(Btn.Jump, "jp", 1, 172, 62, Kit.Frost), new(Btn.Dash, "ds", 1, 132, 62, Kit.Gold), new(Btn.Guard, "gd", 1, 92, 62, new Color("8dff85")),
        new(Btn.Assist, "sp", 2, 178, 50, Kit.Gold), new(Btn.Throw, "th", 2, 154, 50, Kit.Dim), new(Btn.Chakra, "ck", 2, 130, 52, new Color("3fa8ff")), new(Btn.Jutsu, "ju", 2, 106, 56, Kit.Dusk), new(Btn.Ultimate, "ul", 2, 82, 56, new Color("ff4f9a")),
    };
    private static readonly Key[] Pro =
    {
        new(Btn.Attack, "at", 0, 0, 100, Kit.Ember), new(Btn.Jump, "jp", 1, 172, 64, Kit.Frost), new(Btn.Chakra, "ck", 1, 132, 68, new Color("3fa8ff")), new(Btn.Guard, "gd", 1, 92, 64, new Color("8dff85")),
        new(Btn.Throw, "th", 2, 158, 54, Kit.Dim), new(Btn.Assist, "sp", 2, 112, 54, Kit.Gold),
    };

    private readonly Battle _b; private readonly Dictionary<int, Btn> _fingers = new(); private int _stickFinger = -1; private Vector2 _origin, _knob; private Btn _held, _pressed; private Vector4 _safe; private readonly Dictionary<(string, int, int), int> _fit = new(); // measured label sizes
    private readonly float[] _press = new float[9]; private float _stickA; private ulong _buzzed;
    public TouchPad() : this(null!) { }
    public TouchPad(Battle b) => _b = b;
    private static float K => GameSettings.TouchSize switch { 0 => .84f, 2 => 1.18f, _ => 1 };
    private static Key[] Keys => GameSettings.TouchMode == 1 ? Pro : Simple;
    private Vector2 Thumb => new(Size.X - 170 * K - _safe.Z, Size.Y - 160 * K - _safe.W);
    private Vector2 Spot(Key k) { if (k.Ring == 0) return Thumb; float a = Mathf.DegToRad(k.Angle), r = (k.Ring == 1 ? Inner : Outer) * K; return Thumb + new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * r; }
    private Rect2 PauseSpot => new(Size.X * .5f - 48, 104 + _safe.Y, 96, 72);
    /// <summary>A short tap on the hand, at most one every 40 ms and only when vibration is on.</summary>
    private void Buzz(int ms) { if (!GameSettings.Vibration || Time.GetTicksMsec() - _buzzed < 40) return; _buzzed = Time.GetTicksMsec(); Input.VibrateHandheld(ms); }
    private void OnHit(CombatEvent e) { if (e.Kind == EvKind.Hit && Live && e.A != null) Buzz(e.A.Team.Index == 0 ? 15 : 28); }
    private bool Live => InputRouter.Device == InputDevice.Touch && _b.Phase is not (BattlePhase.Done or BattlePhase.Intro);

    public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; LayoutDirection = LayoutDirectionEnum.Ltr; Resafe(); if (_b != null) _b.Happened += OnHit; }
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
            if (Hit(t.Position) is { } k) { _fingers[t.Index] = k; _pressed |= k; Buzz(18); }
            else if (t.Position.X < Size.X * .5f && t.Position.Y > Size.Y * .2f && _stickFinger < 0) { _stickFinger = t.Index; _origin = t.Position; _knob = default; }
        }
        else if (e is InputEventScreenDrag d)
        {
            if (d.Index == _stickFinger) { _knob = d.Position - _origin; float max = 92 * K; if (_knob.Length() > max * 1.35f) _origin = d.Position - _knob.Normalized() * max * 1.35f; _knob = _knob.LimitLength(max); }
            else if (_fingers.TryGetValue(d.Index, out var was) && Hit(d.Position) is { } now && now != was) { _fingers[d.Index] = now; _pressed |= now; Buzz(12); } // sliding onto another button presses it
        }
    }
    private void Release(int i) { _fingers.Remove(i); if (i == _stickFinger) { _stickFinger = -1; _knob = default; } }
    private Btn? Hit(Vector2 p) { Btn? best = null; float near = 1.22f; foreach (var k in Keys) { float d = p.DistanceTo(Spot(k)) / (k.Radius * K); if (d < near) { near = d; best = k.Button; } } return best; }

    public override void _Process(double delta)
    {
        Visible = Live; if (!Live && _fingers.Count > 0) { _fingers.Clear(); _stickFinger = -1; _knob = default; }
        _held = Btn.None; foreach (var b in _fingers.Values) _held |= b; var s = _knob / (92 * K); if (s.Length() < .16f) s = default; InputRouter.Instance?.Touch(new(s.X, -s.Y), _held, _pressed); _pressed = Btn.None; if (Visible) QueueRedraw();
    }
    public override void _ExitTree() { if (_b != null) _b.Happened -= OnHit; InputRouter.Instance?.Touch(default, Btn.None, Btn.None); }
    public override void _Notification(int what) { if (what == NotificationPaused) { _fingers.Clear(); _stickFinger = -1; _knob = default; } }

    private float Fill(Key k, Team t, bool hurt) => k.Button switch { Btn.Jutsu => Mathf.Min(1, t.Chakra / 28), Btn.Ultimate => Mathf.Min(1, t.Chakra / 75), Btn.Assist => t.Partner == null ? 0 : 1 - Mathf.Clamp(t.AssistCooldown / (Team.AssistLength * t.Buffs.AssistCooldown), 0, 1), Btn.Guard when hurt && t.Subs == 0 => 0, _ => 1 };

    /// <summary>Simple line icons, so a button reads at a glance without its word.</summary>
    private void Icon(Btn b, Vector2 c, float u, Color col)
    {
        float w = Mathf.Max(3, u * .22f);
        switch (b)
        {
            case Btn.Attack: for (int i = 0; i < 8; i++) { var d = Vector2.FromAngle(i * Mathf.Tau / 8 + .2f); DrawLine(c + d * u * .35f, c + d * u * (i % 2 == 0 ? 1 : .7f), col, w, true); } break;
            case Btn.Jump: DrawLine(c + new Vector2(-u, u * .45f), c + new Vector2(0, -u * .55f), col, w, true); DrawLine(c + new Vector2(0, -u * .55f), c + new Vector2(u, u * .45f), col, w, true); break;
            case Btn.Dash: for (int i = 0; i < 2; i++) { float o = (i - .5f) * u * 1.1f; DrawLine(c + new Vector2(o - u * .4f, -u * .7f), c + new Vector2(o + u * .35f, 0), col, w, true); DrawLine(c + new Vector2(o + u * .35f, 0), c + new Vector2(o - u * .4f, u * .7f), col, w, true); } break;
            case Btn.Guard: DrawLine(c + new Vector2(-u * .8f, -u * .7f), c + new Vector2(u * .8f, -u * .7f), col, w, true); DrawLine(c + new Vector2(u * .8f, -u * .7f), c + new Vector2(u * .7f, u * .15f), col, w, true); DrawLine(c + new Vector2(u * .7f, u * .15f), c + new Vector2(0, u * .9f), col, w, true); DrawLine(c + new Vector2(0, u * .9f), c + new Vector2(-u * .7f, u * .15f), col, w, true); DrawLine(c + new Vector2(-u * .7f, u * .15f), c + new Vector2(-u * .8f, -u * .7f), col, w, true); break;
            case Btn.Throw: DrawLine(c + new Vector2(-u, u * .2f), c + new Vector2(u * .7f, u * .2f), col, w, true); DrawLine(c + new Vector2(u * .1f, -u * .5f), c + new Vector2(u * .8f, u * .2f), col, w, true); DrawLine(c + new Vector2(u * .1f, u * .9f), c + new Vector2(u * .8f, u * .2f), col, w, true); break;
            case Btn.Jutsu: DrawLine(c + new Vector2(0, -u), c + new Vector2(u * .8f, 0), col, w, true); DrawLine(c + new Vector2(u * .8f, 0), c + new Vector2(0, u), col, w, true); DrawLine(c + new Vector2(0, u), c + new Vector2(-u * .8f, 0), col, w, true); DrawLine(c + new Vector2(-u * .8f, 0), c + new Vector2(0, -u), col, w, true); break;
            case Btn.Ultimate: DrawLine(c + new Vector2(0, -u * 1.05f), c + new Vector2(u * .95f, u * .7f), col, w, true); DrawLine(c + new Vector2(u * .95f, u * .7f), c + new Vector2(-u * .95f, u * .7f), col, w, true); DrawLine(c + new Vector2(-u * .95f, u * .7f), c + new Vector2(0, -u * 1.05f), col, w, true); DrawLine(c + new Vector2(0, -u * .2f), c + new Vector2(0, u * .35f), col, w, true); break;
            case Btn.Chakra: DrawArc(c, u * .85f, 0, Mathf.Tau, 20, col, w, true); DrawCircle(c, u * .3f, col); break;
            case Btn.Assist: DrawLine(c + new Vector2(-u * .9f, 0), c + new Vector2(u * .9f, 0), col, w, true); DrawLine(c + new Vector2(0, -u * .9f), c + new Vector2(0, u * .9f), col, w, true); break;
        }
    }

    public override void _Draw()
    {
        var pause = PauseSpot; DrawStyleBox(Kit.Box(new Color(Kit.Ink, .5f), new Color(1, 1, 1, .35f), 2, lean: .14f, radius: 8), pause); DrawRect(new(pause.Position + new Vector2(34, 18), new(10, 36)), new Color(1, 1, 1, .8f)); DrawRect(new(pause.Position + new Vector2(54, 18), new(10, 36)), new Color(1, 1, 1, .8f)); if (_b.World.Cine != null) return;
        float r = 96 * K, d = (float)GetProcessDeltaTime(); _stickA = Mathf.MoveToward(_stickA, _stickFinger >= 0 ? 1 : 0, d * 9); var home = _stickFinger >= 0 ? _origin : new Vector2(190 * K + _safe.X, Size.Y - 190 * K - _safe.W); float ring = r * (.92f + .08f * _stickA);
        DrawCircle(home, ring, new Color(Kit.Ink, .3f + .12f * _stickA)); DrawArc(home, ring, 0, Mathf.Tau, 48, new Color(1, 1, 1, .2f + .4f * _stickA), 4, true); if (_stickA > .01f) DrawArc(home, ring + 10, 0, Mathf.Tau, 48, new Color(Kit.Gold, .25f * _stickA), 3, true); DrawCircle(home + _knob, 44 * K, new Color(Kit.Gold, .3f + .5f * _stickA));
        var t = _b.World.Teams[0]; var hurt = t.Active.IsHurt; var ks = Keys;
        for (int i = 0; i < ks.Length; i++)
        {
            var k = ks[i]; bool on = (_held & k.Button) != 0; float pr = _press[i] = Mathf.MoveToward(_press[i], on ? 1 : 0, d * 12), fill = Fill(k, t, hurt); bool off = fill < 1; var p = Spot(k); float q = k.Radius * K * (1 + .09f * pr), a = off ? .6f : 1;
            DrawCircle(p, q, new Color(k.Tint.Lerp(Kit.Ink, .72f - .4f * pr).Lerp(Colors.White, .25f * pr), .66f * (off ? .75f : 1)));
            if (off) { DrawArc(p, q, 0, Mathf.Tau, 40, new Color(k.Tint, .25f), 4, true); if (fill > 0) DrawArc(p, q, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * fill, 40, new Color(k.Tint, .95f), 8, true); }
            else { DrawArc(p, q, 0, Mathf.Tau, 40, new Color(k.Tint.Lerp(Colors.White, .5f * pr), .9f), 4 + 4 * pr, true); if (k.Button is Btn.Jutsu or Btn.Ultimate or Btn.Assist) DrawArc(p, q + 9, 0, Mathf.Tau, 40, new Color(k.Tint.Lerp(Colors.White, .4f), .22f + .22f * Mathf.Sin(Time.GetTicksMsec() * .008f)), 4, true); }
            var ink = new Color(1, 1, 1, a); string s = Loc.T(k.Button == Btn.Guard && hurt ? "sw" : k.Label); int size = (int)(25 * K * (k.Button == Btn.Attack ? 1.2f : 1)); if (!_fit.TryGetValue((s, size, (int)q), out int fit)) _fit[(s, size, (int)q)] = fit = Kit.Fit(Kit.Body, s, size, (int)q * 1.7f);
            Icon(k.Button, p + new Vector2(0, -q * .26f), q * .26f, ink); DrawStringOutline(Kit.Body, p + new Vector2(-q, q * .1f + q * .5f), s, HorizontalAlignment.Center, q * 2, fit, 6, new Color(Kit.Ink, .8f * a)); DrawString(Kit.Body, p + new Vector2(-q, q * .1f + q * .5f), s, HorizontalAlignment.Center, q * 2, fit, ink);
        }
    }
}
