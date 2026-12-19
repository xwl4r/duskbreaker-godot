using System;
using Duskbreaker.Anim;
using Duskbreaker.Arenas;
using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.Vfx;
using Duskbreaker.View;
using Godot;

namespace Duskbreaker.UI;

/// <summary>The living backdrop of the menus: an arena with the chosen fighter standing in it.</summary>
public partial class Stage : Node3D
{
    private Arena _arena = null!; private FighterView? _who; private readonly Camera3D _cam = new(); private readonly ParticleField _fx = new(); private float _time, _since, _shift = 1.15f; public float Shift = 1.15f; private int _palette = -1, _motes;

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; ProcessMode = ProcessModeEnum.Always; _cam.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; SetArena(0); AddChild(_fx); AddChild(_cam); _cam.Far = 320; _cam.Near = .1f; _cam.Fov = 34; _cam.MakeCurrent();
    }

    public void SetArena(int i)
    {
        if (_arena != null) { if ((int)_arena.Kind == i) return; _arena.QueueFree(); RemoveChild(_arena); }
        _arena = GD.Load<PackedScene>($"res://Scenes/Arenas/{(ArenaKind)i}.tscn").Instantiate<Arena>(); AddChild(_arena); _who?.SetMood(_arena.Mood);
    }

    /// <summary>Puts a fighter on stage. A new one arrives with a strike, the same one just changes colours.</summary>
    public void Show(FighterDef d, int palette)
    {
        bool same = _who?.Def == d; if (same && palette == _palette) return; _who?.QueueFree(); _palette = palette; _who = FighterView.Create(d, palette); _who.Directed = true; AddChild(_who); _who.SetMood(_arena.Mood); _who.Place(default, 0); _since = same ? 9 : 0;
        if (!same) { _who.Act(new PoseKey(0, d.Blade ? "wThru" : "wJabR", 1), new PoseKey(8, d.Blade ? "slR1" : "palmR", 4), new PoseKey(40, d.WinPose, 16), new PoseKey(170, d.IdlePose, 20)); _fx.Ring(new(0, 1, 0), 3.4f, _who.Element, .4f); _fx.Motes(default, 30, _who.Element, 1.1f, 4, .06f, 1); }
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, .1); _time += dt; _since += dt; _who?.Perform(dt, _time); if (_who != null && ++_motes % 14 == 0) _fx.Motes(default, 1, _who.Element, 1.2f, 1.2f, .04f, 2.2f); _fx.Advance(dt);
        float side = Loc.Rtl ? -1 : 1, a = .38f * side + Mathf.Sin(_time * .22f) * .1f, zoom = 5.1f - .5f * Mathf.Exp(-_since * 3); _cam.LookAtFromPosition(new(Mathf.Sin(a) * zoom, 1.25f, Mathf.Cos(a) * zoom), new(0, 1.02f, 0)); _shift = Mathf.Lerp(_shift, Shift, 1 - Mathf.Exp(-dt * 7)); _cam.HOffset = -_shift * side;
    }
}
