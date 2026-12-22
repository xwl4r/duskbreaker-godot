using System;
using System.Linq;
using Duskbreaker.Arenas;
using Duskbreaker.Combat;
using Duskbreaker.Controls;
using Duskbreaker.Core;
using Duskbreaker.Meta;
using Duskbreaker.Settings;
using Duskbreaker.View;
using Godot;

namespace Duskbreaker.UI;

/// <summary>Logo, "press any button" and the copyright line.</summary>
public partial class TitlePage : Page
{
    private Label _press = null!; private float _t;
    protected override void Build()
    {
        var logo = Kit.Text(Loc.T("title"), 150, Kit.Gold, HorizontalAlignment.Center, true); logo.AddThemeColorOverride("font_outline_color", new Color("3a0f12")); logo.AddThemeConstantOverride("outline_size", 22); AddChild(logo.At(0, .22f, 1, .22f, 0, -20, 0, 170));
        AddChild(Kit.Text(Loc.T("tag"), 32, Kit.Paper, HorizontalAlignment.Center).At(0, .22f, 1, .22f, 0, 180, 0, 230)); _press = Kit.Text(Loc.T("press"), 34, Kit.Paper, HorizontalAlignment.Center); AddChild(_press.At(0, .8f, 1, .8f, 0, 0, 0, 50)); AddChild(Kit.Text(Loc.T("rights"), 22, Kit.Paper.Lerp(Kit.Dim, .3f), HorizontalAlignment.Center).At(0, 1, 1, 1, 0, -50, 0, -16));
    }
    public override void _Process(double delta) { _t += (float)delta; _press.Modulate = new Color(1, 1, 1, .55f + .45f * Mathf.Sin(_t * 3)); }
    public override void _Input(InputEvent e) { if (Visible && e is InputEventKey { Pressed: true, Echo: false } or InputEventJoypadButton { Pressed: true } or InputEventMouseButton { Pressed: true } or InputEventScreenTouch { Pressed: true }) { GetViewport().SetInputAsHandled(); Back(); } }
}

public partial class MenuPage : Page
{
    protected override (float, float) Fade => (.5f, 0);
    protected override void Build()
    {
        var safe = Kit.Safe(this); if (G.Stage is { } stage) { stage.Shift = 1.15f; stage.Show(Roster.All[0], SaveGame.Worn[0]); } AddChild(Kit.Text(Loc.T("title"), 84, Kit.Gold, display: true).At(0, 0, 0, 0, 90 + safe.X, 26));
        Button B(string key, Action go, bool primary = false) { var b = Kit.Button(Loc.T(key), go, 520, primary, 36); b.Alignment = HorizontalAlignment.Left; b.CustomMinimumSize = new(520, 74); return b; }
        var col = Kit.Column(10, B("quick", () => G.Open(new SelectPage(GameMode.Quick)), true), B("tour", () => G.Open(new SelectPage(GameMode.Tournament))), B("surv", () => G.Open(new SelectPage(GameMode.Survival))), B("train", () => G.Open(new SelectPage(GameMode.Training))), B("prof", () => G.Open(new ProfilePage())), B("how", () => G.Open(new HowPage())), B("set", () => G.Open(new SettingsPage())));
        if (!OS.HasFeature("mobile")) col.AddChild(B("quit", () => GetTree().Quit())); First = (Control)col.GetChild(0); AddChild(col.At(0, 0, 0, 0, 90 + safe.X, 146));
        AddChild(new RankBadge().At(1, 0, 1, 0, -470 - safe.Z, 40, -50 - safe.Z, 150)); AddChild(Kit.Text(Loc.T("rights"), 22, Kit.Paper.Lerp(Kit.Dim, .4f), HorizontalAlignment.Right).At(1, 1, 1, 1, -760, -48, -40, -14));
    }
    public override void Back() { }
}

