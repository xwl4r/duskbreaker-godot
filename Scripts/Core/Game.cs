using System;
using System.Collections.Generic;
using System.Linq;
using Duskbreaker.Audio;
using Duskbreaker.Combat;
using Duskbreaker.Controls;
using Duskbreaker.Meta;
using Duskbreaker.Settings;
using Duskbreaker.UI;
using Godot;

namespace Duskbreaker.Core;

/// <summary>Root of the game: services, the page stack, and the flow of the four modes.</summary>
public partial class Game : Node
{
    public static Game Instance { get; private set; } = null!;
    public Battle? Battle { get; private set; }
    public Stage? Stage { get; private set; }
    private readonly Stack<Page> _pages = new(); private CanvasLayer _ui = null!, _top = null!; private Label _fps = null!, _toast = null!; private ColorRect _veil = null!; private float _toastLeft; private BattleHud? _hud; private TouchPad? _touch; private bool _changing; private Vector4 _safe;
    private static readonly Random Rng = new();

    // a running tournament or survival
    public MatchSetup Setup { get; private set; } = null!;
    public FighterDef[] Ladder { get; private set; } = Array.Empty<FighterDef>();
    public int LadderStage { get; private set; }
    public int Streak { get; private set; }
    /// <summary>The difficulty the player chose for the running tournament or survival.</summary>
    public int RunLevel => _runLevel;
    public readonly List<int> Held = new();
    private float _health = 1; private BuffSet _buffs = new(); private MatchStats _runStats = new(); private int _runLevel;

