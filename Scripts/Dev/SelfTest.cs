using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Duskbreaker.Anim;
using Duskbreaker.Audio;
using Duskbreaker.Combat;
using Duskbreaker.Controls;
using Duskbreaker.Core;
using Duskbreaker.Meta;
using Duskbreaker.Settings;
using Godot;

namespace Duskbreaker.Dev;

/// <summary>Headless checks of the combat core: <c>godot --headless --path . res://Scenes/Dev/SelfTest.tscn</c>. Exit code is the number of failures.</summary>
public partial class SelfTest : Node
{
    private int _failed, _passed;
    private static readonly InputFrame None = default;

    private void Check(bool ok, string what) { if (ok) _passed++; else { _failed++; GD.PrintErr("FAIL  " + what); } }

    public override async void _Ready()
    {
        try
        {
            Assets(); Text(); Progress(); Data(); Routes(); DashCancel(); Defence(); Mobility(); Teams(); Ultimates(); Determinism(); Matches(); await Controller();
        }
        catch (Exception e) { _failed++; GD.PrintErr(e.ToString()); }
        GD.Print($"selftest: {_passed} passed, {_failed} failed"); GetTree().Quit(Math.Min(_failed, 100));
    }

    private static CombatWorld World(int a = 0, int b = 1, int? pa = null, int? pb = null, uint seed = 7) => new(seed, Roster.All[a], pa is { } x ? Roster.All[x] : null, Roster.All[b], pb is { } y ? Roster.All[y] : null);
    private static InputFrame Press(Btn b, Vector2 stick = default, Btn held = 0) => new(stick == default ? default : new Vector2(stick.X, stick.Y), stick, b | held, b);
    private static void Run(CombatWorld w, int n, InputFrame a = default, InputFrame b = default) { for (int i = 0; i < n; i++) w.Step(a with { Pressed = i == 0 ? a.Pressed : 0 }, b with { Pressed = i == 0 ? b.Pressed : 0 }); }
    private static void Near(CombatWorld w, float gap = 1.6f) { w.Teams[0].Active.Reset(new(0, 0, -gap / 2), 0); w.Teams[1].Active.Reset(new(0, 0, gap / 2), Mathf.Pi); }
    private static int Count(CombatWorld w, EvKind k) => w.Events.Count(e => e.Kind == k);

    private static IEnumerable<string> Files(string dir, string ext)
    {
        foreach (var f in DirAccess.GetFilesAt(dir)) if (f.EndsWith(ext)) yield return $"{dir}/{f}";
        foreach (var d in DirAccess.GetDirectoriesAt(dir)) foreach (var f in Files($"{dir}/{d}", ext)) yield return f;
    }

    /// <summary>Every model, sound, shader and scene must load.</summary>
    private void Assets()
    {
        foreach (var d in Roster.All)
        {
            var m = GD.Load<PackedScene>(d.Model)?.Instantiate(); Check(m != null && m.FindChildren("*", "Skeleton3D", true, false).Count == 1 && m.FindChildren("*", "MeshInstance3D", true, false).Count > 0, $"{d.English} GLB has a skeleton and meshes"); m?.Free();
            var clips = Files($"res://audio/vo/{d.Id}", ".ogg").ToArray(); Check(clips.Length == VoiceManager.Clips.Length, $"{d.English} has {VoiceManager.Clips.Length} voice clips, found {clips.Length}"); foreach (var c in VoiceManager.Clips) Check(GD.Load<AudioStream>(VoiceManager.Path(d.Id, c)) is { } vs && vs.GetLength() > .1 && vs.GetLength() < 4, $"{d.English} clip {c} exists and is 0.1-4 s");
        }
        Check(SfxManager.Catalog.Length == 41, "41 sound banks"); foreach (var (bank, takes) in SfxManager.Catalog) { for (int i = 1; i <= takes; i++) Check(GD.Load<AudioStream>(SfxManager.Path(bank, i))?.GetLength() > .01, $"sound {bank}_{i}"); Check(!FileAccess.FileExists(SfxManager.Path(bank, takes + 1)), $"every take of {bank} is used"); }
        foreach (var t in new[] { "menu", "battle1", "battle2", "boss" }) Check(GD.Load<AudioStream>($"res://audio/music/{t}.ogg")?.GetLength() > 20, $"music {t}");
        foreach (var s in Files("res://Shaders", ".gdshader")) Check(GD.Load<Shader>(s) is { } sh && sh.GetShaderUniformList() is not null, s);
        foreach (var s in Files("res://Scenes", ".tscn")) Check(GD.Load<PackedScene>(s)?.CanInstantiate() == true, s);
        foreach (var b in new[] { "Master", "Music", "SFX", "Voice" }) Check(AudioServer.GetBusIndex(b) >= 0, $"audio bus {b}");
    }