/// <summary>Rank title, level, XP bar and shards.</summary>
public partial class RankBadge : Control
{
    public RankBadge() { MouseFilter = MouseFilterEnum.Ignore; CustomMinimumSize = new(420, 122); }
    public override void _Draw()
    {
        var (level, into, need) = SaveGame.LevelOf(SaveGame.Xp); DrawStyleBox(Kit.Box(new Color(Kit.Ink, .8f), new Color(Kit.Gold, .5f), 2), new(default, Size)); var f = Kit.Body; float w = Size.X;
        DrawString(Kit.Display, new(26, 46), Loc.T(SaveGame.TitleKey(level)), HorizontalAlignment.Left, w * .6f, 34, Kit.Gold); DrawString(f, new(w * .5f, 44), Loc.T("lv", level), HorizontalAlignment.Right, w * .5f - 34, 28, Kit.Paper);
        DrawRect(new(26, 58, w - 60, 12), new Color(1, 1, 1, .14f)); DrawRect(new(26, 58, (w - 60) * into / need, 12), Kit.Gold); DrawString(f, new(26, 100), $"{into} / {need} {Loc.T("xpn")}", HorizontalAlignment.Left, w * .45f, 22, Kit.Dim); DrawString(f, new(w * .35f, 100), $"◆ {SaveGame.Shards} {Loc.T("sdn")}", HorizontalAlignment.Right, w * .65f - 34, 22, Kit.Frost);
    }
}

/// <summary>Fighter, partner, opponent and arena on one page, with the highlighted fighter live on stage.</summary>
public partial class SelectPage : Page
{
    protected override (float, float) Fade => (.46f, 250);
    private FighterDef? _splash;
    private enum Slot { Me, Mate, Foe, Arena }
    private static FighterDef _me = Roster.All[0]; private static FighterDef? _mate = Roster.All[1], _foe; private static int _arena = -1, _level = 1; // remembered between visits
    private readonly GameMode _mode; private Slot _slot; private FighterDef _look = _me; private int _palette;
    public SelectPage() : this(GameMode.Quick) { }
    public SelectPage(GameMode mode) { _mode = mode; _look = _me; _palette = SaveGame.Worn[_me.Index]; }

    private Slot[] Slots => _mode is GameMode.Quick or GameMode.Training ? new[] { Slot.Me, Slot.Mate, Slot.Foe, Slot.Arena } : new[] { Slot.Me, Slot.Mate };
    private static string Who(FighterDef? d, string none) => d == null ? Loc.T(none) : Loc.T(d.NameKey);

    protected override void Build()
    {
        var safe = Kit.Safe(this); Header(Loc.T(_mode switch { GameMode.Quick => "quick", GameMode.Tournament => "tour", GameMode.Survival => "surv", _ => "train" })); if (G.Stage is { } stage) { stage.Shift = .12f; stage.Show(_look, _look == _me ? _palette : 0); } if (_slot == Slot.Arena && _arena >= 0) G.Stage?.SetArena(_arena);
        var tabs = Kit.Row(14); foreach (var s in Slots)
        {
            var b = Kit.Button($"{Loc.T(s switch { Slot.Me => "you", Slot.Mate => "mate", Slot.Foe => "opp", _ => "s_stage" })}: {s switch { Slot.Me => Who(_me, "rand"), Slot.Mate => Who(_mate, "solo"), Slot.Foe => Who(_foe, "rand"), _ => _arena < 0 ? Loc.T("rand") : Loc.T($"ar{_arena}") }}", () => Go(s), 0, s == _slot, 26); b.CustomMinimumSize = new(300, 66); b.ClipText = true; b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; tabs.AddChild(b);
        }
        float tw = Math.Min(Slots.Length * 380, 1480); AddChild(tabs.At(0, 0, 0, 0, 60 + safe.X, 112, 60 + safe.X + tw, 178));
        if (_slot != Slot.Arena) Info(safe); Options(safe); Strip(safe);
    }

