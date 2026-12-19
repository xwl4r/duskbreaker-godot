using System;
using System.Collections.Generic;
using Duskbreaker.Anim;
using Duskbreaker.Arenas;
using Duskbreaker.Audio;
using Duskbreaker.Combat;
using Duskbreaker.Controls;
using Duskbreaker.Meta;
using Duskbreaker.Settings;
using Duskbreaker.Ultimates;
using Duskbreaker.Vfx;
using Duskbreaker.View;
using Godot;

namespace Duskbreaker.Core;

public enum GameMode { Quick, Tournament, Survival, Training }

/// <summary>Everything a match needs to start.</summary>
public sealed record MatchSetup
{
    public GameMode Mode { get; init; }
    public required FighterDef Player { get; init; }
    public FighterDef? Mate { get; init; }
    public required FighterDef Foe { get; init; }
    public FighterDef? FoeMate { get; init; }
    public int Arena { get; init; }
    public int Level { get; init; } = 1;
    public bool BestOfThree { get; init; }
    public float Health { get; init; } = 1;
    public BuffSet Buffs { get; init; } = new();
    public BuffSet FoeBuffs { get; init; } = new();
    /// <summary>Carried through a survival run, so the report covers the whole run.</summary>
    public MatchStats? Stats { get; init; }
    public bool Demo { get; init; }
}

public enum BattlePhase { Intro, Ready, Fight, RoundOver, Done }

/// <summary>Runs one match: ticks the simulation, feeds its events to effects, sound, camera and HUD, and directs rounds and ultimates.</summary>
public partial class Battle : Node3D
{
    public const int RoundSeconds = 99;
    private const float IntroLength = 3.6f, ReadyLength = 1.5f;

    public MatchSetup Setup = null!;
    public CombatWorld World = null!;
    public Arena Arena = null!;
    public VfxDirector Vfx = null!;
    public BattleCamera Cam = null!;
    public ScreenFx Screen = null!;
    public BattlePhase Phase { get; private set; } = BattlePhase.Intro;
    public int Round { get; private set; } = 1;
    public readonly int[] Wins = new int[2];
    public float Clock { get; private set; } = RoundSeconds;
    public FrameMeter Meter { get; private set; } = null!;
    public bool CanSkip => _ult != null && World.Cine is { } c && c.Frame > 20 && SaveGame.SeenUltimates.Contains(c.By.Def.Index);

    /// <summary>Simulation events, after effects and sound have seen them.</summary>
    public event Action<CombatEvent>? Happened;
    /// <summary>Phase changes: the HUD shows its banners from these.</summary>
    public event Action<BattlePhase>? PhaseChanged;
    public event Action? PauseAsked;
    public event Action<int>? Finished;