    /// <summary>All 15 languages are complete, keep the same placeholders and button marks, and cover every key the code names.</summary>
    private void Text()
    {
        var keys = Loc.Keys; Check(Loc.Languages.Length == 15, "15 languages"); Check(keys.Distinct().Count() == keys.Length, "interface keys are unique"); var en = Loc.Lines("en");
        static string Marks(string s) => string.Join(' ', Regex.Matches(s, @"\{\d\}").Select(m => m.Value).OrderBy(x => x));
        foreach (var (code, _) in Loc.Languages)
        {
            var own = Loc.Lines(code); Check(own.Length == keys.Length, $"{code}: {own.Length} lines for {keys.Length} keys"); if (own.Length != keys.Length) continue;
            for (int i = 0; i < keys.Length; i++) { Check(own[i].Trim().Length > 0, $"{code}/{keys[i]} is empty"); Check(Marks(own[i]) == Marks(en[i]), $"{code}/{keys[i]} placeholders differ from English"); }
        }
        var known = keys.ToHashSet(); if (!OS.HasFeature("editor")) return;
        foreach (var f in Files("res://Scripts", ".cs")) foreach (Match m in Regex.Matches(FileAccess.GetFileAsString(f), @"Loc\.T\(""(\w+)""")) Check(known.Contains(m.Groups[1].Value), $"{f} uses unknown text key {m.Groups[1].Value}");
        foreach (var d in Roster.All) Check(known.Contains(d.NameKey), $"name of {d.English}"); foreach (var m in SaveGame.Missions) Check(known.Contains(m.Key), $"mission {m.Key}"); for (int i = 0; i < 6; i++) Check(known.Contains($"nr{i}"), $"rank title {i}");
    }

