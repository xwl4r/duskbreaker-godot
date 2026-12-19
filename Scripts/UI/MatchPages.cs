using System;
using System.Linq;
using Duskbreaker.Audio;
using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.Meta;
using Godot;

namespace Duskbreaker.UI;

public partial class PausePage : Page
{
    protected override float Shade => .6f;
    protected override void Build()
    {
        var col = Kit.Column(14, Kit.Text(Loc.T("pause"), 70, Kit.Gold, HorizontalAlignment.Center, true)); var go = Kit.Button(Loc.T("resume"), G.Resume, 460, true); First = go; col.AddChild(go); bool train = G.Setup.Mode == GameMode.Training;
        if (train) { string[] names = { Loc.T("dm0"), Loc.T("dm1"), Loc.T("dm2"), Loc.T("dm3") }; col.AddChild(Stepper.Of(Loc.T("dmy"), names, () => (int)G.Battle!.World.Dummy, v => G.Battle!.World.Dummy = (DummyMode)v)); col.AddChild(Kit.Button(Loc.T("rpos"), () => { G.Battle!.ResetPositions(); G.Resume(); }, 460)); }
        else col.AddChild(Kit.Button(Loc.T("rst"), G.Restart, 460));
        col.AddChild(Kit.Button(Loc.T("how"), () => G.Open(new HowPage()), 460)); col.AddChild(Kit.Button(Loc.T("set"), () => G.Open(new SettingsPage()), 460)); col.AddChild(Kit.Button(Loc.T("menu"), G.GoHome, 460)); AddChild(col.At(.5f, .5f, .5f, .5f, -240, -300, 240, 300));
    }
    public override void Back() => G.Resume();
}

/// <summary>Survival: choose one of three upgrades.</summary>
public partial class CardsPage : Page
{
    private readonly int[] _cards;
    public CardsPage() : this(new[] { 0, 1, 2 }) { }
    public CardsPage(int[] cards) => _cards = cards;
    protected override float Shade => .6f;
    protected override void Build()
    {
        AddChild(Kit.Text(Loc.T("pk1"), 60, Kit.Gold, HorizontalAlignment.Center, true).At(0, 0, 1, 0, 0, 70, 0, 150)); AddChild(Kit.Text(Loc.T("streak", G.Streak), 28, Kit.Paper, HorizontalAlignment.Center).At(0, 0, 1, 0, 0, 152, 0, 196));
        var row = Kit.Row(46); foreach (int c in _cards) { var t = new CardTile(c); t.Pressed += () => { SfxManager.Play("ui_rank"); G.TakeCard(c); }; row.AddChild(t); First ??= t; } AddChild(row.At(.5f, .5f, .5f, .5f, -526, -190, 526, 230));
    }
    public override void Back() { }
}

public partial class CardTile : Button
{
    private readonly int _card; private float _rise;
    public CardTile() : this(0) { }
    public CardTile(int card) { _card = card; CustomMinimumSize = new(320, 420); Kit.Ticks(this); foreach (var s in new[] { "normal", "hover", "pressed", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty()); var d = Kit.Text(Loc.T($"cd{card}d"), 24, Kit.Dim, HorizontalAlignment.Center, wrap: true); AddChild(d.At(0, 0, 1, 1, 30, 270, -30, -30)); }
    public override void _Process(double delta) { float want = HasFocus() || IsHovered() ? 1 : 0; if (Math.Abs(want - _rise) > .001f) { _rise = Mathf.MoveToward(_rise, want, (float)delta * 7); QueueRedraw(); } }
    public override void _Draw()
    {
        var hue = Color.FromHsv(_card / 10f, .5f, 1); float w = Size.X, up = _rise * -14; DrawStyleBox(Kit.Box(new Color("22143a").Lerp(new Color("43265f"), _rise), hue.Lerp(Kit.Gold, _rise), 3 + (int)(_rise * 3), lean: .05f, radius: 14), new(0, up, w, Size.Y)); DrawCircle(new(w * .5f, 110 + up), 62, new Color(hue, .22f)); DrawArc(new(w * .5f, 110 + up), 62, 0, Mathf.Tau, 48, hue, 4, true);
        DrawString(Kit.Body, new(0, 136 + up), Cards.Symbols[_card], HorizontalAlignment.Center, w, 72, hue.Lerp(Colors.White, .4f)); DrawString(Kit.Display, new(16, 236 + up), Loc.T($"cd{_card}"), HorizontalAlignment.Center, w - 32, 36, Kit.Paper);
    }
}

/// <summary>Rank, rewards and what to do next.</summary>
public partial class ResultPage : Page
{
    private readonly MatchReport _r; private readonly MatchReward _w; private readonly int _winner; private readonly bool _unlocked; private bool _sung;
    public ResultPage() : this(new(false, new(), 0, false), new("B", 0, 0, 0, new(), new()), -1, false) { }
    public ResultPage(MatchReport r, MatchReward w, int winner, bool unlocked) => (_r, _w, _winner, _unlocked) = (r, w, winner, unlocked);
    protected override float Shade => .5f;