    private readonly Dictionary<Fighter, FighterView> _views = new(); private readonly Dictionary<FighterDef, PackedScene> _ultScenes = new();
    private UltimateScene? _ult; private float _alpha, _phaseTime; private bool _flawless = true; private FighterView? _winner; private readonly bool[] _warned = new bool[2];
    private int _tick = -1;

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; ProcessMode = ProcessModeEnum.Pausable; var s = Setup;
        World = new CombatWorld((uint)GD.Randi() | 1, s.Player, s.Mate, s.Foe, s.FoeMate) { Training = s.Mode == GameMode.Training, BossPhases = s.Mode == GameMode.Tournament, MashEnabled = GameSettings.UltimateMash };
        if (s.Stats != null) World.Teams[0].Stats = s.Stats;
        Dress(); World.ResetRound(s.Health, 1); World.Brains[1] = new FighterAI(World, s.Level, s.Foe.Style, s.Mode == GameMode.Training); if (s.Demo) World.Brains[0] = new FighterAI(World, s.Level, s.Player.Style);
        Arena = GD.Load<PackedScene>($"res://Scenes/Arenas/{(ArenaKind)s.Arena}.tscn").Instantiate<Arena>(); AddChild(Arena);
        for (int t = 0; t < 2; t++) foreach (var f in new[] { World.Teams[t].Active, World.Teams[t].Partner })
        {
            if (f == null) continue; bool mirror = t == 1 && (f.Def == s.Player || f.Def == s.Mate); var v = FighterView.Create(f.Def, t == 0 ? SaveGame.Worn[f.Def.Index] : 0, mirror); v.Sim = f; AddChild(v); v.SetMood(Arena.Mood); v.Capture(); v.Capture(); _views[f] = v;
        }
        Vfx = new VfxDirector(World, Arena, f => _views.GetValueOrDefault(f)); AddChild(Vfx); Cam = new BattleCamera(); AddChild(Cam); Cam.MakeCurrent(); Screen = new ScreenFx(); AddChild(Screen); Meter = new FrameMeter(World);
        Vfx.Warm(new(0, 1, 0)); // the middle of the arena is in every opening shot
        // loaded up front so the first ultimate does not hitch; not on a thread: that froze about one match start in eight
        foreach (var f in _views.Keys) _ultScenes[f.Def] = GD.Load<PackedScene>(UltimateScene.PathOf(f.Def));
        MusicManager.Play(s.Foe.IsBoss ? "boss" : Arena.Mood.Music); World.Frozen = true; InputRouter.Instance?.Flush(); if (s.Mode == GameMode.Training || s.Demo) Enter(BattlePhase.Ready); else { Cam.Track(Pos(0), Pos(1), 0); Screen.Letterbox(true); }
    }

    public override void _ExitTree() { SfxManager.Instance?.Quiet(); VoiceManager.Instance?.Hush(); }

    public FighterView ViewOf(Fighter f) => _views[f];
    private FighterView Lead(int team) => _views[World.Teams[team].Active];
    private Vector3 Pos(int team) => Lead(team).Position;
    private void Dress() { World.Teams[0].Buffs = Setup.Buffs.Clone(); World.Teams[1].Buffs = Setup.FoeBuffs.Clone(); }

    private void Enter(BattlePhase p)
    {
        Phase = p; _phaseTime = 0;
        switch (p)
        {
            case BattlePhase.Ready: Screen.Letterbox(false); Cam.Snap(); World.Frozen = true; SfxManager.Play("ui_gong"); break;
            case BattlePhase.Fight: World.Frozen = false; InputRouter.Instance?.Flush(); SfxManager.Play("ui_start"); break;
        }
        PhaseChanged?.Invoke(p);
    }

    public override void _PhysicsProcess(double delta)
    {
        var input = InputRouter.Instance?.Read(Cam.FlatRight, Cam.FlatForward) ?? default;
        if ((input.Pressed & Btn.Pause) != 0 && Phase != BattlePhase.Done) { PauseAsked?.Invoke(); return; }
        if (Phase == BattlePhase.Intro && _phaseTime > .3f && (input.Pressed & ~Btn.Pause) != 0) { Enter(BattlePhase.Ready); return; }
        if (CanSkip && (input.Pressed & Btn.Jump) != 0) Skip();
        World.MashEnabled = GameSettings.UltimateMash; World.CameraRight = Cam.FlatRight; World.CameraBack = -Cam.FlatForward; _alpha = World.Advance(input, default); if (World.Tick == _tick) return;
        _tick = World.Tick; Drain(); foreach (var v in _views.Values) if (!v.Directed) v.Capture(); Vfx.Capture(); Meter.Tick();
        for (int i = 0; i < 2; i++) SfxManager.Instance?.Charging(i, World.Teams[i].Active.State == FighterState.Charge && World.Cine == null);
        if (Phase != BattlePhase.Fight || World.Cine != null || World.Clash != null || World.Over || Setup.Mode == GameMode.Training) return;
        Clock = Math.Max(0, Clock - 1 / 60f); if (Clock <= 0) { World.TimeUp(); SfxManager.Play("ui_gong", 2); }
    }

    private void Drain()
    {
        for (int i = 0; i < World.Events.Count; i++) { var e = World.Events[i]; Vfx.Handle(e); SfxManager.Instance?.Handle(e); VoiceManager.Instance?.Handle(e); React(e); Happened?.Invoke(e); }
        World.Events.Clear();
        if (World.Over && Phase == BattlePhase.Fight) { if (World.Teams[0].Health < Setup.Health - .001f) _flawless = false; if (World.Winner >= 0) Wins[World.Winner]++; Enter(BattlePhase.RoundOver); }
    }

    /// <summary>Camera, screen and rumble answers to what just happened.</summary>
    private void React(in CombatEvent e)
    {
        bool mine = e.A?.Team.Index == 0, onMe = e.B?.Team.Index == 0; var c = e.A is { } x && _views.TryGetValue(x, out var av) ? av.Element : Colors.White;
        switch (e.Kind)
        {
            case EvKind.Hit:
                int t = (int)e.Tier; Cam.Shake(t switch { 0 => .16f, 1 => .28f, 2 => .5f, _ => .85f }); if (t >= 2) Cam.Kick(t * 1.6f); if (t == 3) { Screen.Impact(.05f); Cam.Roll(e.Dir.X > 0 ? .05f : -.05f); Screen.LineBurst(.8f, c); }
                if (mine || onMe) InputRouter.Rumble(onMe ? .35f + .15f * t : .12f * t, t >= 2 ? .35f * t : onMe ? .2f : 0, .06f + .05f * t); break;
            case EvKind.Block: Cam.Shake(.14f); break;
            case EvKind.PerfectGuard: Cam.Shake(.35f); Cam.Kick(-5); Screen.Flash(new Color(1, .88f, .5f), .35f, 5); if (mine) InputRouter.Rumble(.6f, .1f, .12f); break;
            case EvKind.CounterTrigger: Cam.Kick(-8); Screen.Flash(new Color(1, .6f, .45f), .35f, 4); Screen.LineBurst(.7f, new Color(1, .7f, .5f)); break;
            case EvKind.GuardBreak: Cam.Shake(.8f); Cam.Kick(5); Screen.Impact(.05f); InputRouter.Rumble(.7f, .8f, .3f); break;
            case EvKind.WallSplat: case EvKind.GroundImpact: Cam.Shake(.35f + .3f * e.Power); break;
            case EvKind.Dash when mine: if (e.Power >= 0) { Cam.Kick(10); Screen.LineBurst(.75f, new Color(.7f, .88f, 1)); } break;
            case EvKind.Substitute: if (mine || onMe) Cam.Whip(); break;
            case EvKind.ClashStart: Cam.Shake(.8f); Screen.Flash(Colors.White, .5f, 4); Screen.Lines(.5f); break;
            case EvKind.ClashEnd: Cam.Shake(.9f); Screen.Lines(0); break;
            case EvKind.UltCharge: Cam.Kick(-6); Screen.LineBurst(1, c); break;
            case EvKind.UltCine: Begin(e.A!, e.B!); break;
            case EvKind.AwakenStart: Cam.Kick(-9); break;
            case EvKind.AwakenBurst: Cam.Shake(1); Cam.Kick(8); Screen.Flash(c, .6f, 3); Screen.Impact(.08f, false, c.Lerp(Colors.White, .7f)); InputRouter.Rumble(.6f, .8f, .4f); break;
            case EvKind.PhaseTwo: Cam.Shake(1); Screen.Flash(new Color(.6f, .35f, 1), .7f, 2); Screen.Impact(.1f, true); break;
            case EvKind.Switch when mine: Cam.Whip(); break;
            case EvKind.Ko: Cam.Shake(1); Screen.Impact(.1f); Screen.Flash(Colors.White, .7f, 3); MusicManager.Instance?.Duck(2.5f); InputRouter.Rumble(.8f, 1, .5f); break;
        }
    }

    private void Begin(Fighter by, Fighter on)
    {
        _seen = by.Def.Index; Vfx.Clear(); Screen.Clear(); SfxManager.Instance?.Quiet(); _ult = _ultScenes[by.Def].Instantiate<UltimateScene>(); AddChild(_ult); _ult.Begin(_views[by], _views[on], Arena, Vfx, Screen, by.Team.Index);
        foreach (var (f, v) in _views) if (f != by && f != on) v.Visible = false;
    }

    public void Skip() { if (CanSkip) World.SkipCine(); }

    public override void _Process(double step)
    {
        float delta = (float)Math.Min(step, .1); _phaseTime += delta; float alpha = Mathf.Clamp(_alpha + (float)Engine.GetPhysicsInterpolationFraction() * World.TimeScale, 0, 1);
        if (_ult != null)
        {
            if (World.Cine is { } c) { _ult.Advance((c.Frame + alpha) / 60f, delta); Vfx.Show(alpha, delta); return; }
            if (SaveGame.SeenUltimates.Add(_seen)) SaveGame.Save(); _ult.End(); _ult = null; foreach (var v in _views.Values) { v.Capture(); v.Capture(); } Cam.MakeCurrent(); Cam.Snap();
        }
        foreach (var v in _views.Values) { if (v.Directed) v.Perform(delta, _phaseTime); else v.Show(alpha, delta); }
        Vfx.Show(alpha, delta);
        if (Phase == BattlePhase.Intro) { Intro(); return; }
        Cam.Track(Pos(0), Pos(1), delta, Closeness());
        switch (Phase)
        {
            case BattlePhase.Ready: if (_phaseTime > (Setup.Mode == GameMode.Training ? .5f : ReadyLength)) Enter(BattlePhase.Fight); break;
            case BattlePhase.RoundOver: RoundOver(); break;
        }
    }
    private int _seen;

    private float Closeness() => Phase == BattlePhase.RoundOver && _phaseTime > .1f && _phaseTime < 1.6f ? 1 : World.Clash != null ? .75f : 0;

    /// <summary>A slow look at each side before the first round.</summary>
    private void Intro()
    {
        int side = _phaseTime < IntroLength * .5f ? 0 : 1; float u = _phaseTime / (IntroLength * .5f) - side; if (_phaseTime >= IntroLength) { Enter(BattlePhase.Ready); return; }
        var f = Lead(side); if (!_warned[side]) { _warned[side] = true; VoiceManager.Say(f.Def.Id, side == 0 ? "atk_heavy_1" : "atk_heavy_2", VoiceManager.Priority.Skill, side); SfxManager.Play("whoosh_heavy", -4); }
        float yaw = f.Yaw + (side == 0 ? .75f : -.75f) - u * .28f * (side == 0 ? 1 : -1); var at = f.Position; Cam.Fov = 38; Cam.LookAtFromPosition(at + new Vector3(Mathf.Sin(yaw) * (2.9f - .4f * u), .85f + .25f * u, Mathf.Cos(yaw) * (2.9f - .4f * u)), at + new Vector3(0, 1.2f * f.Def.Scale, 0));
    }

    private void RoundOver()
    {
        if (_winner == null && _phaseTime > 1.9f && World.Winner >= 0)
        {
            _winner = Lead(World.Winner); _winner.Place(_winner.Where with { Y = 0 }, _winner.Yaw); _winner.Directed = true; _winner.Act(new PoseKey(0, _winner.Def.WinPose, 16)); VoiceManager.Say(_winner.Def.Id, "win", VoiceManager.Priority.Story, World.Winner);
        }
        if (_winner != null) { float u = Mathf.Min(1, (_phaseTime - 1.9f) / 2.4f), yaw = _winner.Yaw + .5f - .35f * u; var at = _winner.Position; Cam.Fov = 40; Cam.LookAtFromPosition(at + new Vector3(Mathf.Sin(yaw) * 2.9f, 1.05f, Mathf.Cos(yaw) * 2.9f), at + new Vector3(0, 1.15f, 0)); }
        if (_phaseTime < (World.Winner < 0 ? 2.6f : 4.6f)) return;
        int need = Setup.BestOfThree ? 2 : 1; bool done = Wins[0] >= need || Wins[1] >= need || !Setup.BestOfThree || Round >= 5; // a run of draws ends after five rounds
        if (done) { Enter(BattlePhase.Done); Finished?.Invoke(Wins[0] == Wins[1] ? -1 : Wins[0] > Wins[1] ? 0 : 1); return; }
        Round++; Restart();
    }

    private void Restart()
    {
        if (_winner != null) { _winner.Directed = false; _winner = null; }
        Vfx.Clear(); Screen.Clear(); Clock = RoundSeconds; Dress(); World.ResetRound(Setup.Health, 1); World.Events.Clear(); foreach (var v in _views.Values) { v.Capture(); v.Capture(); } Enter(BattlePhase.Ready);
    }

    /// <summary>Training: puts both fighters back in the middle.</summary>
    public void ResetPositions() { if (World.Cine == null) Restart(); }

    public MatchReport Report(bool won, int survivalWins = 0, bool title = false) => new(won, World.Teams[0].Stats, World.Teams[0].Health, won && _flawless, survivalWins, title);
}

/// <summary>Measures frame data as it is played: startup of the last move, and who recovered first after it connected.</summary>
public sealed class FrameMeter(CombatWorld world)
{
    public MoveData? Last { get; private set; }
    public int? Advantage { get; private set; }
    public int BestCombo { get; private set; }
    public float BestDamage { get; private set; }
    private int _freeA = -1, _freeB = -1; private bool _open; private MoveData? _was;

    public void Tick()
    {
        var (a, b) = (world.Teams[0].Active, world.Teams[1].Active); if (a.Move != null && a.Move != _was) Last = a.Move; _was = a.Move; BestCombo = Math.Max(BestCombo, world.Teams[0].Combo); BestDamage = Math.Max(BestDamage, world.Teams[0].ComboDamage);
        bool hit = a.Move != null && a.Landed; if (hit) { _open = true; _freeA = _freeB = -1; }
        if (!_open || hit) return;
        if (_freeA < 0 && a.IsFree) _freeA = world.Tick; if (_freeB < 0 && b.IsFree && b.GuardFrames == 0) _freeB = world.Tick;
        if (_freeA >= 0 && _freeB >= 0) { Advantage = _freeB - _freeA; _open = false; }
    }
}