    /// <summary>A made-up controller: analog and digital triggers, both trigger ranges, D-pad, stick, remap, device switching.</summary>
    private async System.Threading.Tasks.Task Controller()
    {
        var r = new InputRouter(); AddChild(r); InputRouter.Pad.Reset(); r.Read(Vector3.Right, Vector3.Forward);
        async System.Threading.Tasks.Task<InputFrame> Send(InputEvent e) { Input.ParseInputEvent(e); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); return r.Read(Vector3.Right, Vector3.Forward); }
        InputEvent B(JoyButton b, bool down) => new InputEventJoypadButton { ButtonIndex = b, Pressed = down }; InputEvent A(JoyAxis a, float v) => new InputEventJoypadMotion { Axis = a, AxisValue = v };
        var f = await Send(B(JoyButton.X, true)); Check(InputRouter.Device == InputDevice.Gamepad, "a pad button switches to the controller"); Check((f.Pressed & Btn.Attack) != 0, "square attacks"); f = await Send(B(JoyButton.X, true)); Check((f.Pressed & Btn.Attack) == 0 && (f.Held & Btn.Attack) != 0, "a held button is pressed once"); await Send(B(JoyButton.X, false));
        f = await Send(A(JoyAxis.TriggerLeft, .3f)); Check((f.Held & Btn.Jutsu) == 0, "L2 below .35 does nothing"); f = await Send(A(JoyAxis.TriggerLeft, .4f)); Check((f.Pressed & Btn.Jutsu) != 0, "L2 above .35 casts"); await Send(A(JoyAxis.TriggerLeft, 0));
        f = await Send(A(JoyAxis.TriggerRight, 1)); Check((f.Pressed & Btn.Ultimate) != 0, "R2 fires the ultimate"); await Send(A(JoyAxis.TriggerRight, 0));
        f = await Send(B(JoyButton.DpadUp, true)); Check(f.Stick.Y > .9f, "D-pad up moves"); await Send(B(JoyButton.DpadUp, false)); f = await Send(A(JoyAxis.LeftX, .9f)); Check(f.Stick.X > .8f, "left stick moves"); f = await Send(A(JoyAxis.LeftX, 0)); Check(f.Stick == default, "a released stick is still");
        foreach (var n in new[] { "DualSense Wireless Controller", "PS5 Controller", "PS4 Controller", "Sony Interactive Entertainment Wireless Controller", "Wireless Controller" }) Check(PadMap.IsPlayStation(n), $"PlayStation prompts for {n}"); Check(!PadMap.IsPlayStation("Xbox Series X Controller"), "Xbox prompts stay");
        await Send(new InputEventScreenTouch { Pressed = true }); Check(InputRouter.Device == InputDevice.Touch, "touch brings the touch controls back"); await Send(new InputEventKey { PhysicalKeycode = Key.J, Pressed = true }); Check(InputRouter.Device == InputDevice.Keyboard, "a key switches to the keyboard"); r.QueueFree();
    }

    /// <summary>Levels, shop, missions, cards, save file. Works on a copy: the player's own file is put back.</summary>
    private void Progress()
    {
        const string path = "user://save.json"; string? mine = FileAccess.FileExists(path) ? FileAccess.GetFileAsString(path) : null;
        try
        {
            Check(SaveGame.LevelOf(79).Level == 1 && SaveGame.LevelOf(80) == (2, 0, 120), "level thresholds"); SaveGame.Xp = SaveGame.Shards = 0; SaveGame.EclipseUnlocked = false; Check(!SaveGame.Unlocked(FighterDef.EclipseIndex) && !SaveGame.Buy(0, 1), "nothing is free");
            var stats = new MatchStats { Parries = 3 }; var r = SaveGame.Settle(new(true, stats, 1, true, 0, true)); Check(r.MissionsDone.Count >= 1 && SaveGame.Active.Distinct().Count() == 3, "a finished mission is paid and replaced"); Check(SaveGame.Unlocked(FighterDef.EclipseIndex) && SaveGame.Owns(0, 4), "winning the tournament unlocks Eclipse and the shadow colours");
            SaveGame.Shards = 5000; Check(SaveGame.Buy(0, 1) && SaveGame.Owns(0, 1) && SaveGame.Shards < 5000, "buying colours"); var before = (SaveGame.Xp, SaveGame.Shards, SaveGame.Titles); SaveGame.Xp = SaveGame.Shards = SaveGame.Titles = 0; SaveGame.Palettes = new int[7]; SaveGame.Load(); Check(before == (SaveGame.Xp, SaveGame.Shards, SaveGame.Titles) && SaveGame.Owns(0, 1), "the save file round trip");
            using (var f = FileAccess.Open(path, FileAccess.ModeFlags.Write)) f.StoreString("{broken"); SaveGame.Load(); Check(FileAccess.FileExists("user://save.broken.json"), "a damaged save is kept aside");
        }
        finally { if (mine == null) DirAccess.RemoveAbsolute(path); else { using var f = FileAccess.Open(path, FileAccess.ModeFlags.Write); f.StoreString(mine); } }
        var held = new List<int>(); for (int n = 0; n < 10; n++) { var three = Cards.Draw(held, new Random(n)); Check(three.Distinct().Count() == three.Length && three.Length > 0, "upgrade cards offered are different"); held.Add(three[0]); } for (int c = 0; c < Cards.Count; c++) { var b = new BuffSet(); Cards.Apply(c, b); }
    }

    private void Data()
    {
        foreach (var m in MoveLibrary.Moves.Values)
            foreach (var p in new[] { m.Windup, m.Strike, m.Follow }) Check(p == null || PoseLibrary.All.ContainsKey(p), $"pose {p} of move {m.Id}");
        foreach (var d in Roster.All)
        {
            Check(PoseLibrary.All.ContainsKey(d.IdlePose) && PoseLibrary.All.ContainsKey(d.WinPose), $"idle/win poses of {d.English}");
            Check(d.Kit.Neutral.Length is >= 6 and <= 8, $"{d.English} neutral route has 6-8 moves"); Check(d.Kit.Air.Length == 5, $"{d.English} air string has 5 hits");
            Check(FileAccess.FileExists(d.Model) && FileAccess.FileExists(d.Portrait), $"{d.English} model and portrait");
        }
        Check(Roster.All.Select(d => d.Kit.Tilt.Id).Distinct().Count() == 7, "tilt attacks are unique");
        foreach (var r in Enum.GetValues<ComboRoute>()) Check(Roster.All.Select(d => string.Join(' ', d.Kit[r].Select(m => m.Id))).Distinct().Count() == 7, $"{r} routes are unique");
    }

    /// <summary>Mashing attack with a held direction must land the whole route on a standing foe.</summary>
    private void Routes()
    {
        foreach (var d in Roster.All) foreach (var r in Enum.GetValues<ComboRoute>())
        {
            var w = World(d.Index, d.Index == 0 ? 1 : 0); Near(w); var f = w.Teams[0].Active; int best = 0; var seen = new HashSet<string>();
            var stick = r switch { ComboRoute.Up => new Vector2(0, 1), ComboRoute.Down => new(0, -1), ComboRoute.Side => new(1, 0), _ => default };
            for (int i = 0; i < 420; i++)
            {
                w.Step(i % 4 == 0 ? new InputFrame(default, stick, Btn.Attack, Btn.Attack) : new InputFrame(default, stick, 0, 0), None);
                best = Math.Max(best, w.Teams[0].Combo); foreach (var e in w.Events) if (e.Kind == EvKind.Hit && e.Move != null) seen.Add(e.Move.Id);
                if (seen.Contains((r == ComboRoute.Up ? d.Kit.Air : d.Kit[r])[^1].Id)) break;
            }
            var want = d.Kit[r].Concat(r == ComboRoute.Up ? d.Kit.Air : Array.Empty<MoveData>()).Select(m => m.Id).Distinct().ToArray();
            var miss = want.Where(id => !seen.Contains(id)).ToArray();
            Check(miss.Length == 0, $"{d.English} {r}: missed {string.Join(",", miss)} (best combo {best})");
        }
        foreach (var d in Roster.All)
        {
            var w = World(d.Index, d.Index == 1 ? 2 : 1); Near(w, 2.2f); Run(w, 3); w.Step(new(default, new(1, 0), Btn.Attack, Btn.Attack), None); Run(w, 40);
            Check(w.Events.Any(e => e.Kind == EvKind.Hit && e.Move!.Id == d.Kit.Tilt.Id), $"{d.English} tilt attack (flick + attack) lands");
        }
    }

    /// <summary>A scripted player chains strings with dash cancels: 35+ true hits.</summary>
    private void DashCancel()
    {
        var w = World(); w.Training = true; Near(w); var t = w.Teams[0]; int best = 0, cancels = 0; t.Chakra = 100;
        for (int i = 0; i < 1500; i++)
        {
            var f = t.Active; Btn b = i % 3 == 0 ? Btn.Attack : 0;
            if (f.IsAttacking && f.Landed && f.Move!.Finisher) { b = Btn.Dash; cancels++; }
            w.Step(new(default, default, b, b), None); best = Math.Max(best, t.Combo); t.Chakra = Math.Max(t.Chakra, 60);
        }
        Check(best >= 35, $"dash cancels reach 35+ hits (best {best}, cancels {cancels})"); Check(best <= Fighter.ComboLimit + 7, $"combo limit holds ({best})");
        w = World(); Near(w); w.Step(Press(Btn.Attack), None); int hit = -1;
        for (int i = 0; i < 20 && hit < 0; i++) { w.Step(None, None); if (w.Teams[0].Active.Landed) hit = i; }
        Check(w.Teams[0].Active.Hitstop > 0, "a landed hit has hitstop"); int before = Count(w, EvKind.Dash); w.Step(Press(Btn.Dash), None); Check(Count(w, EvKind.Dash) == before + 1, "dash cancels on frame 0, inside hitstop");
    }

    private void Defence()
    {
        // perfect guard: guard goes up 4 frames before contact
        var w = World(); Near(w); w.Step(Press(Btn.Attack), None); Run(w, 2); Run(w, 10, default, new(default, default, Btn.Guard, Btn.Guard)); Check(Count(w, EvKind.PerfectGuard) == 1, "perfect guard within 8 frames"); Check(w.Teams[1].Chakra >= 50, "perfect guard gives 15 chakra");
        // plain block
        w = World(); Near(w); Run(w, 20, default, new(default, default, Btn.Guard, Btn.Guard)); w.Step(Press(Btn.Attack), new(default, default, Btn.Guard, 0)); Run(w, 14, default, new(default, default, Btn.Guard, 0)); Check(Count(w, EvKind.Block) == 1 && Count(w, EvKind.Hit) == 0, "late guard blocks without a parry");
        // guard break lasts 2.2 s
        w = World(); Near(w); w.Teams[1].Active.Guard = 2; Run(w, 20, default, new(default, default, Btn.Guard, Btn.Guard)); w.Teams[1].Active.Guard = 2; w.Step(Press(Btn.Attack), new(default, default, Btn.Guard, 0)); int stun = 0;
        for (int i = 0; i < 200; i++) { w.Step(None, new(default, default, i < 12 ? Btn.Guard : 0, 0)); if (w.Teams[1].Active.State == FighterState.GuardBreak) stun++; }
        Check(stun is >= 130 and <= 142, $"guard break stuns 2.2 s ({stun} frames)");
        // counter stance
        w = World(); Near(w); w.Step(Press(Btn.Attack), None); Run(w, 1); w.Step(None, new(default, default, Btn.Guard | Btn.Throw, Btn.Throw)); bool slowed = false; for (int i = 0; i < 40; i++) { w.Step(None, None); slowed |= w.TimeScale < .3f; }
        Check(Count(w, EvKind.CounterTrigger) == 1 && slowed, "guard + throw counters and slows time to 0.25"); Check(w.Teams[0].Health < 1, "the counter blast hurts the attacker");
        // substitution
        w = World(); Near(w); w.Step(Press(Btn.Attack), None); for (int i = 0; i < 20 && !w.Teams[1].Active.IsHurt; i++) w.Step(None, None); w.Step(None, Press(Btn.Guard)); var v = w.Teams[1].Active;
        Check(Count(w, EvKind.Substitute) == 1 && w.Teams[1].Subs == 3, "substitution spends one bar"); Check(v.CounterWindow > 28, "counter window is open"); Check(w.Teams[0].Active.TrackFreeze > 0, "attacker tracking freezes"); Check(v.Pos.Z < w.Teams[0].Active.Pos.Z, "appears behind the attacker");
        float ck = w.Teams[1].Chakra; w.Step(None, Press(Btn.Dash)); Check(v.State == FighterState.ChakraDash && w.Teams[1].Chakra >= ck, "dash in the counter window is free");
        Run(w, Team.SubRegen); Check(w.Teams[1].Subs == 4, "bars refill after 12 s");
        // grab beats guard
        w = World(); Near(w, 1.2f); Run(w, 20, default, new(default, default, Btn.Guard, Btn.Guard)); w.Step(new(default, default, Btn.Guard | Btn.Attack, Btn.Attack), new(default, default, Btn.Guard, 0)); Run(w, 20, default, new(default, default, Btn.Guard, 0)); Check(Count(w, EvKind.GuardBreak) == 1, "grab shatters a guard");
        w = World(); Near(w, 1.2f); w.Step(new(default, default, Btn.Guard | Btn.Attack, Btn.Guard), None); w.Step(new(default, default, Btn.Guard | Btn.Attack, Btn.Attack), None); bool thrown = false; for (int i = 0; i < 60; i++) { w.Step(None, None); thrown |= w.Teams[0].Active.State == FighterState.Throw; } Check(thrown && w.Teams[1].Health < .96f, "grab throws an open foe");
    }

    private void Mobility()
    {
        var w = World(); var f = w.Teams[0].Active; var right = new Vector2(1, 0);
        w.Step(new(right, right, Btn.Jump, Btn.Jump), None); Check(f.State == FighterState.NinjaMove && f.ProjectileInvuln >= 15, "jump + side = ninja move with projectile invulnerability");
        Run(w, 5); w.Step(Press(Btn.Throw), None); Check(f.State == FighterState.Shuriken, "ninja move cancels after frame 6");
        w = World(); f = w.Teams[0].Active; var run = new InputFrame(right, right, 0, 0); Run(w, 10, run); Check(f.State == FighterState.Run, "runs"); Run(w, 25, run); Check(f.State == FighterState.Sprint, $"sprint after 0.5 s ({f.State})"); w.Step(None, None); Check(f.State == FighterState.Skid, "stopping a sprint skids");
        w = World(); f = w.Teams[0].Active; var back = new Vector2(0, -1); w.Step(new(back, back, Btn.Dash, Btn.Dash), None); Check(f.State == FighterState.BackDash, "dash away = back dash"); Run(w, 12); Check(f.Distance > 9, $"back dash gains distance ({f.Distance:0.0})");
        w = World(); w.Step(Press(Btn.Dash), Press(Btn.Dash)); Run(w, 30); Check(Count(w, EvKind.ClashStart) == 1, "mutual dashes clash");
        // buffered press during recovery comes out later
        w = World(); Near(w); w.Step(Press(Btn.Attack), None); Run(w, 5); w.Step(Press(Btn.Attack), None); Run(w, 12); Check(w.Teams[0].Active.Step == 1, "0.18 s buffer carries a press to the cancel frame");
        // ukemi and wall splat
        w = World(); Near(w); var v = w.Teams[1].Active; w.Teams[0].Active.Hit(v, MoveLibrary.Get("burst"), v.Chest); Run(w, 24); w.Step(None, Press(Btn.Jump)); Check(Count(w, EvKind.Ukemi) == 1 && v.State == FighterState.AirRecovery, "jump recovers from a blowback");
        w = World(); w.Teams[0].Active.Reset(new(0, 0, 12), 0); w.Teams[1].Active.Reset(new(0, 0, 13.2f), Mathf.Pi); v = w.Teams[1].Active; w.Teams[0].Active.Hit(v, MoveLibrary.Get("fSandN"), v.Chest); Run(w, 40); Check(Count(w, EvKind.WallSplat) == 1, "blowback into the edge splats");
    }

    private void Teams()
    {
        var w = World(0, 1, 2, 3); var t = w.Teams[0]; t.Health = .5f; t.Chakra = 61; Near(w); w.Step(Press(Btn.Attack), None); Run(w, 12); int combo = t.Combo;
        w.Step(new(default, default, Btn.Guard | Btn.Assist, Btn.Assist), None); Check(t.Active.Def.Index == 2 && t.Partner!.Def.Index == 0, "leader switch swaps fighters"); Check(Math.Abs(t.Health - .5f) < .01f && t.Combo >= combo && combo > 0, "health and combo carry over"); Check(t.Active.State == FighterState.ChakraDash, "the new leader dashes in");
        w = World(0, 1, 2, 3); w.Teams[0].Active.Reset(new(0, 0, -2.5f), 0); w.Teams[1].Active.Reset(new(0, 0, 2.5f), Mathf.Pi); w.Step(Press(Btn.Assist), None); Run(w, 165); Check(w.Teams[0].Stats.BestCombo >= 3, $"assist strings hits ({w.Teams[0].Stats.BestCombo})"); Check(w.Role(0) == SupportRole.None, "assist leaves");
        w = World(0, 1, 2, 3); t = w.Teams[0]; t.DriveLeft = 600; t.Chakra = 10; w.Teams[0].Active.Reset(new(0, 0, -4), 0); w.Teams[1].Active.Reset(new(0, 0, 4), Mathf.Pi); var charge = new InputFrame(default, default, Btn.Chakra, 0); Run(w, 20, charge); w.Step(charge, Press(Btn.Dash)); Run(w, 30, charge); Check(w.Events.Any(e => e.Kind == EvKind.AssistIn && e.Power > 0), "support drive reacts to a dash");
        w = World(); t = w.Teams[0]; t.Health = .3f; t.Chakra = 100; Run(w, 60, charge); Check(t.Awakened, "holding chakra at 100% below 40% health awakens"); t.AwakenLeft = 2; Run(w, 3); Check(!t.Awakened && Count(w, EvKind.AwakenEnd) == 1, "awakening ends with an event");
        foreach (var d in Roster.All) { w = World(d.Index, 1); w.Teams[0].Chakra = 100; w.Step(Press(Btn.Jutsu), None); Run(w, 150); Check(Count(w, EvKind.JutsuFire) == 1 && w.Teams[1].Health < 1, $"{d.English} jutsu hits a still foe"); }
    }

    private void Ultimates()
    {
        foreach (var d in Roster.All)
        {
            var w = World(d.Index, 1); w.Teams[0].Chakra = 100; w.Step(Press(Btn.Ultimate), None); for (int i = 0; i < 100 && w.Cine == null; i++) w.Step(None, None);
            Check(w.Cine != null, $"{d.English} ultimate connects"); int n = 0; while (w.Cine != null && n++ < 900) w.Step(n % 4 == 0 ? Press(Btn.Attack) : None, None);
            Check(w.Teams[1].Health is < .85f and > .4f, $"{d.English} ultimate damage ({w.Teams[1].Health:0.00})"); Run(w, 90); Check(w.Teams[1].Active.IsFree, "victim gets up again");
        }
    }

    private static ulong Hash(CombatWorld w)
    {
        ulong h = 14695981039346656037; void Mix(float f) { h ^= BitConverter.SingleToUInt32Bits(f); h *= 1099511628211; }
        foreach (var t in w.Teams) { Mix(t.Health); Mix(t.Chakra); Mix(t.Combo); Mix(t.Active.Pos.X); Mix(t.Active.Pos.Y); Mix(t.Active.Pos.Z); Mix(t.Active.Yaw); Mix((int)t.Active.State); }
        return h;
    }

    private void Determinism()
    {
        ulong Play(uint seed)
        {
            var w = World(3, 6, 4, 5, seed); for (int i = 0; i < 2; i++) w.Brains[i] = new FighterAI(w, 2, AiStyle.Balanced); ulong h = 0;
            for (int i = 0; i < 2400; i++) { w.Step(None, None); w.Events.Clear(); h = h * 31 + Hash(w); }
            return h;
        }
        Check(Play(11) == Play(11), "same seed, same fight"); Check(Play(11) != Play(12), "another seed, another fight");
    }

    /// <summary>Computer against computer over every pairing: no bad numbers, every fight ends, every state is reached.</summary>
    private void Matches()
    {
        var states = new HashSet<FighterState>(); var kinds = new HashSet<EvKind>(); int best = 0, over = 0, games = 0; long ticks = 0; var wins = new int[7]; var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int g = 0; g < 105; g++)
        {
            int a = g % 7, b = (g / 7 + a + 1) % 7; var w = World(a, b, (a + 2) % 7, (b + 3) % 7, (uint)(g + 1)); w.BossPhases = true; int lv = g % 3;
            w.Brains[0] = new FighterAI(w, lv, w.Teams[0].Active.Def.Style); w.Brains[1] = new FighterAI(w, lv, w.Teams[1].Active.Def.Style); games++;
            for (int i = 0; i < 99 * 60 + 600; i++)
            {
                w.Step(None, None); ticks++; foreach (var t in w.Teams) { states.Add(t.Active.State); best = Math.Max(best, t.Combo); if (!t.Active.Pos.IsFinite() || t.Active.Pos.Length() > 40 || float.IsNaN(t.Health)) { Check(false, $"bad position in game {g} tick {i}"); return; } }
                foreach (var e in w.Events) kinds.Add(e.Kind); w.Events.Clear();
                if (w.Over && w.OverFrames > 60) { over++; break; }
            }
            if (w.Winner >= 0) wins[w.Winner == 0 ? a : b]++;
        }
        GD.Print($"AI matches: {over}/{games} ended by KO, best combo {best}, {ticks / (float)games / 60:0} s average, {sw.Elapsed.TotalMilliseconds * 1000 / ticks:0} us/tick, wins {string.Join(' ', wins)}");
        Check(over > games * .8f, $"most fights end by KO ({over}/{games})");
        foreach (var s in Enum.GetValues<FighterState>()) Check(states.Contains(s), $"state {s} is reached");
        foreach (var k in Enum.GetValues<EvKind>()) if (k is not (EvKind.Say or EvKind.NoSubs or EvKind.NotReady or EvKind.AwakenEnd)) Check(kinds.Contains(k), $"event {k} happens");
    }
}