    private void Info(Vector4 safe)
    {
        var d = _look; float hp = (d.Hp - 1250) / 300, sp = (d.Speed - 8.2f) / 3.6f, pw = (d.Power - .85f) / .32f; var style = Loc.T($"sy{(int)d.Style}"); bool locked = !SaveGame.Unlocked(d.Index); var el = d.Element.Lerp(Colors.White, .25f);
        var splash = new NameSplash(Loc.T(d.NameKey), d.Element, _splash != d); _splash = d;
        Control Block(string head, string body) { var c = Kit.Column(0, Kit.Text(head.ToUpperInvariant(), 22, el), Kit.Text(body, 27, wrap: true)); c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; return c; }
        var col = Kit.Column(5, splash, Kit.Text($"{Loc.T(d.TitleKey)} · {style}", 24, Kit.Dim), new StatBar(Loc.T("shp"), hp, d.Element), new StatBar(Loc.T("ssp"), sp, d.Element), new StatBar(Loc.T("spw"), pw, d.Element),
            Kit.Gap(h: 4), Kit.Row(18, Block(Loc.T("ju"), Loc.T(d.JutsuKey)), Block(Loc.T("ults"), Loc.T(d.UltimateKey))), Kit.Text(Loc.T(d.AboutKey), 22, Kit.Dim, wrap: true)); if (locked) col.AddChild(Kit.Text("✕ " + Loc.T("lkt"), 24, Kit.Ember, wrap: true));
        var panel = Kit.Panel(col, 580); panel.AddThemeStyleboxOverride("panel", Kit.Box(new Color(Kit.Ink, .86f), new Color(d.Element, .55f), 2, 24, 14, 0, 6)); AddChild(panel.At(0, 0, 0, 0, 60 + safe.X, 196, 640 + safe.X));
    }

    private void Options(Vector4 safe)
    {
        var col = Kit.Column(10); if (_mode != GameMode.Training) col.AddChild(Stepper.Of(Loc.T("diff"), new[] { Loc.T("easy"), Loc.T("mid"), Loc.T("hard") }, () => _level, v => _level = v));
        if (_mode == GameMode.Quick) col.AddChild(Stepper.Of(Loc.T("fmt"), new[] { Loc.T("r1q"), Loc.T("bo3") }, () => GameSettings.BestOfThree ? 1 : 0, v => { GameSettings.BestOfThree = v == 1; GameSettings.Commit(); }));
        if (_slot == Slot.Me)
        {
            int f = _me.Index; col.AddChild(new Stepper(Loc.T("sk"), () => Loc.T(Palette.All[_palette].NameKey), d => { _palette = (_palette + d + Palette.All.Length) % Palette.All.Length; if (SaveGame.Owns(f, _palette)) { SaveGame.Worn[f] = _palette; SaveGame.Save(); } _look = _me; Rebuild(); }));
            if (!SaveGame.Owns(f, _palette))
            {
                var p = Palette.All[_palette]; if (p.Price > 0) col.AddChild(Kit.Button($"{Loc.T("buy")} ◆ {p.Price}", () => { if (SaveGame.Buy(f, _palette)) { SaveGame.Worn[f] = _palette; SaveGame.Save(); Audio.SfxManager.Play("ui_rank"); } else { G.Toast(Loc.T("nosd")); Audio.SfxManager.Play("ui_error"); } Rebuild(); })); else col.AddChild(Kit.Text(p.Level > 0 ? Loc.T("lkl", p.Level) : Loc.T("lkt"), 22, Kit.Ember, HorizontalAlignment.Center, wrap: true));
            }
        }
        var start = Kit.Button(Loc.T(_mode switch { GameMode.Quick => "fight", GameMode.Tournament => "stour", GameMode.Survival => "ssurv", _ => "strain" }), Start, 420, true, 38); start.CustomMinimumSize = new(420, 88); col.AddChild(start); AddChild(col.At(1, 1, 1, 1, -480 - safe.Z, 0, -60 - safe.Z, -190));
    }