    public override void _Ready()
    {
        Instance = this; ProcessMode = ProcessModeEnum.Always; GetTree().QuitOnGoBack = false; GetTree().AutoAcceptQuit = true; GameSettings.Load(); SaveGame.Load(); Loc.Load(GameSettings.Language);
        AddChild(new InputRouter()); AddChild(new SfxManager()); AddChild(new VoiceManager()); AddChild(new MusicManager()); GraphicsSettings.Load(); GraphicsSettings.Attach(GetViewport());
        _ui = new CanvasLayer { Layer = 10 }; AddChild(_ui); _top = new CanvasLayer { Layer = 50 }; AddChild(_top); _veil = new ColorRect { Color = new Color(.02f, .01f, .04f, 1), MouseFilter = Control.MouseFilterEnum.Ignore }; _top.AddChild(_veil.At(0, 0, 1, 1));
        _fps = Kit.Text("", 20, Kit.Gold); _top.AddChild(_fps.At(.5f, 0, .5f, 0, 0, 2)); _fps.AddThemeFontOverride("font", Kit.Body); _toast = Kit.Text("", 26, Kit.Paper, HorizontalAlignment.Center); _toast.AddThemeFontOverride("font", Kit.Body); _toast.AddThemeStyleboxOverride("normal", Kit.Box(new Color(Kit.Ink, .9f), Kit.Gold, 2)); _toast.Visible = false; _top.AddChild(_toast.At(.5f, 1, .5f, 1, 0, 0, 0, -34));
        InputRouter.PadConnected += on => { Toast(Loc.T(on ? "gpc" : "ct_off")); if (!on) Pause(); }; _veil.CreateTween().TweenProperty(_veil, "modulate:a", 0f, .8f); _safe = Kit.Safe(_veil); Home(true);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMGoBackRequest) GoBack();
        else if (what is (int)NotificationApplicationPaused or (int)NotificationApplicationFocusOut && Battle is { Phase: not BattlePhase.Done } && OS.HasFeature("mobile")) Pause();
    }

    private void GoBack() { if (_pages.Count > 0) _pages.Peek().Back(); else if (Battle != null) Pause(); }

    public override void _UnhandledInput(InputEvent e) { if (e.IsActionPressed("ui_cancel") && _pages.Count > 0) { GetViewport().SetInputAsHandled(); GoBack(); } }

    public override void _Process(double delta)
    {
        GraphicsSettings.Tick(delta); var safe = Kit.Safe(_veil); if (safe != _safe) { _safe = safe; _hud?.Resafe(); _touch?.Resafe(); if (_pages.Count > 0) _pages.Peek().Rebuild(); } // a rotation, a flip or a fold moves the notch even when the size stays
        _fps.Visible = GraphicsSettings.ShowFps; if (_fps.Visible) _fps.Text = $"{Engine.GetFramesPerSecond()} FPS"; if (_toastLeft > 0 && (_toastLeft -= (float)delta) <= 0) _toast.Visible = false;
    }

    public void Toast(string text) { _toast.Text = text; _toast.Visible = true; _toastLeft = 2.6f; }

    // ---------------------------------------------------------------- pages
    public void Open(Page p) { if (_pages.Count > 0) _pages.Peek().Leave(); _pages.Push(p); _ui.AddChild(p); }
    public void Back()
    {
        if (_pages.Count <= 1 && Battle == null) return; SfxManager.Play("ui_back"); _pages.Pop().QueueFree(); if (_pages.Count > 0) { _pages.Peek().Visible = true; _pages.Peek().Rebuild(); } else Resume();
    }
    private void Clear() { while (_pages.Count > 0) _pages.Pop().QueueFree(); }

    /// <summary>Runs a change behind a short fade.</summary>
    private void Fade(Action change)
    {
        if (_changing) return; _changing = true; GetViewport().GuiReleaseFocus(); var t = _veil.CreateTween(); t.TweenProperty(_veil, "modulate:a", 1f, .22f);
        t.TweenCallback(Callable.From(() => { _changing = false; GetTree().Paused = false; change(); })); t.TweenInterval(.12f); t.TweenProperty(_veil, "modulate:a", 0f, .35f);
    }

    public void Home(bool title = false) { EndBattle(); Clear(); Stage ??= Add(new Stage()); Stage.Show(Roster.All[0], SaveGame.Worn[0]); MusicManager.Play("menu"); Open(new MenuPage()); if (title) Open(new TitlePage()); }
    public void GoHome() => Fade(() => Home());
    private T Add<T>(T n) where T : Node { AddChild(n); return n; }

    // ---------------------------------------------------------------- matches
    private void EndBattle() { GetTree().Paused = false; _hud?.QueueFree(); _hud = null; _touch?.QueueFree(); _touch = null; if (Battle != null) { Battle.QueueFree(); RemoveChild(Battle); Battle = null; } }

    private void Fight(MatchSetup s) => Fade(() =>
    {
        EndBattle(); Clear(); if (Stage != null) { Stage.QueueFree(); RemoveChild(Stage); Stage = null; }
        Setup = s; Battle = new Battle { Setup = s }; AddChild(Battle); Battle.Finished += OnFinished; Battle.PauseAsked += Pause; _hud = new BattleHud(Battle); _ui.AddChild(_hud); _touch = new TouchPad(Battle); _ui.AddChild(_touch);
    });

    public static FighterDef RandomFighter(params FighterDef?[] not) { var pool = Roster.All.Where(d => !d.IsBoss && !not.Contains(d)).ToArray(); return pool[Rng.Next(pool.Length)]; }
    private static FighterDef? MateFor(FighterDef foe, FighterDef? playerMate) => playerMate == null ? null : RandomFighter(foe);

    public void StartQuick(FighterDef me, FighterDef? mate, FighterDef? foe, int arena, int level) { foe ??= RandomFighter(me); Fight(new() { Mode = GameMode.Quick, Player = me, Mate = mate, Foe = foe, FoeMate = MateFor(foe, mate), Arena = Where(arena), Level = level, BestOfThree = GameSettings.BestOfThree }); }
    public void StartTraining(FighterDef me, FighterDef? mate, FighterDef? foe, int arena) => Fight(new() { Mode = GameMode.Training, Player = me, Mate = mate, Foe = foe ?? RandomFighter(me), Arena = Where(arena) });
    /// <summary>Computer against computer, for the screenshot harness.</summary>
    public void StartDemo(FighterDef me, FighterDef? mate, FighterDef foe, int arena) => Fight(new() { Player = me, Mate = mate, Foe = foe, FoeMate = MateFor(foe, mate), Arena = arena, Level = 2, Demo = true });
    private static int Where(int arena) => arena < 0 ? Rng.Next(4) : arena;

    public void StartTournament(FighterDef me, FighterDef? mate, int level)
    {
        Ladder = Roster.All.Where(d => !d.IsBoss && d != me).OrderBy(_ => Rng.Next()).Take(3).Append(Roster.All[FighterDef.EclipseIndex]).ToArray(); LadderStage = 0; _runLevel = level; Setup = new() { Mode = GameMode.Tournament, Player = me, Mate = mate, Foe = Ladder[0] }; Open(new BracketPage());
    }
    public void FightStage() { var foe = Ladder[LadderStage]; Fight(Setup with { Foe = foe, FoeMate = foe.IsBoss ? null : MateFor(foe, Setup.Mate), Arena = foe.IsBoss ? 3 : Rng.Next(3), Level = Math.Min(2, _runLevel + (LadderStage >= 2 ? 1 : 0)), BestOfThree = false, FoeBuffs = new BuffSet { MaxHp = foe.IsBoss ? 1.25f : 1 } }); }

    public void StartSurvival(FighterDef me, FighterDef? mate, int level) { if (_changing) return; Streak = 0; Held.Clear(); _health = 1; _buffs = new(); _runStats = new(); _runLevel = level; Setup = new() { Mode = GameMode.Survival, Player = me, Mate = mate, Foe = me }; FightNext(); }
    public void TakeCard(int card) { if (_changing) return; Held.Add(card); Cards.Apply(card, _buffs); if (card == Cards.SecondWind) _health = Math.Min(1, _health + .6f); FightNext(); }
    private void FightNext() { var foe = RandomFighter(Setup.Player, Setup.Foe); Fight(Setup with { Foe = foe, FoeMate = Streak >= 3 ? MateFor(foe, Setup.Mate) : null, Arena = Rng.Next(4), Level = Math.Min(2, _runLevel + Streak / 3), Health = _health, Buffs = _buffs, Stats = _runStats, FoeBuffs = new BuffSet { Attack = 1 + .05f * Streak, MaxHp = 1 + .04f * Streak } }); }

    public void Rematch() { if (Setup.Mode == GameMode.Survival) StartSurvival(Setup.Player, Setup.Mate, _runLevel); else Fight(Setup); }

    private void OnFinished(int winner)
    {
        var b = Battle!; bool won = winner == 0; if (won) SaveGame.FighterWins[Setup.Player.Index]++;
        switch (Setup.Mode)
        {
            case GameMode.Training: b.ResetPositions(); return;
            case GameMode.Survival:
                if (won) { Streak++; if (Streak > SaveGame.BestSurvival) { SaveGame.BestSurvival = Streak; SaveGame.Save(); } _health = Math.Min(1, b.World.Teams[0].Health + .12f); Open(new CardsPage(Cards.Draw(Held, Rng))); return; }
                Result(b.Report(Streak > 0, Streak), winner); return;
            case GameMode.Tournament:
                bool title = won && LadderStage == 3; bool first = title && !SaveGame.EclipseUnlocked; Result(b.Report(won, 0, title), winner, first); if (won) LadderStage++; return;
            default: Result(b.Report(won), winner); return;
        }
    }
    private void Result(MatchReport r, int winner, bool unlocked = false) => Open(new ResultPage(r, SaveGame.Settle(r), winner, unlocked));

    // ---------------------------------------------------------------- pause
    public void Pause() { if (Battle == null || _pages.Count > 0 || _changing || Battle.Phase == BattlePhase.Done) return; GetTree().Paused = true; SfxManager.Instance?.Quiet(); SfxManager.Play("ui_back"); Open(new PausePage()); }
    public void Resume() { Clear(); GetTree().Paused = false; InputRouter.Instance?.Flush(); }
    public void Restart() { if (Setup.Mode == GameMode.Survival) Rematch(); else Fight(Setup); }
}
