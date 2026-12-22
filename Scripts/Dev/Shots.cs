using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Duskbreaker.Anim;
using Duskbreaker.Arenas;
using Duskbreaker.Combat;
using Duskbreaker.Settings;
using Duskbreaker.View;
using Godot;

namespace Duskbreaker.Dev;

/// <summary>Renders stills for review. Usage: godot --path . res://Scenes/Dev/Shots.tscn -- out=DIR [arenas] [fighters]</summary>
public partial class Shots : Node
{
    private string _out = "user://shots";
    private Camera3D _cam = null!;

    public override async void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs(); _out = args.FirstOrDefault(a => a.StartsWith("out="))?[4..] ?? _out; DirAccess.MakeDirRecursiveAbsolute(_out);
            GetWindow().Size = new(1280, 720); GraphicsSettings.Attach(GetViewport()); _cam = new Camera3D { Fov = 50 }; AddChild(_cam);
            if (args.Contains("arenas")) await Arenas4();
            if (args.Contains("fighters")) await Fighters();
            if (args.Contains("idles")) await Idles();
            foreach (var a in args.Where(a => a.StartsWith("ult="))) await Ultimate(int.Parse(a[4..]));
            if (args.Contains("portrait")) await Portrait();
            if (args.Contains("ui")) await Pages(args.FirstOrDefault(a => a.StartsWith("lang="))?[5..] ?? "en");
            if (args.Contains("modes")) await Modes();
            if (args.Contains("burstui")) await BurstUi();
            if (args.Contains("flow")) await Flow(args.FirstOrDefault(a => a.StartsWith("lang="))?[5..] ?? "en");
            if (args.FirstOrDefault(a => a.StartsWith("fight=")) is { } f) await Fight(f[6..]);
            if (args.FirstOrDefault(a => a.StartsWith("burst=")) is { } bs) await Burst(bs[6..]);
            if (args.Contains("burstui")) await BurstUi();
            GD.Print("shots done");
        }
        catch (Exception e) { GD.PrintErr(e); }
        GetTree().Quit();
    }

    public static Arena LoadArena(int i) => GD.Load<PackedScene>($"res://Scenes/Arenas/{(ArenaKind)i}.tscn").Instantiate<Arena>();

    private async Task Save(string name, int frames = 6)
    {
        for (int i = 0; i < frames; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"{_out}/{name}.png");
    }

    private async Task Arenas4()
    {
        for (int i = 0; i < 4; i++)
        {
            var t = Time.GetTicksMsec(); var a = LoadArena(i); AddChild(a); GD.Print($"arena {i} built in {Time.GetTicksMsec() - t} ms");
            var f = new[] { FighterView.Create(Roster.All[i], 0), FighterView.Create(Roster.All[i + 3], 0) };
            for (int k = 0; k < 2; k++) { f[k].Directed = true; AddChild(f[k]); f[k].SetMood(a.Mood); f[k].Place(new(k * 4 - 2, 0, 0), k == 0 ? Mathf.Pi / 2 : -Mathf.Pi / 2); for (int n = 0; n < 40; n++) f[k].Perform(1 / 60f, n / 60f); }
            _cam.LookAtFromPosition(new(-5.2f, 2.1f, -4.4f), new(.8f, 1.2f, 1)); await Save($"arena{i}_fight", 10);
            _cam.LookAtFromPosition(new(0, 5, -15), new(0, 2.5f, 10)); await Save($"arena{i}_wide"); foreach (var x in f) x.QueueFree(); a.QueueFree();
        }
    }

    private async Task Idles()
    {
        var a = LoadArena(3); AddChild(a); int n = 0;
        foreach (var d in Roster.All)
        {
            var v = FighterView.Create(d, 0); v.Directed = true; AddChild(v); v.SetMood(a.Mood); v.Place(new((n++ - 3) * 1.35f, 0, 0), Mathf.Pi); for (int i = 0; i < 40; i++) v.Perform(1 / 60f, i / 60f);
            GD.Print($"{d.Id,-8} hips {v.Actor.World[0].Origin:F2} head {v.Actor.World[2].Origin:F2} footL {v.Actor.World[11].Origin:F2} footR {v.Actor.World[14].Origin:F2}");
        }
        _cam.LookAtFromPosition(new(0, 1.1f, -7), new(0, .95f, 0)); _cam.Fov = 40; await Save("idles", 8); _cam.Fov = 50; a.QueueFree(); await Save("_", 2);
    }

    private async Task Fighters()
    {
        var a = LoadArena(0); AddChild(a); string[] poses = { "idle", "slR1", "kickR", "guard" };
        foreach (var d in Roster.All)
        {
            var all = new List<FighterView>();
            for (int k = 0; k < 4; k++)
            {
                var v = FighterView.Create(d, k == 3 ? 4 : 0); v.Directed = true; AddChild(v); v.SetMood(a.Mood); v.Place(new(k * 1.7f - 2.55f, 0, 0), Mathf.Pi + (k == 1 ? .8f : -.35f)); all.Add(v);
                if (k > 0 && PoseLibrary.All.ContainsKey(poses[k])) v.Act(new PoseKey(0, poses[k], 4)); for (int n = 0; n < 40; n++) v.Perform(1 / 60f, n / 60f);
            }
            _cam.LookAtFromPosition(new(0, 1.25f, -6.2f), new(0, 1, 0)); await Save($"fighter_{d.Id}", 8); foreach (var v in all) v.QueueFree();
        }
        a.QueueFree(); await Save("_", 2);
    }

    /// <summary>Steps one ultimate at 30 fps and saves a still every half second, tiled by the caller.</summary>
    private async Task Ultimate(int index)
    {
        AddChild(new Audio.SfxManager()); AddChild(new Audio.VoiceManager()); AddChild(new Audio.MusicManager());
        var a = LoadArena(index % 4); AddChild(a); var def = Roster.All[index]; var foe = Roster.All[(index + 1) % 6]; var world = new CombatWorld(1, def, null, foe, null);
        FighterView A = FighterView.Create(def, 0), V = FighterView.Create(foe, 0); foreach (var v in new[] { A, V }) { v.Directed = true; AddChild(v); v.SetMood(a.Mood); }
        var vfx = new Vfx.VfxDirector(world, a, _ => A); AddChild(vfx); var screen = new Vfx.ScreenFx(); AddChild(screen); _cam.Current = true;
        var u = GD.Load<PackedScene>(Ultimates.UltimateScene.PathOf(def)).Instantiate<Ultimates.UltimateScene>(); AddChild(u); u.Begin(A, V, a, vfx, screen, 0); int length = CombatWorld.CineLength(def), n = 0;
        // run in real time: GPU particles and shader clocks follow the wall clock
        float t = 0; double last = Time.GetTicksUsec() / 1e6; float next = .3f; double worst = 0, sum = 0; int frames = 0;
        while (t * 60 < length - 1)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); double now = Time.GetTicksUsec() / 1e6; float dt = (float)Math.Min(.05, now - last); if (frames > 5) { worst = Math.Max(worst, now - last); sum += now - last; } frames++; last = now; t += dt; u.Advance(t, dt); vfx.Show(1, dt);
            if (t < next) continue;
            next += .52f; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); var img = GetViewport().GetTexture().GetImage(); img.Resize(640, 360); img.SavePng($"{_out}/ult{index}_{n++:00}.png"); last = Time.GetTicksUsec() / 1e6;
        }
        GD.Print($"ult {def.English}: {n} stills, {frames} frames"); u.End(); foreach (var x in new Node[] { A, V, vfx, screen, a }) x.QueueFree(); await Save("_", 2);
    }

    private Core.Game _game = null!;
    private async Task Boot(string lang) { _cam.QueueFree(); _game = GD.Load<PackedScene>("res://Scenes/Main.tscn").Instantiate<Core.Game>(); var win = OS.GetCmdlineUserArgs().FirstOrDefault(x => x.StartsWith("win="))?[4..].Split('x'); GetWindow().Size = win is { Length: 2 } ? new(int.Parse(win[0]), int.Parse(win[1])) : new(1280, 720); /* win=1600x720: phone aspect */ AddChild(_game); Core.Loc.Load(lang); await Wait(1.3f); }
    private async Task Wait(float s) => await ToSignal(GetTree().CreateTimer(s, true, false, true), SceneTreeTimer.SignalName.Timeout);

    /// <summary>Every page of the menus in one language.</summary>
    private async Task Pages(string lang)
    {
        await Boot(lang); string n = $"ui_{lang}_"; int k = 0; async Task Snap(string name) { await Wait(.35f); await Save($"{n}{k++:00}_{name}", 2); }
        await Snap("title"); _game.Back(); await Wait(.8f); await Snap("menu"); _game.Open(new UI.SelectPage(Core.GameMode.Quick)); await Snap("select"); _game.Back(); _game.Open(new UI.SettingsPage()); await Snap("settings");
        foreach (var b in _game.FindChildren("*", "Button", true, false)) if (b is Button { Visible: true } x && x.Text.Contains(Core.Loc.T("adv"))) { x.EmitSignal(BaseButton.SignalName.Pressed); break; } await Snap("advanced"); _game.Back();
        _game.Open(new UI.ControllerPage()); await Snap("controller"); _game.Back(); _game.Open(new UI.ProfilePage()); await Snap("profile"); _game.Back(); _game.Open(new UI.HowPage()); await Snap("how"); _game.Back(); _game.Open(new UI.AboutPage()); await Snap("about"); _game.Back(); _game.Open(new UI.CardsPage(new[] { 1, 5, 9 })); await Snap("cards");
    }

    /// <summary>The menu opening and the select page opening, a still every 50 ms: checks page transitions and the staggered buttons.</summary>
    private async Task BurstUi()
    {
        await Boot("en"); _game.Back(); for (int i = 0; i < 6; i++) { await Wait(.05f); await Save($"burstui_menu{i}", 2); }
        await Wait(.8f); _game.Open(new UI.SelectPage(Core.GameMode.Quick)); for (int i = 0; i < 8; i++) { await Wait(.05f); await Save($"burstui_sel{i}", 2); }
        await Wait(1.5f); await Save("burstui_late_sel", 2); _game.Back(); await Wait(.8f); _game.Open(new UI.SettingsPage()); await Wait(1.5f); await Save("burstui_late_set", 2);
    }

    private static int[] Compiles() => new[] { Performance.Monitor.PipelineCompilationsCanvas, Performance.Monitor.PipelineCompilationsMesh, Performance.Monitor.PipelineCompilationsSurface, Performance.Monitor.PipelineCompilationsDraw, Performance.Monitor.PipelineCompilationsSpecialization }.Select(m => (int)Performance.GetMonitor(m)).ToArray();

    /// <summary>A computer-against-computer match through the real game: "player,foe,arena[,seconds]".</summary>
    private async Task Fight(string spec)
    {
        var v = spec.Split(',').Select(int.Parse).ToArray(); await Boot("en"); _game.Back(); _game.StartDemo(Roster.All[v[0]], Roster.All[(v[0] + 2) % 6], Roster.All[v[1]], v[2]); for (int i = 0; _game.Battle == null && i < 100; i++) await Wait(.1f); int n = 0, frames = 0; double worst = 0, start = Time.GetTicksMsec(); var times = new List<double>(); string _last = ""; var compiled = Compiles(); if (_game.Battle is { } seen) seen.Happened += e => _last = $"{e.Kind} {e.A?.Def.English} {e.Move?.Id}";
        while (_game.Battle is { } b && b.Phase != Core.BattlePhase.Done && Time.GetTicksMsec() - start < (v.Length > 3 ? v[3] : 30) * 1000)
        {
            for (int i = 0; i < 55; i++) { double t = Time.GetTicksUsec(); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); double ms = (Time.GetTicksUsec() - t) / 1000; times.Add(ms); frames++; if (frames > 30) worst = Math.Max(worst, ms); var now = Compiles(); if (ms > 45) GD.Print($"hitch {ms:0} ms at frame {frames}, clock {_game.Battle?.Clock:0.0}, {_game.Battle?.Phase}, cine {_game.Battle?.World.Cine != null}, after {_last}, states {_game.Battle?.World.Teams[0].Active.State}/{_game.Battle?.World.Teams[1].Active.State}, shader compiles canvas/mesh/surface/draw/special {string.Join('/', now.Zip(compiled, (x, y) => x - y))}, gc {GC.CollectionCount(2)}"); compiled = now; }
            if (n < 30) await Save($"fight{v[0]}{v[1]}_{n++:00}", 1);
        }
        times.Sort(); GD.Print($"fight {spec}: {frames} frames, median {times[times.Count / 2]:0.0} ms, 95% {times[(int)(times.Count * .95)]:0.0} ms, worst {worst:0} ms, phase {_game.Battle?.Phase}, health {_game.Battle?.World.Teams[0].Health:0.00}/{_game.Battle?.World.Teams[1].Health:0.00}"); await Wait(.5f); await Save($"fight{v[0]}{v[1]}_end", 2);
    }

    private async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); }
    private Image Grab() { var img = GetViewport().GetTexture().GetImage(); if (img.GetSize() != new Vector2I(1280, 720)) img.Resize(1280, 720); return img; }

    /// <summary>Consecutive stills around the start of a combo: "player,foe,arena,seconds,every,count". Two bursts per run, 60 rendered frames per second.</summary>
    private async Task Burst(string spec)
    {
        var v = spec.Split(',').Select(int.Parse).ToArray(); int every = v[4], count = v[5]; await Boot("en"); _game.Back(); _game.StartDemo(Roster.All[v[0]], Roster.All[(v[0] + 2) % 6], Roster.All[v[1]], v[2]);
        for (int i = 0; _game.Battle is not { Phase: Core.BattlePhase.Fight } && i < 300; i++) await Wait(.1f);
        if (_game.Battle is not { } b) { GD.PrintErr("burst: no fight started"); return; }
        Engine.MaxFps = 60; double t0 = Time.GetTicksMsec(); int[] prev = { 0, 0 }; int bursts = 0;
        while (bursts < 2 && b.Phase != Core.BattlePhase.Done && Time.GetTicksMsec() - t0 < 120000)
        {
            await Frame(); var c = b.World.Teams; int hit = Time.GetTicksMsec() - t0 < v[3] * 1000 ? -1 : c[0].Combo == 1 && prev[0] == 0 ? 0 : c[1].Combo == 1 && prev[1] == 0 ? 1 : -1; prev = new[] { c[0].Combo, c[1].Combo }; if (hit < 0) continue;
            var imgs = new List<Image>(); var lines = new List<string>(); int atk = hit;
            for (int k = 0; k < count; k++)
            {
                var a = c[atk].Active; var d = c[1 - atk].Active; imgs.Add(Grab()); lines.Add($"burst{v[0]}{v[1]} #{bursts} still {k:00} tick {b.World.Tick} {a.State}/{d.State} atk {a.Move?.Id}@{a.Frame} hitstop {a.Hitstop}/{d.Hitstop} fov {b.Cam.Fov:0.0}");
                for (int j = 0; j < every; j++) await Frame();
            }
            for (int k = 0; k < imgs.Count; k++) imgs[k].SavePng($"{_out}/burst{v[0]}{v[1]}_{bursts * count + k:00}.png");
            foreach (var l in lines) GD.Print(l); bursts++; prev = new[] { c[0].Combo, c[1].Combo };
        }
        Engine.MaxFps = 0; if (bursts < 2) GD.Print($"burst: only {bursts} combo(s) found");
    }

    /// <summary>Menu transitions: title to menu, three ui_down, Quick Fight; 30 stills, one every 2 frames.</summary>
    private async Task BurstUi()
    {
        await Boot("en"); Engine.MaxFps = 60; var imgs = new List<Image>();
        void Down() { foreach (bool p in new[] { true, false }) Input.ParseInputEvent(new InputEventAction { Action = "ui_down", Pressed = p }); }
        for (int f = 0; f < 60; f++)
        {
            if (f == 0) _game.Back(); else if (f is 16 or 28 or 40) Down(); else if (f == 48) _game.Open(new UI.SelectPage(Core.GameMode.Quick));
            await Frame(); if (f % 2 == 0) imgs.Add(Grab());
        }
        Engine.MaxFps = 0; for (int k = 0; k < imgs.Count; k++) imgs[k].SavePng($"{_out}/burstui_{k:00}.png");
    }

    /// <summary>The screens around a match: training with touch controls, pause, bracket, every remaining result page.</summary>
    private async Task Flow(string lang)
    {
        await Boot(lang); string n = $"flow_{lang}_"; int k = 0; async Task Snap(string name) { await Wait(.35f); await Save($"{n}{k++:00}_{name}", 2); }
        async Task Started() { for (int i = 0; (_game.Battle is not { Phase: Core.BattlePhase.Fight }) && i < 120; i++) await Wait(.1f); await Wait(.5f); }
        void Tap(Vector2 at, bool down) => Input.ParseInputEvent(new InputEventScreenTouch { Position = at, Pressed = down, Index = 0 });
        void Key(Key key, bool down) => Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down });
        async Task Mash(int times) { for (int i = 0; i < times; i++) { Key(Godot.Key.J, true); await Wait(.05f); Key(Godot.Key.J, false); await Wait(.1f); } }
        _game.Back(); _game.StartTraining(Roster.All[1], Roster.All[2], Roster.All[0], 0); await Started(); Key(Godot.Key.W, true); await Wait(1.4f); Key(Godot.Key.W, false); await Mash(9); await Snap("training_keys");
        GD.Print($"keyboard hits: combo {_game.Battle!.Meter.BestCombo}, damage {_game.Battle.Meter.BestDamage:0.0}");
        Settings.GameSettings.TouchMode = 0; Tap(new(20, 400), true); await Wait(.1f); Tap(new(20, 400), false); await Snap("touch_simple"); Settings.GameSettings.TouchMode = 1; await Snap("touch_pro");
        _game.Pause(); await Snap("pause"); _game.Resume(); _game.StartTournament(Roster.All[4], Roster.All[5], 1); await Wait(1.2f); await Snap("bracket");
        _game.StartSurvival(Roster.All[4], Roster.All[5], 1); await Started(); foreach (int c in new[] { 0, 3, 7 }) _game.Held.Add(c); await Snap("survival");
        foreach (bool won in new[] { true, false }) { var r = _game.Battle!.Report(won); _game.Open(new UI.ResultPage(r, Meta.SaveGame.Settle(r), won ? 0 : 1, won)); await Wait(1.2f); await Snap(won ? "win" : "lose"); _game.Back(); }
    }

    private static int Saved(string key) { using var f = FileAccess.Open(Meta.SaveGame.Path, FileAccess.ModeFlags.Read); return f != null && Json.ParseString(f.GetAsText()).Obj is Godot.Collections.Dictionary d && d.TryGetValue(key, out var v) ? v.AsInt32() : -1; }

    /// <summary>Plays every mode through its real flow, ending each round by the clock with the foe almost down.</summary>
    private async Task Modes()
    {
        await Boot("en"); _game.Back(); Engine.TimeScale = 6; int bad = 0; void Check(bool ok, string what) { GD.Print((ok ? "ok    " : "FAIL  ") + what); if (!ok) bad++; }
        async Task<bool> Until(Func<bool> f, float seconds = 12) { for (float t = 0; t < seconds; t += .05f) { if (f()) return true; await Wait(.05f); } return false; }
        T? Top<T>() where T : UI.Page => _game.FindChildren("*", "Control", true, false).OfType<T>().LastOrDefault(p => p.Visible && !p.IsQueuedForDeletion());
        async Task<bool> Win(Core.Battle? not, bool me = true, int rounds = 1)
        {
            if (!await Until(() => _game.Battle is { } b && b != not)) return false; var battle = _game.Battle!;
            for (int r = 1; r <= rounds; r++) { if (!await Until(() => battle.Round == r && battle.Phase == Core.BattlePhase.Fight)) return false; battle.World.Teams[me ? 1 : 0].Health = .01f; battle.World.TimeUp(); }
            return await Until(() => !IsInstanceValid(battle) || battle.Phase == Core.BattlePhase.Done);
        }
        _game.StartQuick(Roster.All[0], Roster.All[1], Roster.All[2], 0, 1); Check(await Win(null, true, Settings.GameSettings.BestOfThree ? 2 : 1) && await Until(() => Top<UI.ResultPage>() != null), "quick fight ends in the result page"); var last = _game.Battle;
        _game.Rematch(); Check(await Win(last, false, Settings.GameSettings.BestOfThree ? 2 : 1) && await Until(() => Top<UI.ResultPage>() != null), "rematch, lost"); last = _game.Battle;
        Meta.SaveGame.EclipseUnlocked = false; _game.StartTournament(Roster.All[3], Roster.All[4], 0);
        for (int s = 0; s < 4; s++) { Check(_game.LadderStage == s, $"tournament stage {s + 1} against {_game.Ladder[s].English}"); _game.FightStage(); Check(await Win(last) && await Until(() => Top<UI.ResultPage>() != null), $"stage {s + 1} won"); last = _game.Battle; } Check(Meta.SaveGame.EclipseUnlocked, "Eclipse is unlocked"); if (Top<UI.ResultPage>() is { } rp) foreach (var x in rp.FindChildren("*", "Button", true, false)) if (x is Button bt && bt.Text == Core.Loc.T("newt")) { bt.EmitSignal(BaseButton.SignalName.Pressed); break; } Check(_game.RunLevel == 0, "a new tournament keeps the chosen difficulty");
        int xp0 = Meta.SaveGame.Xp; Meta.SaveGame.BestSurvival = 0; _game.StartSurvival(Roster.All[5], null, 0);
        for (int i = 0; i < 4; i++)
        {
            Check(await Win(last) && await Until(() => Top<UI.CardsPage>() != null) && _game.Streak == i + 1, $"survival win {i + 1} offers cards"); last = _game.Battle;
            Check(Meta.SaveGame.BestSurvival == i + 1 && Saved("best_survival") == i + 1 && Meta.SaveGame.Xp == xp0, $"survival win {i + 1} is in the saved record, no xp yet"); _game.TakeCard(i); _game.TakeCard(i); Check(_game.Held.Count == i + 1, $"double tap on card {i + 1} takes it once");
        } Check(await Win(last, false) && await Until(() => Top<UI.ResultPage>() != null) && Meta.SaveGame.BestSurvival >= 4 && _game.Held.Count == 4, "survival ends and records the streak"); last = _game.Battle;
        _game.StartTraining(Roster.All[3], null, Roster.All[1], 3); Check(await Until(() => _game.Battle is { Phase: Core.BattlePhase.Fight } b && b != last), "training starts");
        var tb = _game.Battle!; Meta.SaveGame.SeenUltimates.Clear(); void Cine() => tb.World.StartCine(tb.World.Teams[0].Active, tb.World.Teams[1].Active); Cine(); Check(await Until(() => tb.World.Cine == null, 40) && await Until(() => Meta.SaveGame.SeenUltimates.Count > 0), "an ultimate was watched");
        Check(Meta.SaveGame.SeenUltimates.SetEquals(new[] { 3 }) && Saved("seen_ultimates") == 8, "the caster is the one recorded as seen"); Cine(); Check(await Until(() => tb.CanSkip, 40), "a watched ultimate can be skipped"); tb.Skip(); Check(await Until(() => tb.World.Cine == null, 10), "skipped"); _game.Pause(); Check(GetTree().Paused && Top<UI.PausePage>() != null, "pause"); _game.Resume(); Check(!GetTree().Paused, "resume");
        _game.GoHome(); Check(await Until(() => _game.Battle == null && Top<UI.MenuPage>() != null), "back to the menu"); Engine.TimeScale = 1; GD.Print($"modes: {bad} failed");
    }

    /// <summary>Eclipse on a clear background, for tools/eclipse_portrait.py.</summary>
    private async Task Portrait()
    {
        var vp = new SubViewport { Size = new(512, 512), TransparentBg = true, OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X }; AddChild(vp); var f = FighterView.Create(Roster.All[6], 0); f.Directed = true; vp.AddChild(f); f.Place(Vector3.Zero, .35f);
        vp.AddChild(new DirectionalLight3D { LightEnergy = 1.6f, RotationDegrees = new(-35, 30, 0) }); for (int n = 0; n < 40; n++) f.Perform(1 / 60f, n / 60f);
        var cam = new Camera3D { Fov = 30 }; vp.AddChild(cam); float h = f.Def.Scale; cam.LookAtFromPosition(new(0, 1.5f * h, 2.9f), new(0, 1.62f * h, 0)); await Save("unused", 12); vp.GetTexture().GetImage().SavePng($"{_out}/eclipse_raw.png"); vp.QueueFree();
    }
}