    private void Strip(Vector4 safe)
    {
        var row = Kit.Row(14);
        if (_slot == Slot.Arena) { for (int i = -1; i < 4; i++) { int a = i; var b = Kit.Button(a < 0 ? Loc.T("rand") : Loc.T($"ar{a}"), () => { _arena = a; Rebuild(); }, 210, a == _arena, 28); b.CustomMinimumSize = new(210, 130); if (a >= 0) b.FocusEntered += () => G.Stage?.SetArena(a); if (a == _arena) First = b; row.AddChild(b); } }
        else
        {
            if (_slot != Slot.Me) { var none = Kit.Button(Loc.T(_slot == Slot.Mate ? "solo" : "rand"), () => Pick(null), 150, (_slot == Slot.Mate ? _mate : _foe) == null, 24); none.CustomMinimumSize = new(150, 146); row.AddChild(none); }
            foreach (var d in Roster.All)
            {
                if (_slot == Slot.Mate && d == _me) continue; var chosen = _slot switch { Slot.Me => _me, Slot.Mate => _mate, _ => _foe }; var t = new FighterTile(d, d == chosen, !SaveGame.Unlocked(d.Index)); t.Pressed += () => Pick(d); t.FocusEntered += () => Look(d); t.MouseEntered += () => { if (InputRouter.Device == InputDevice.Keyboard) Look(d); }; row.AddChild(t); if (d == chosen) First = t;
            }
        }
        AddChild(row.At(.5f, 1, .5f, 1, 0, -170, 0, -22));
    }

    private void Look(FighterDef d) { if (_look == d) return; _look = d; G.Stage?.Show(d, d == _me ? _palette : 0); foreach (var c in GetChildren()) if (c is PanelContainer p) { RemoveChild(p); p.QueueFree(); Info(Kit.Safe(this)); break; } }

    private void Pick(FighterDef? d)
    {
        if (d != null && !SaveGame.Unlocked(d.Index)) { Audio.SfxManager.Play("ui_error"); G.Toast(Loc.T("lkt")); return; }
        Audio.SfxManager.Play("ui_select"); switch (_slot) { case Slot.Me: _me = d!; _palette = SaveGame.Worn[d!.Index]; if (_mate == _me) _mate = Game.RandomFighter(_me); break; case Slot.Mate: _mate = d; break; case Slot.Foe: _foe = d; break; }
        if (d != null) _look = d; int next = Array.IndexOf(Slots, _slot) + 1; if (next < Slots.Length) _slot = Slots[next]; Rebuild(); Pulse((d?.Element ?? Colors.White).Lerp(Colors.White, .4f));
    }
    private void Go(Slot s) { Audio.SfxManager.Play("ui_move"); _slot = s; _look = s switch { Slot.Mate => _mate ?? _me, Slot.Foe => _foe ?? _me, _ => _me }; Rebuild(); }

    private void Start()
    {
        if (!SaveGame.Owns(_me.Index, _palette)) _palette = SaveGame.Worn[_me.Index];
        switch (_mode) { case GameMode.Quick: G.StartQuick(_me, _mate, _foe, _arena, _level); break; case GameMode.Training: G.StartTraining(_me, _mate, _foe, _arena); break; case GameMode.Tournament: G.StartTournament(_me, _mate, _level); break; default: G.StartSurvival(_me, _mate, _level); break; }
    }
    public override void Back() { int i = Array.IndexOf(Slots, _slot); if (i > 0) Go(Slots[i - 1]); else base.Back(); }
}