    protected override void Build()
    {
        var mode = G.Setup.Mode; bool won = _winner == 0; string title = _r.TournamentWon ? Loc.T("champ") : mode == GameMode.Survival ? Loc.T("streak", _r.SurvivalWins) : Loc.T(_winner < 0 ? "draw" : won ? "win" : "lose"); if (!_sung) { _sung = true; SfxManager.Play("ui_rank"); }
        var left = Kit.Column(4, Kit.Text(Loc.T("rank"), 26, Kit.Dim, HorizontalAlignment.Center), Kit.Text(_w.Rank, 190, _w.Rank switch { "SS" => Kit.Gold, "S" => Kit.Gold.Lerp(Colors.White, .3f), "A" => Kit.Frost, _ => Kit.Dim }, HorizontalAlignment.Center, true));
        foreach (var f in _w.Feats) { var chip = Kit.Text("★ " + Loc.T(f), 23, Kit.Gold, HorizontalAlignment.Center); chip.AddThemeStyleboxOverride("normal", Kit.Box(new Color("3a2110"), new Color(Kit.Gold, .7f), 2, 18, 4)); left.AddChild(chip); }
        var s = _r.Stats; var right = Kit.Column(10, Pair("lcombo", $"{s.BestCombo}"), Pair("t_total", $"{Mathf.RoundToInt(s.Damage)}"), Pair("h_pa", $"{s.Parries}"), Pair("h_ct", $"{s.Counters}"), Pair("h_gb", $"{s.GuardBreaks}"), Kit.Gap(h: 8), Kit.Text($"{Loc.T("gxp", _w.Xp)}     {Loc.T("gsd", _w.Shards)}", 28, Kit.Frost), new RankBadge());
        if (_w.LevelsGained > 0) right.AddChild(Kit.Text(Loc.T("lvup", SaveGame.Level), 30, Kit.Gold)); foreach (var m in _w.MissionsDone) { var x = SaveGame.Missions.First(q => q.Key == m); right.AddChild(Kit.Text($"✓ {Loc.T(m, x.Goal)} · {Loc.T("mdone", x.Reward)}", 21, Kit.Gold, wrap: true)); } if (_unlocked) right.AddChild(Kit.Text(Loc.T("unl"), 25, Kit.Dusk.Lerp(Colors.White, .4f), wrap: true));
        AddChild(Kit.Text(title, 92, won || _r.SurvivalWins > 0 ? Kit.Gold : Kit.Paper, HorizontalAlignment.Center, true).At(0, 0, 1, 0, 0, 30, 0, 150)); if (mode == GameMode.Survival) AddChild(Kit.Text(Loc.T("best", SaveGame.BestSurvival), 26, Kit.Dim, HorizontalAlignment.Center).At(0, 0, 1, 0, 0, 142, 0, 178));
        AddChild(Kit.Row(34, Kit.Panel(left, 400), Kit.Panel(right, 640)).At(.5f, 0, .5f, 0, -540, 186, 540));
        var row = Kit.Row(26); bool more = mode == GameMode.Tournament && won && !_r.TournamentWon; if (more) row.AddChild(Kit.Button(Loc.T("next"), () => G.Open(new BracketPage()), 340, true)); else if (mode == GameMode.Tournament && won) row.AddChild(Kit.Button(Loc.T("newt"), () => G.StartTournament(G.Setup.Player, G.Setup.Mate, G.Setup.Level), 340, true)); else row.AddChild(Kit.Button(Loc.T(mode == GameMode.Quick ? "again" : "retry"), G.Rematch, 340, true));
        row.AddChild(Kit.Button(Loc.T("menu"), G.GoHome, 340)); First = (Control)row.GetChild(0); AddChild(row.At(.5f, 1, .5f, 1, -353, -100, 353, -34));
    }
    private static Control Pair(string key, string value) => Kit.Row(10, Kit.Text(Loc.T(key), 24, Kit.Dim), Kit.Gap(grow: true), Kit.Text(value, 26));
    public override void Back() => G.GoHome();
}
