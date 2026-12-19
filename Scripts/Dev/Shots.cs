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
}
