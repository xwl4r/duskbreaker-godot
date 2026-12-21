using System;
using Duskbreaker.Combat;
using Duskbreaker.Controls;
using Duskbreaker.Core;
using Duskbreaker.Meta;
using Duskbreaker.Settings;
using Godot;

namespace Duskbreaker.UI;

/// <summary>Everything drawn over the fight: bars, timer, combo counter, banners, clash and ultimate tapping, training data.</summary>
public partial class BattleHud : Control
{
    private readonly Battle _b; private readonly float[] _ghost = { 1, 1 }, _was = { 1, 1 }, _hold = new float[2]; private readonly Texture2D?[] _face = new Texture2D?[4];
    private string _banner = "", _note = "", _move = ""; private Color _bannerColor = Kit.Gold, _noteColor = Kit.Paper; private float _bannerAge = 9, _bannerLife = 1, _noteLeft, _moveLeft, _t, _comboPop, _comboLeft; private int _combo; private float _comboDamage; private bool _sub;
    private Button? _skip; private int _lesson = -1; private float _lessonDone; private Vector4 _safe;

    public BattleHud() : this(null!) { }
    public BattleHud(Battle b) => _b = b;
    private CombatWorld W => _b.World;
    private bool Training => _b.Setup.Mode == GameMode.Training;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; LayoutDirection = LayoutDirectionEnum.Ltr; Theme = Kit.Theme; ProcessMode = ProcessModeEnum.Pausable;
        _b.Happened += On; _b.PhaseChanged += OnPhase; for (int t = 0; t < 2; t++) { _face[t] = Face(W.Teams[t].Active); _face[t + 2] = Face(W.Teams[t].Partner); } if (Training) NextLesson();
        _skip = Kit.Button("", _b.Skip); _skip.FocusMode = FocusModeEnum.None; _skip.Visible = false; AddChild(_skip); Resafe(); if (!Training && !_b.Setup.Demo) Banner($"{Loc.T(W.Teams[0].Active.Def.NameKey)}  ×  {Loc.T(W.Teams[1].Active.Def.NameKey)}", Kit.Gold, 3.2f, true);
    }
    /// <summary>Reads the notch again and moves what hangs off the edge.</summary>
    public void Resafe() { _safe = Kit.Safe(this); _skip!.At(1, 0, 1, 0, -260 - _safe.Z, 30, -40 - _safe.Z, 92); }
    private static Texture2D? Face(Fighter? f) => f == null ? null : GD.Load<Texture2D>(f.Def.Portrait);

    private void Banner(string text, Color c, float life = 1.2f, bool small = false) { (_banner, _bannerColor, _bannerLife, _sub) = (text, c, life, small); _bannerAge = 0; }
    private void Note(string text, Color? c = null) { _note = text; _noteColor = c ?? Kit.Paper; _noteLeft = 1.7f; }

    private void OnPhase(BattlePhase p)
    {
        switch (p)
        {
            case BattlePhase.Ready when !Training: Banner(_b.Setup.BestOfThree ? _b.Wins[0] == 1 && _b.Wins[1] == 1 ? Loc.T("rfin") : Loc.T("rnd", _b.Round) : Loc.T("rnd", 1), Kit.Paper, 1.45f); _ghost[0] = W.Teams[0].Health; _ghost[1] = 1; _combo = 0; break;
            case BattlePhase.Fight when !Training: Banner(Loc.T("go"), Kit.Gold, .9f); break;
            case BattlePhase.RoundOver: bool time = _b.Clock <= 0; Banner(Loc.T(W.Winner < 0 ? "draw" : time ? "time" : "ko"), time ? Kit.Paper : Kit.Ember, 1.9f); break;
        }
    }

    private void On(CombatEvent e)
    {
        bool mine = e.A?.Team.Index == 0;
        switch (e.Kind)
        {
            case EvKind.Hit: var t = e.A!.Team; if (t.Index == 0) { _combo = t.Combo; _comboDamage = t.ComboDamage; _comboPop = 1; _comboLeft = 1.4f; } Learn(e); break;
            case EvKind.FinisherName when mine && e.Text != null: _move = Loc.T(e.Text); _moveLeft = 1.5f; if (e.Text.Length > 2) Done("nuds".IndexOf(e.Text[^1])); break;
            case EvKind.PerfectGuard: Note(Loc.T("parry"), Kit.Gold); break;
            case EvKind.CounterTrigger: case EvKind.CounterHit when mine: Note(Loc.T("cnt"), Kit.Ember.Lerp(Colors.White, .4f)); break;
            case EvKind.GuardBreak: Note(Loc.T(mine ? "brko" : "brky"), Kit.Ember); break;
            case EvKind.WallSplat: Note(Loc.T("wsp"), Kit.Ember); break;
            case EvKind.NoChakra when mine: Note(Loc.T("nock"), Kit.Frost); break;
            case EvKind.NotReady when mine: Note(Loc.T("ned"), Kit.Frost); break;
            case EvKind.NoSubs when mine: Note(Loc.T("nosub"), Kit.Frost); break;
            case EvKind.UltBlocked: Note(Loc.T("blku"), Kit.Paper); break;
            case EvKind.ClashStart: if (e.Power < .5f) Note(Loc.T("dclash"), Kit.Gold); break;
            case EvKind.ClashEnd: Note(Loc.T(mine ? "clw" : "cll"), mine ? Kit.Gold : Kit.Ember); break;
            case EvKind.AwakenBurst when mine: Banner(Loc.T("aw"), e.A!.Def.Element, 1.1f); break;
            case EvKind.AwakenEnd when mine: Note(Loc.T("awend"), Kit.Dim); break;
            case EvKind.DriveReady when mine: Note(Loc.T("drive"), Kit.Gold); break;
            case EvKind.PhaseTwo: Banner(Loc.T("ph2"), Kit.Dusk, 2.2f); Note(Loc.T("ph2d"), Kit.Dusk.Lerp(Colors.White, .4f)); break;
            case EvKind.UltCine: Banner(Loc.T(e.Text!), e.A!.Def.Element.Lerp(Colors.White, .2f), 1.7f, true); if (mine) Done(9); break;
            case EvKind.Switch: for (int i = 0; i < 2; i++) { _face[i] = Face(W.Teams[i].Active); _face[i + 2] = Face(W.Teams[i].Partner); } break;
            case EvKind.Substitute: if (W.Teams[0].Active.CounterWindow > 0) Done(7); break;
            case EvKind.AssistIn when mine && e.Text == null: Done(8); break;
            case EvKind.ProjectileEnd when mine && e.Power > 0: Done(6); break;
        }
    }

    // ---------------------------------------------------------------- lessons
    private void NextLesson() { _lesson = -1; for (int i = 0; i < 10; i++) if (!SaveGame.Lessons.Contains(i)) { _lesson = i; return; } }
    private void Learn(in CombatEvent e) { if (e.A!.Team.Index == 0 && e.Move is { } m && m.Id.StartsWith("dash")) Done(4); }
    private void Done(int i) { if (!Training || i != _lesson) return; SaveGame.Lessons.Add(i); SaveGame.Save(); _lessonDone = 1.2f; Audio.SfxManager.Play("ui_rank", -4); NextLesson(); }
    private string LessonText() { if (_lesson < 0) return Loc.T("tokd"); bool simple = InputRouter.Device != InputDevice.Touch || GameSettings.TouchMode == 0; return Loc.T(simple && _lesson is 4 or 6 or 9 && simple ? $"st{_lesson}" : $"t{_lesson}"); }

    public override void _Process(double delta)
    {
        float d = (float)delta; _t += d; _bannerAge += d; _noteLeft -= d; _moveLeft -= d; _lessonDone -= d; _comboPop = Mathf.MoveToward(_comboPop, 0, d * 6); _comboLeft -= d; if (_comboLeft <= 0) _combo = 0;
        for (int i = 0; i < 2; i++) { float h = W.Teams[i].Health; if (h < _was[i] - .001f) _hold[i] = .5f; _was[i] = h; if (W.Teams[1 - i].Combo == 0) _hold[i] -= d; if (_hold[i] <= 0) _ghost[i] = Mathf.MoveToward(_ghost[i], h, d * .7f); if (_ghost[i] < h) _ghost[i] = h; }
        if (Training && _lesson == 5 && W.Teams[0].Chakra >= 99.5f) Done(5);
        bool skip = _b.CanSkip; if (_skip!.Visible != skip) { _skip.Visible = skip; _skip.Text = InputRouter.Device == InputDevice.Touch ? Loc.T("skp") + " »" : $"{Loc.T("skp")} {Glyphs.Inline("j")}"; } QueueRedraw();
    }

    // ---------------------------------------------------------------- drawing
    private void Slab(float x, float y, float w, float h, Color c, float lean = 8) { if (w <= .5f) return; DrawColoredPolygon(new Vector2[] { new(x + lean, y), new(x + w + lean, y), new(x + w - lean, y + h), new(x - lean, y + h) }, c); }
    /// <summary>A bar that fills from the outer edge on the left side and mirrors on the right.</summary>
    private void Bar(int side, float y, float h, float inset, float width, float v, Color c, float lean = 8) { float x = side == 0 ? inset : Size.X - inset - width; float w = width * Mathf.Clamp(v, 0, 1); Slab(side == 0 ? x : x + width - w, y, w, h, c, side == 0 ? lean : -lean); }
    private void Write(string s, float x, float y, float w, int size, Color c, HorizontalAlignment a = HorizontalAlignment.Left, bool display = false, int outline = 5, float scale = 1, Vector2 pivot = default) { var f = display ? Kit.Display : Kit.Body; if (scale != 1) DrawSetTransform(pivot * (1 - scale), 0, new(scale, scale)); // animate by scaling, never by font size: each new size rasterises every glyph again
        if (outline > 0) DrawStringOutline(f, new(x, y), s, a, w, size, outline, new Color(Kit.Ink, .85f * c.A)); DrawString(f, new(x, y), s, a, w, size, c); if (scale != 1) DrawSetTransform(default, 0, Vector2.One); }

    public override void _Draw()
    {
        if (!_warm) Warm();
        if (W.Cine != null) { Cinematic(); Banners(); return; }
        if (_b.Phase != BattlePhase.Intro) { for (int i = 0; i < 2; i++) Side(i); Timer(); Combo(); if (Training) Lab(); if (W.Clash != null) Clash(); if (_b.Setup.Mode == GameMode.Survival) Relics(); }
        Banners();
    }

    private bool _warm;
    /// <summary>Draws the big fixed texts once, almost invisible and at their real sizes, while the veil still covers the match start, so the first banner does not stall rasterising glyphs.</summary>
    private void Warm()
    {
        _warm = true; var c = Kit.Paper with { A = .004f }; var texts = new[] { Loc.T("go"), Loc.T("ko"), Loc.T("time"), Loc.T("draw"), Loc.T("rfin"), Loc.T("rnd", 1), Loc.T("rnd", 2), Loc.T("rnd", 3), "0123456789" };
        foreach (var t in texts) Write(t, 0, Size.Y * .47f, Size.X, 138, c, HorizontalAlignment.Center, true, 16); Write("0123456789", 0, Size.Y * .4f, Size.X, 122, c, HorizontalAlignment.Center, true, 12);
    }

    private void Side(int i)
    {
        var t = W.Teams[i]; var f = t.Active; float edge = (i == 0 ? _safe.X : _safe.Z) + 34, top = 26 + _safe.Y, face = 104, bar = edge + face + 18, width = Size.X * .5f - bar - 84; var el = _b.ViewOf(f).Element;
        Portrait(_face[i], i == 0 ? edge : Size.X - edge - face, top, face, t.Awakened ? Kit.Gold : el, i);
        Bar(i, top + 30, 26, bar - 3, width + 6, 1, new Color(Kit.Ink, .85f)); Bar(i, top + 33, 20, bar, width, 1, new Color(1, 1, 1, .1f)); Bar(i, top + 33, 20, bar, width, _ghost[i], new Color(Kit.Ember, .85f));
        var hp = t.Health > .4f ? new Color("7be36a") : t.Health > .2f ? Kit.Gold : Kit.Ember; if (t.Health <= .2f) hp = hp.Lerp(Colors.White, .25f + .25f * Mathf.Sin(_t * 9)); Bar(i, top + 33, 20, bar, width, t.Health, hp); Bar(i, top + 33, 6, bar, width, t.Health, hp.Lightened(.45f), 2);
        string name = Loc.T(f.Def.NameKey); Write(name, i == 0 ? bar : Size.X - bar - width, top + 24, width, 26, Kit.Paper, i == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right);
        for (int k = 0; k < (_b.Setup.BestOfThree ? 2 : 0); k++) { float x = Size.X * .5f + (i == 0 ? -1 : 1) * (74 + k * 30); Slab(x - 9, top + 64, 18, 14, _b.Wins[i] > k ? Kit.Gold : new Color(1, 1, 1, .18f), 3); }
        float cw = width * .78f, y = top + 66; Bar(i, y, 14, bar, cw, 1, new Color(Kit.Ink, .8f), 4); bool full = t.Chakra >= 99.5f; Bar(i, y + 2, 10, bar, cw, t.Chakra / 100, t.Awakened ? Kit.Gold : new Color("3fa8ff").Lerp(Colors.White, full ? .3f + .2f * Mathf.Sin(_t * 8) : 0), 3);
        foreach (float mark in new[] { .28f, .75f }) { float x = i == 0 ? bar + cw * mark : Size.X - bar - cw * mark; DrawLine(new(x, y), new(x, y + 14), new Color(Kit.Ink, .9f), 2); }
        for (int k = 0; k < t.SubCooldown.Length; k++) { float u = 1 - t.SubCooldown[k] / (float)Team.SubRegen, w = 34, x = i == 0 ? bar + k * (w + 8) : Size.X - bar - w - k * (w + 8); Slab(x, y + 22, w, 10, new Color(Kit.Ink, .8f), 3); Slab(x, y + 22, w * u, 10, u >= 1 ? new Color("a8ff9a") : new Color(1, 1, 1, .28f), 3); }
        if (t.Partner is { } mate) Mate(i, t, mate, i == 0 ? edge : Size.X - edge - 66, top + face + 14);
        if (f.State == FighterState.Guard || f.Guard < 99) Bar(i, y + 40, 7, bar, cw * .5f, f.Guard / 100, new Color(Kit.Ember).Lerp(Kit.Frost, f.Guard / 100), 2);
        if (i == 0 && f.CanAwaken) Write(Loc.T("awhint"), bar, y + 74, width, 25, Kit.Gold.Lerp(Colors.White, .5f + .5f * Mathf.Sin(_t * 7)));
    }

    private void Portrait(Texture2D? tex, float x, float y, float s, Color edge, int side)
    {
        if (tex == null) return; float k = side == 0 ? 10 : -10; var p = new Vector2[] { new(x + k, y), new(x + s + k, y), new(x + s - k, y + s), new(x - k, y + s) }; var uv = new Vector2[] { new(0, 0), new(1, 0), new(1, 1), new(0, 1) }; for (int i = 0; i < 4; i++) uv[i] = Kit.FaceUv(side == 1 ? new(1 - uv[i].X, uv[i].Y) : uv[i]);
        DrawPolygon(p, new[] { Colors.White, Colors.White, Colors.White, Colors.White }, uv, tex); DrawPolyline(new[] { p[0], p[1], p[2], p[3], p[0] }, edge, 4, true);
    }

    private void Mate(int i, Team t, Fighter mate, float x, float y)
    {
        bool ready = t.AssistCooldown == 0; Portrait(_face[i + 2], x, y, 66, ready ? _b.ViewOf(mate).Element : new Color(1, 1, 1, .25f), i); if (!ready) { DrawRect(new(x - 4, y, 74, 66 * t.AssistCooldown / (Team.AssistLength * t.Buffs.AssistCooldown)), new Color(Kit.Ink, .72f)); Write($"{Mathf.CeilToInt(t.AssistCooldown / 60f)}", x, y + 44, 66, 28, Kit.Paper, HorizontalAlignment.Center); }
        float g = t.Gauge / 100, w = 150, gx = i == 0 ? x + 84 : x - 18 - w; Slab(gx, y + 46, w, 10, new Color(Kit.Ink, .8f), 3); float gw = w * Mathf.Clamp(g, 0, 1); Slab(i == 0 ? gx : gx + w - gw, y + 46, gw, 10, t.DriveLeft > 0 ? Kit.Gold.Lerp(Colors.White, .4f + .4f * Mathf.Sin(_t * 10)) : Kit.Dusk, 3);
    }

    private void Timer()
    {
        float x = Size.X * .5f, y = 26 + _safe.Y; DrawColoredPolygon(new Vector2[] { new(x - 58, y), new(x + 58, y), new(x + 44, y + 62), new(x - 44, y + 62) }, new Color(Kit.Ink, .85f)); DrawPolyline(new Vector2[] { new(x - 58, y), new(x + 58, y), new(x + 44, y + 62), new(x - 44, y + 62), new(x - 58, y) }, new Color(Kit.Gold, .7f), 2, true);
        int s = Mathf.CeilToInt(_b.Clock); Write(Training ? "∞" : $"{s}", x - 60, y + 46, 120, 44, s <= 10 && !Training ? Kit.Ember : Kit.Paper, HorizontalAlignment.Center, !Training); if (_b.Setup.Mode == GameMode.Survival) Write($"{Game.Instance?.Streak ?? 0}", x - 60, y + 96, 120, 28, Kit.Gold, HorizontalAlignment.Center);
    }

    private void Combo()
    {
        if (_combo >= 2)
        {
            float a = Mathf.Clamp(_comboLeft * 3, 0, 1), y = Size.Y * .4f, x = 60 + _safe.X; const int size = 122; float k = (88 + 34 * _comboPop) / size; var c = _combo >= 35 ? Kit.Ember : _combo >= 20 ? Kit.Gold : Kit.Paper; Write($"{_combo}", x, y, 220, size, c with { A = a }, display: true, outline: 12, scale: k, pivot: new(x, y)); float nx = x + Kit.Display.GetStringSize($"{_combo}", HorizontalAlignment.Left, -1, size).X * k + 14; Write(Loc.T("hits"), nx, y - 6, 200, 34, Kit.Paper with { A = a });
            Write(Loc.T("dmg", Mathf.RoundToInt(_comboDamage)), x, y + 42, 360, 30, Kit.Paper with { A = a }, outline: 9); if (_combo >= 10) Write(Loc.T(_combo >= 35 ? "rk3" : _combo >= 20 ? "rk2" : "rk1"), x, y + 82, 420, 36, c with { A = a }, display: true);
        }
        if (_moveLeft > 0) { float u = Mathf.Min(1, (1.5f - _moveLeft) * 6), a = Mathf.Min(1, _moveLeft * 3); Write(_move, 60 + _safe.X - (1 - u) * 120, Size.Y * .58f, 600, 46, _b.ViewOf(W.Teams[0].Active).Element.Lerp(Colors.White, .25f) with { A = a * u }, display: true, outline: 10); }
    }

    private void Banners()
    {
        if (_bannerAge < _bannerLife)
        {
            float enter = Mathf.Min(1, _bannerAge * 7), leave = Mathf.Min(1, (_bannerLife - _bannerAge) * 5), a = enter * leave; int size = _sub ? 76 : 138; float grow = 1 + (1 - enter) * .7f, y = Size.Y * (_sub ? .8f : .47f), h = _sub ? 62 : 106; Slab(0, y - h, Size.X * a, h * 1.32f, new Color(Kit.Ink, .55f * a), 0); Write(_banner, 0, y, Size.X, size, _bannerColor with { A = a }, HorizontalAlignment.Center, true, 16, grow, new(Size.X * .5f, y - size * .35f));
        }
        if (_noteLeft > 0) { float a = Mathf.Min(1, _noteLeft * 3); Write(_note, 0, Size.Y * .27f, Size.X, 42, _noteColor with { A = a }, HorizontalAlignment.Center, outline: 11); }
    }

    private void Cinematic()
    {
        var c = W.Cine!; if (c.By.Team.Index != 0 || !W.MashEnabled) return; float w = 460, x = Size.X * .5f - w * .5f, y = Size.Y - 92, u = Math.Min(32, c.Mash) / 32f, pulse = .5f + .5f * Mathf.Sin(_t * 18);
        Slab(x, y, w, 20, new Color(Kit.Ink, .8f)); Slab(x, y, w * u, 20, Kit.Gold.Lerp(Kit.Ember, u)); Write($"{Glyphs.Inline("a")}  {Loc.T("mash")}  +{Math.Min(32, c.Mash)}%", 0, y - 14, Size.X, 27, Kit.Paper.Lerp(Kit.Gold, pulse), HorizontalAlignment.Center, outline: 7);
    }

    private void Clash()
    {
        var c = W.Clash!; float w = Size.X * .5f, x = Size.X * .25f, y = Size.Y * .74f, m = .5f + .5f * c.Balance; var (a, b) = (_b.ViewOf(c.A).Element, _b.ViewOf(c.B).Element); Slab(x - 5, y - 5, w + 10, 40, new Color(Kit.Ink, .85f)); Slab(x, y, w * m, 30, a); Slab(x + w * m, y, w * (1 - m), 30, b); DrawCircle(new(x + w * m, y + 15), 20 + 6 * Mathf.Sin(_t * 40), Colors.White); Write(Loc.T("clash"), 0, y - 26, Size.X, 46, Kit.Gold.Lerp(Colors.White, .5f + .5f * Mathf.Sin(_t * 24)), HorizontalAlignment.Center, true, 10);
    }

    private void Relics()
    {
        var held = Game.Instance?.Held; if (held == null) return; for (int i = 0; i < held.Count; i++) { float x = 62 + _safe.X + i % 10 * 46, y = Size.Y * .27f + i / 10 * 46; var hue = Color.FromHsv(held[i] / 10f, .5f, 1); DrawCircle(new(x, y), 20, new Color(Kit.Ink, .8f)); DrawArc(new(x, y), 20, 0, Mathf.Tau, 28, hue, 2.5f, true); DrawString(Kit.Body, new(x - 20, y + 9), Cards.Symbols[held[i]], HorizontalAlignment.Center, 40, 22, hue.Lerp(Colors.White, .3f)); }
    }

    /// <summary>Training Lab panel: frame data of the last move, measured advantage, best combo, dummy mode, current lesson.</summary>
    private void Lab()
    {
        float w = 360, x = Size.X - w - 40 - _safe.Z, y = 214 + _safe.Y; DrawStyleBox(Kit.Box(new Color(Kit.Ink, .78f), new Color(1, 1, 1, .12f), 1, lean: 0, radius: 6), new(x, y, w, 262)); var m = _b.Meter.Last; void Line(int i, string key, string v, Color? c = null) { Write(Loc.T(key), x + 20, y + 38 + i * 34, w - 40, 22, Kit.Dim, outline: 0); Write(v, x + 20, y + 38 + i * 34, w - 40, 23, c ?? Kit.Paper, HorizontalAlignment.Right, outline: 0); }
        int? adv = _b.Meter.Advantage; Line(0, "dmy", Loc.T($"dm{(int)W.Dummy}"), Kit.Gold); Line(1, "t_start", m == null ? "–" : $"{m.Startup} f"); Line(2, "t_act", m == null ? "–" : $"{m.Active + m.ExtraHits * m.HitGap} f"); Line(3, "t_rec", m == null ? "–" : $"{m.Recovery} f"); Line(4, "t_adv", adv is { } v ? $"{v:+0;-0;0} f" : "–", adv >= 0 ? new Color("8dff85") : Kit.Ember); Line(5, "lcombo", $"{_b.Meter.BestCombo}"); Line(6, "t_dmg", $"{Mathf.RoundToInt(_b.Meter.BestDamage)}");
        string text = _lessonDone > 0 ? "✓ " + Loc.T("tok") : LessonText(); bool touch = InputRouter.Device == InputDevice.Touch; float lw = Size.X * (touch ? .38f : .5f), lx = touch ? Size.X * .22f : Size.X * .25f; int fs = touch ? 23 : 27; var size = Kit.Body.GetMultilineStringSize(text, HorizontalAlignment.Center, lw, fs); float ly = Size.Y - 60 - size.Y; DrawStyleBox(Kit.Box(new Color(Kit.Ink, .72f), _lessonDone > 0 ? new Color("8dff85") : new Color(Kit.Gold, .5f), 2, lean: .1f), new(lx - 18, ly - 12, lw + 36, size.Y + 24)); DrawMultilineString(Kit.Body, new(lx, ly + Kit.Body.GetAscent(fs)), text, HorizontalAlignment.Center, lw, fs, -1, Kit.Paper);
    }
}