public partial class StatBar : Control
{
    private readonly string _name; private readonly float _v; private readonly Color _c;
    public StatBar() : this("", 0, Colors.White) { }
    public StatBar(string name, float v, Color c) { (_name, _v, _c) = (name, Mathf.Clamp(v, .08f, 1), c); CustomMinimumSize = new(0, 32); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw()
    {
        bool r = IsLayoutRtl(); const float lab = 136, num = 40; int n = Mathf.RoundToInt(_v * 10); DrawString(Kit.Body, new(r ? Size.X - lab : 0, 25), _name, r ? HorizontalAlignment.Right : HorizontalAlignment.Left, lab, Kit.Fit(Kit.Body, _name, 22, lab), Kit.Paper.Lerp(Kit.Dim, .35f)); float w = Size.X - lab - 14 - num, cell = w / 10;
        for (int i = 0; i < 10; i++) { float x = cell * i, at = r ? w - x - cell : lab + 14 + x; Vector2 a = new(at + 4, 6), b = new(at + cell - 1, 6), c = new(at + cell - 5, 28), d = new(at, 28); DrawColoredPolygon(new[] { a, b, c, d }, i < n ? _c.Lerp(Colors.White, i < 3 ? 0 : .1f) : new Color(1, 1, 1, .12f)); }
        DrawString(Kit.Body, new(r ? 0 : Size.X - num, 25), $"{n}", r ? HorizontalAlignment.Left : HorizontalAlignment.Right, num, 24, Kit.Paper);
    }
}

/// <summary>The fighter's name on a slab in their element colour; the slab sweeps in and the name slides after it when it is shown for a new fighter.</summary>
public partial class NameSplash : Control
{
    private readonly string _name; private readonly Color _c; private float _age; private int _size; private float _fitW;
    public NameSplash() : this("", Colors.White, false) { }
    public NameSplash(string name, Color c, bool animate) { (_name, _c) = (name, c); _age = animate && Kit.Animated ? 0 : 1; CustomMinimumSize = new(0, 88); MouseFilter = MouseFilterEnum.Ignore; SetProcess(_age < 1); }
    public override void _Process(double delta) { _age += (float)delta * 4.2f; if (_age >= 1) { _age = 1; SetProcess(false); } QueueRedraw(); }
    public override void _Draw()
    {
        bool r = IsLayoutRtl(); float w = Size.X, h = Size.Y, t = Kit.Ease(_age), lean = 20, x1 = w * t; Vector2 P(float x, float y) => new(r ? w - x : x, y);
        var solid = _c with { A = .95f }; var faint = _c with { A = .14f }; DrawPolygon(new[] { P(lean, 4), P(Math.Max(lean + 1, x1), 4), P(Math.Max(1, x1 - lean), h - 4), P(0, h - 4) }, new[] { solid, faint, faint, solid });
        if (_age < 1) DrawColoredPolygon(new[] { P(lean, 4), P(x1, 4), P(x1 - lean, h - 4), P(0, h - 4) }, new Color(1, 1, 1, (1 - _age) * .55f));
        float avail = w - 56; if (_size == 0 || _fitW != avail) { _fitW = avail; _size = Kit.Fit(Kit.Display, _name, 82, avail); }
        float tx = 34 + (1 - t) * -70, ty = h * .5f + _size * .32f; var f = Kit.Display; var ink = new Color(.06f, .03f, .1f, t);
        DrawStringOutline(f, new(r ? w - tx - avail : tx, ty), _name, r ? HorizontalAlignment.Right : HorizontalAlignment.Left, avail, _size, 10, ink); DrawString(f, new(r ? w - tx - avail : tx, ty), _name, r ? HorizontalAlignment.Right : HorizontalAlignment.Left, avail, _size, Colors.White with { A = t });
    }
}

/// <summary>Angled portrait button. The focused tile rises and glows; the chosen one keeps an element-coloured frame and band.</summary>
public partial class FighterTile : Button
{
    private readonly FighterDef _d; private readonly bool _on, _locked; private readonly Texture2D _face; private float _f;
    public FighterTile() : this(Roster.All[0], false, false) { }
    public FighterTile(FighterDef d, bool on, bool locked)
    {
        (_d, _on, _locked) = (d, on, locked); _face = GD.Load<Texture2D>(d.Portrait); CustomMinimumSize = new(140, 146); Kit.Ticks(this); foreach (var s in new[] { "normal", "hover", "pressed", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        Resized += () => PivotOffset = new(Size.X * .5f, Size.Y); FocusEntered += Wake; FocusExited += Wake; MouseEntered += Wake; MouseExited += Wake; SetProcess(false);
    }
    private bool Lit => (HasFocus() && InputRouter.Device != InputDevice.Touch) || IsHovered();
    private void Wake() { if (Kit.Animated) SetProcess(true); else { _f = Lit ? 1 : 0; Scale = Vector2.One * (1 + .1f * _f); QueueRedraw(); } }
    public override void _Process(double delta) { float f = Mathf.MoveToward(_f, Lit ? 1 : 0, (float)delta * 8); if (f != _f) { _f = f; float s = 1 + .1f * Kit.Ease(f); Scale = new(s, s); QueueRedraw(); } else SetProcess(false); }
    public override void _Draw()
    {
        float k = 16, w = Size.X, h = Size.Y; var p = new Vector2[] { new(k, 0), new(w + k, 0), new(w - k, h), new(-k, h) }; var uv = new Vector2[p.Length]; for (int i = 0; i < 4; i++) uv[i] = Kit.FaceUv(new((p[i].X + k) / (w + 2 * k), p[i].Y / h)); var tint = _locked ? new Color(.12f, .1f, .16f) : Colors.White;
        bool f = HasFocus() && InputRouter.Device != InputDevice.Touch; var edge = new[] { p[0], p[1], p[2], p[3], p[0] };
        if (_f > .01f) { DrawPolyline(edge, new Color(Kit.Gold, .22f * _f), 16, true); DrawPolyline(edge, new Color(Kit.Gold, .3f * _f), 10, true); }
        DrawPolygon(p, new[] { tint, tint, tint, tint }, uv, _face); var band = _on ? _d.Element.Darkened(.45f) with { A = .92f } : new Color(Kit.Ink, .8f); float bh = 38; DrawColoredPolygon(new Vector2[] { new(-k + k * bh / h * 0 + 7, h - bh), new(w - k + 7, h - bh), new(w - k, h), new(-k, h) }, band);
        string name = _locked ? "?" : Loc.T(_d.NameKey); DrawString(Kit.Body, new(-4, h - 10), name, HorizontalAlignment.Center, w - 4, Kit.Fit(Kit.Body, name, 24, w - 24), Kit.Paper);
        DrawPolyline(edge, f ? Kit.Gold : _on ? _d.Element.Lerp(Colors.White, .2f) : new Color(1, 1, 1, .28f), f ? 6 : _on ? 6 : 2, true);
    }
}

/// <summary>The tournament ladder: three rivals, then Eclipse.</summary>
public partial class BracketPage : Page
{
    protected override float Shade => .55f;
    protected override void Build()
    {
        Header(Loc.T("tour")); AddChild(new Ladder().At(0, .5f, 1, .5f, 80, -190, -80, 170)); var foe = G.Ladder[Math.Min(3, G.LadderStage)];
        var b = Kit.Button(Loc.T("bt", Loc.T(foe.NameKey)), G.FightStage, 460, true, 34); First = b; AddChild(b.At(.5f, 1, .5f, 1, -230, -130, 230, -50));
        if (G.LadderStage == 3) AddChild(Kit.Text(Loc.T("r1"), 30, Kit.Dusk.Lerp(Colors.White, .4f), HorizontalAlignment.Center).At(0, 0, 1, 0, 0, 130, 0, 180));
    }
    public override void Back() { if (G.Battle != null || G.LadderStage > 0) G.GoHome(); else base.Back(); }

    private partial class Ladder : Control
    {
        public Ladder() { MouseFilter = MouseFilterEnum.Ignore; LayoutDirection = LayoutDirectionEnum.Ltr; }
        public override void _Draw()
        {
            var g = Game.Instance; float w = Size.X, y = 160; var me = g.Setup.Player; float X(int i) => w * (.1f + .2f * i);
            for (int i = 0; i < 4; i++) DrawLine(new(X(i) + 85, y), new(X(i + 1) - 85, y - (i == 3 ? 12 : 0)), i < g.LadderStage ? Kit.Gold : new Color(1, 1, 1, .25f), 6, true);
            Face(me, X(0), y, 78, me.Element, 1, Loc.T("you")); for (int i = 0; i < 4; i++) { var d = g.Ladder[i]; bool beat = i < g.LadderStage, now = i == g.LadderStage; Face(d, X(i + 1), y, d.IsBoss ? 98 : 74, now ? Kit.Gold : beat ? Kit.Dim : d.Element, beat ? .3f : 1, Loc.T("stage", i + 1)); if (beat) DrawString(Kit.Display, new(X(i + 1) - 60, y + 24), "✕", HorizontalAlignment.Center, 120, 80, Kit.Ember); }
        }
        private void Face(FighterDef d, float x, float y, float r, Color edge, float light, string under)
        {
            var p = new Vector2[6]; var uv = new Vector2[6]; for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6 + .26f; var q = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); p[i] = new Vector2(x, y) + q * r; uv[i] = Kit.FaceUv(q * .5f + new Vector2(.5f, .5f)); } var t = new Color(light, light, light);
            DrawPolygon(p, Enumerable.Repeat(t, 6).ToArray(), uv, GD.Load<Texture2D>(d.Portrait)); DrawPolyline(p.Append(p[0]).ToArray(), edge, 6, true); DrawString(Kit.Display, new(x - 120, y + r + 46), Loc.T(d.NameKey), HorizontalAlignment.Center, 240, 34, Kit.Paper); DrawString(Kit.Body, new(x - 120, y + r + 78), under, HorizontalAlignment.Center, 240, 20, Kit.Dim);
        }
    }
}

public partial class ProfilePage : Page
{
    protected override float Shade => .5f;
    protected override void Build()
    {
        Header(Loc.T("prof")); var left = Kit.Column(16, new RankBadge(), Kit.Text($"{Loc.T("wins", SaveGame.Wins)}   ·   ◆ {SaveGame.Shards}", 26), Kit.Text($"{Loc.T("tour")}: {SaveGame.Titles}", 24, Kit.Dim), Kit.Text($"{Loc.T("surv")}: {Loc.T("best", SaveGame.BestSurvival)}", 24, Kit.Dim), Kit.Text($"{Loc.T("lcombo")}: {SaveGame.BestCombo}", 24, Kit.Dim));
        var faces = Kit.Row(22); foreach (var d in Roster.All) faces.AddChild(Kit.Column(4, Kit.Picture(d.Portrait, 62), Kit.Text(SaveGame.FighterWins[d.Index].ToString(), 22, d.Element.Lerp(Colors.White, .3f), HorizontalAlignment.Center))); left.AddChild(faces);
        var right = Kit.Column(18, Kit.Text(Loc.T("mis"), 40, Kit.Gold, display: true)); for (int i = 0; i < 3; i++) { var m = SaveGame.Missions[SaveGame.Active[i]]; right.AddChild(new MissionRow(Loc.T(m.Key, m.Goal), SaveGame.Progress[i], m.Goal, m.Reward)); }
        AddChild(Kit.Row(40, Kit.Panel(left, 640), Kit.Panel(right, 720)).At(.5f, 0, .5f, 0, -700, 150, 700));
    }
}

public partial class MissionRow : Control
{
    private readonly string _text; private readonly int _n, _goal, _pay;
    public MissionRow() : this("", 0, 1, 0) { }
    public MissionRow(string text, int n, int goal, int pay) { (_text, _n, _goal, _pay) = (text, Math.Min(n, goal), goal, pay); CustomMinimumSize = new(0, 98); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw() { bool r = IsLayoutRtl(); float w = Size.X; DrawString(Kit.Body, new(r ? 130 : 0, 32), _text, r ? HorizontalAlignment.Right : HorizontalAlignment.Left, w - 130, 25, Kit.Paper); DrawString(Kit.Body, new(r ? 0 : w - 120, 32), $"◆ {_pay}", r ? HorizontalAlignment.Left : HorizontalAlignment.Right, 120, 24, Kit.Frost); DrawRect(new(0, 50, w, 12), new Color(1, 1, 1, .13f)); float k = w * _n / _goal; DrawRect(new(r ? w - k : 0, 50, k, 12), Kit.Gold); DrawString(Kit.Body, new(0, 88), $"{_n} / {_goal}", HorizontalAlignment.Center, w, 22, Kit.Dim); }
}

/// <summary>Controls and systems, plus the combo names of every fighter.</summary>
public partial class HowPage : Page
{
    private int _who;
    protected override float Shade => .6f;
    protected override void Build()
    {
        Header(Loc.T("how")); bool pro = InputRouter.Device == InputDevice.Touch && GameSettings.TouchMode == 1; var d = Roster.All[_who]; var col = Kit.Column(16);
        var pick = new Stepper(Loc.T("kit", Loc.T(d.NameKey)), () => Loc.T(d.NameKey), s => { _who = (_who + s + 7) % 7; Rebuild(); }); First = pick; col.AddChild(pick); foreach (var (k, r) in new[] { ("k_n", ComboRoute.Neutral), ("k_u", ComboRoute.Up), ("k_d", ComboRoute.Down), ("k_s", ComboRoute.Side) }) col.AddChild(Kit.Row(18, Kit.Text(Loc.T(d.RouteKey(r)), 25, d.Element.Lerp(Colors.White, .3f)), Kit.Text(Loc.T(k), 23, Kit.Dim, wrap: true)));
        foreach (var (title, body) in new[] { ("h_mix", "h_mixd"), ("h_ch", "h_chd"), ("ju", pro ? "h_jud" : "sh_jud"), ("ds", pro ? "h_dsd" : "sh_dsd"), ("ul", pro ? "h_uld" : "sh_uld"), ("sw", "h_swd"), ("h_sv", "h_svd"), ("h_nm", "h_nmd"), ("h_dc", "h_dcd"), ("h_pa", "h_pad"), ("h_gb", "h_gbd"), ("h_ct", "h_ctd"), ("h_awt", "h_awd"), ("sp", "h_spd"), ("h_ls", "h_lsd"), ("h_cl", "h_cld"), ("h_pw", "h_pwd"), ("h_kb", "#keys"), ("h_gp", "#pad") }) { var head = Kit.Text(Loc.T(title), 28, Kit.Gold); var row = Kit.Column(2, head, Kit.Text(body switch { "#keys" => "WASD  ·  " + List(InputRouter.KeyName), "#pad" => List(b => Glyphs.Pad(InputRouter.Pad[b])), _ => Loc.T(body) }, 23, Kit.Paper, wrap: true)); row.FocusMode = FocusModeEnum.All; row.FocusEntered += () => head.Modulate = new Color(1.5f, 1.3f, 1); row.FocusExited += () => head.Modulate = Colors.White; col.AddChild(row); }
        AddChild(Kit.Panel(Kit.Scroll(col)).At(.1f, 0, .9f, 1, 0, 130, 0, -40));
    }
    /// <summary>Written from the live bindings, so it stays right after a remap.</summary>
    private static string List(Func<Btn, string> name) => string.Join("  ·  ", PadMap.Actions.Select(a => $"{name(a.Button)} {Loc.T(a.Key)}"));
}

public partial class AboutPage : Page
{
    protected override float Shade => .6f;
    protected override void Build()
    {
        Header(Loc.T("about")); var col = Kit.Column(18, Kit.Text(Loc.T("rights"), 30, Kit.Gold), Kit.Text(Loc.T("crd"), 34, Kit.Gold, display: true)); foreach (var k in new[] { "cr1", "cr2", "cr3", "cr4", "cr5", "cr6" }) col.AddChild(Kit.Text(Loc.T(k), 23, wrap: true));
        col.AddChild(Kit.Text(Loc.T("prv"), 34, Kit.Gold, display: true)); col.AddChild(Kit.Text(Loc.T("prvd"), 23, wrap: true)); foreach (var c in col.GetChildren()) ((Control)c).FocusMode = FocusModeEnum.All; AddChild(Kit.Panel(Kit.Scroll(col)).At(.12f, 0, .88f, 1, 0, 130, 0, -40));
    }
}
