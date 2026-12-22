using System;
using System.Collections.Generic;
using Duskbreaker.Arenas;
using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.Settings;
using Duskbreaker.View;
using Godot;

namespace Duskbreaker.Vfx;

/// <summary>Turns combat events into particles, shock rings, craters, flashes, decoys and projectile views.</summary>
public partial class VfxDirector : Node3D
{
    private sealed class Decal { public required MeshInstance3D Node; public required ShaderMaterial Mat; public float Age = 99, Life = 4; }
    private sealed class Wave { public required MeshInstance3D Node; public required ShaderMaterial Mat; public float Age = 99, Life = .45f; }
    private sealed class Loose { public required MeshInstance3D Node; public Vector3 Vel, Spin; public float Left; }

    public readonly ParticleField Fx = new();
    private readonly List<Decal> _cracks = new(); private readonly List<Wave> _waves = new(); private readonly List<Loose> _loose = new(); private readonly List<ShotView> _shots = new();
    private readonly OmniLight3D _light = new() { OmniRange = 7, ShadowEnabled = false, LightEnergy = 0 };
    private int _crack, _wave, _speedTick;
    private readonly Arena _arena; private readonly Func<Fighter, FighterView?> _view; private readonly CombatWorld _world;
    private Color _dust; private Battle? _battle; private int _ringTick = -99, _impactTick = -99;
    private Battle? B => _battle ??= GetParent() as Battle;
    /// <summary>At most one ring every 12 ticks, so a combo is not a stack of circles.</summary>
    private bool RingFree() { if (_speedTick - _ringTick < 12) return false; _ringTick = _speedTick; return true; }

    public VfxDirector() : this(null!, null!, null!) { }
    public VfxDirector(CombatWorld world, Arena arena, Func<Fighter, FighterView?> view) => (_world, _arena, _view) = (world, arena, view);

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; AddChild(Fx); AddChild(_light); _dust = _arena.Mood.Dust with { A = .5f }; bool lake = _arena.Kind == ArenaKind.MoonlitLake;
        for (int i = 0; i < 7; i++) { var m = Res.Mat("Vfx/ground_crack"); var n = Mesh(new PlaneMesh { Size = Vector2.One }, m); _cracks.Add(new Decal { Node = n, Mat = m }); }
        for (int i = 0; i < 6; i++) { var m = Res.Mat("Vfx/shockwave"); var n = Mesh(new PlaneMesh { Size = Vector2.One }, m); _waves.Add(new Wave { Node = n, Mat = m }); }
        if (lake) _dust = new(.75f, .82f, 1, .4f);
    }

    private MeshInstance3D Mesh(Mesh mesh, Material mat) { var n = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(n); return n; }

    public static (Color Main, Color Second) Tones(MoveFx fx, Color element) => fx switch
    {
        MoveFx.Sand => (new("ffc45a"), new("a8743a")), MoveFx.Fire => (new("ff6a1e"), new("ffd27a")), MoveFx.Ice => (new("8fe6ff"), new("ffffff")), MoveFx.Shadow => (new("b46cff"), new("3a1a66")),
        MoveFx.Lightning => (new("ff6fb0"), new("fff0fa")), MoveFx.Wind => (new("4dffb0"), new("eafff6")), MoveFx.Void => (new("8f55ff"), new("ff8ae0")), _ => (element, Colors.White),
    };

    // ---------------------------------------------------------------- building blocks
    public void Crack(Vector3 at, float size, Color heat, float glow = 1, float life = 5, Vector3? wall = null)
    {
        if (wall == null && _arena.Kind == ArenaKind.MoonlitLake) { _arena.Ripple(at, 1.6f); Splash(at, size); return; }
        var d = _cracks[_crack++ % _cracks.Count]; d.Age = 0; d.Life = life; d.Node.Visible = true; d.Node.Scale = new(size, 1, size); d.Mat.Param("seed", Fx.R(0, 1)); d.Mat.Param("heat", heat); d.Mat.Param("heat_amount", glow); d.Mat.Param("age", 0f);
        if (wall is { } n) { d.Node.GlobalPosition = at; d.Node.Basis = new Basis(n.Cross(Vector3.Up).Normalized(), n, Vector3.Up).Scaled(Vector3.One * size); } else { d.Node.Basis = Basis.Identity.Scaled(Vector3.One * size); d.Node.GlobalPosition = new(at.X, .025f + _crack % 7 * .002f, at.Z); }
    }

    private void Splash(Vector3 at, float size) { Fx.Sparks(at with { Y = .1f }, (int)(size * 9), new(.75f, .85f, 1), 5 + size, new(0, 1, 0), .7f, .05f, 16); Fx.Smoke(at with { Y = .1f }, 5, new(.8f, .88f, 1, .35f), 2, .5f, .5f, 1.6f); }

    public void Shock(Vector3 at, float size, Color c, float life = .4f, Vector3? normal = null)
    {
        var w = _waves[_wave++ % _waves.Count]; w.Age = 0; w.Life = life; w.Node.Visible = true; w.Mat.Param("tint", c); w.Mat.Param("age", 0f); var b = Basis.Identity;
        if (normal is { } n && Math.Abs(n.Y) < .99f) { var x = n.Cross(Vector3.Up).Normalized(); b = new Basis(x, n, x.Cross(n)); }
        w.Node.Basis = b.Scaled(Vector3.One * size); w.Node.GlobalPosition = at;
    }

    /// <summary>Draws every jutsu shape and shader once, too small to see, while the match is still fading in. Otherwise each one stalls the fight the first time it is used.</summary>
    public async void Warm(Vector3 at)
    {
        var all = new Node3D { Scale = Vector3.One * .001f }; AddChild(all); all.Position = at; Mesh[] shapes = { EffectMeshes.Falcon, EffectMeshes.FireBody, EffectMeshes.Crescent, EffectMeshes.CycloneRibbons("jutsuCyclone", 9, 3.6f, .35f, 1.5f, 1.6f, .55f), EffectMeshes.Bolt(new(0, 15, 0), default, 7, 6), EffectMeshes.IceCluster(0, 5, .42f, 1.5f, .35f), EffectMeshes.IceShard(0), EffectMeshes.Shuriken, EffectMeshes.Decoy };
        string[] looks = { "Ultimates/spirit_form", "Ultimates/flame_ball", "Ultimates/crescent_wave", "Ultimates/cyclone_ribbon", "Ultimates/lightning_bolt", "Ultimates/ice_crystal", "Ultimates/ice_crystal", "Arena/arena_toon", "Arena/arena_toon" };
        for (int i = 0; i < shapes.Length; i++) all.AddChild(new MeshInstance3D { Mesh = shapes[i], MaterialOverride = Res.Mat(looks[i]) });
        foreach (var look in new[] { "Ultimates/singularity", "Vfx/ground_crack", "Vfx/shockwave", "Characters/guard_shield", "Characters/aura" }) all.AddChild(new MeshInstance3D { Mesh = new QuadMesh(), MaterialOverride = Res.Mat(look) });
        for (int i = 1; i < 4; i++) { EffectMeshes.IceCluster(i, 5, .42f, 1.5f, .35f); EffectMeshes.IceShard(i); } EffectMeshes.IceShard(4); for (int i = 0; i < Rocks.Length; i++) RockMesh(i);
        for (int i = 0; i < 4; i++) { Flash(at, Colors.White, .05f); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (!IsInstanceValid(this) || !IsInsideTree()) return; }
        all.QueueFree();
    }

    public void Flash(Vector3 at, Color c, float energy) { energy = Math.Min(3, energy * .6f); _light.GlobalPosition = at; _light.LightColor = c; _light.LightEnergy = Math.Max(_light.LightEnergy, energy); } // capped: a white-lit fighter is a lost silhouette

    /// <summary>A sculpted piece that flies, tumbles and lands.</summary>
    public MeshInstance3D Throw(Mesh mesh, Material mat, Vector3 at, Vector3 vel, float scale = 1, float life = 1.4f)
    {
        var n = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Scale = Vector3.One * scale }; AddChild(n); n.GlobalPosition = at; _loose.Add(new Loose { Node = n, Vel = vel, Spin = Fx.Dir() * Fx.R(4, 12), Left = life }); return n;
    }

    private static readonly Dictionary<string, ShaderMaterial> Shared = new();
    private static ShaderMaterial Get(string key, Func<ShaderMaterial> make) => Shared.TryGetValue(key, out var m) ? m : Shared[key] = make();

    public void Rubble(Vector3 at, int n, float force) { var mat = Get("rubble" + _arena.Kind, () => Res.Mat("Arena/arena_toon", ("shade_tint", _arena.Mood.Shade), ("detail", 0f))); for (int i = 0; i < Fx.Scaled(n); i++) Throw(RockMesh(i % 4), mat, at + Fx.Dir(0) * .3f, (Fx.Dir(.3f) + Vector3.Up * .6f) * force * Fx.R(.5f, 1), Fx.R(.5f, 1.3f)); }
    private static readonly ArrayMesh?[] Rocks = new ArrayMesh?[4];
    private ArrayMesh RockMesh(int i) { if (Rocks[i] is { } r) return r; var f = new MeshForge { Rng = new Random(90 + i) }; f.Rock(default, new(.16f, .11f, .14f), (_, _) => new Color(.28f, .24f, .27f), 1, 6, .2f); return Rocks[i] = f.Build(); }

    private void Element(MoveFx fx, Vector3 at, Vector3 dir, float k, Color element)
    {
        var (a, b) = Tones(fx, element); int n = (int)(14 * k);
        switch (fx)
        {
            case MoveFx.Sand: Fx.Smoke(at, n / 3, b with { A = .4f }, 4 * k, .4f, .5f, 1.5f); Fx.Sparks(at, n, a, 9 * k, dir * .7f, .5f, .045f); break;
            case MoveFx.Fire: Fx.Smoke(at, n / 2, new(.25f, .12f, .1f, .5f), 3, .5f, .7f, 2); for (int i = 0; i < Fx.Scaled(n); i++) { var d = Fx.Dir(-.2f); Fx.Add(new() { Pos = at + d * .2f, Vel = (d + dir * .6f) * 5 * k, Color = i % 2 == 0 ? a : b, Size = Fx.R(.2f, .5f) * k, Grow = -.4f, Life = Fx.R(.25f, .5f), Drag = 3, Gravity = -5, Shape = Sprite.Stroke, Rot = Fx.R(0, 6) }); } Fx.Sparks(at, n, b, 8, dir, .7f, .04f, -2); break;
            case MoveFx.Ice: Fx.Shards(at, n, a, 9 * k, dir * .5f, .13f, .9f); Fx.Smoke(at, n / 2, new(.85f, .96f, 1, .45f), 3, .5f, .6f, .4f); for (int i = 0; i < Fx.Scaled(4); i++) Throw(EffectMeshes.IceShard(i % 5), Get("iceShard", () => Res.Mat("Ultimates/ice_crystal")), at, (Fx.Dir(0) + dir * .6f + Vector3.Up * .4f) * 6 * k, .22f); break;
            case MoveFx.Shadow: for (int i = 0; i < Fx.Scaled(5); i++) Fx.Add(new() { Pos = at + Fx.Dir() * .3f, Color = i % 2 == 0 ? a : new(.9f, .8f, 1), Size = Fx.R(1, 1.8f) * k, Life = .2f, Shape = Sprite.Stroke, Rot = Fx.R(0, 6), Grow = 3 }); Fx.Smoke(at, n / 3, b with { A = .45f }, 3, .4f, .5f); break;
            case MoveFx.Lightning: for (int i = 0; i < 3; i++) { var t = at + (Fx.Dir(-.1f) + dir * .5f) * 2.2f * k; Bolt(at, t, a, .22f, .55f); } Fx.Sparks(at, n * 2, b, 13 * k, dir * .4f, .3f, .035f, 4); break;
            case MoveFx.Wind: Fx.Shards(at, n, a, 8 * k, dir * .5f + Vector3.Up * .4f, .09f, .8f, Sprite.Leaf); for (int i = 0; i < 3; i++) Fx.Add(new() { Pos = at, Color = i == 0 ? b : a, Size = (1 + i * .5f) * k, Grow = 5, Life = .24f, Shape = Sprite.Stroke, Rot = i * 1.1f + Fx.R(0, 1), Spin = 9 }); break;
            case MoveFx.Void: Fx.Inhale(at, n, a, 2.2f * k, .22f); Fx.Smoke(at, n / 4, new(.1f, .03f, .2f, .5f), 3, .4f, .5f); Fx.Sparks(at, n, b, 8 * k, dir, .5f, .04f, 0); break;
        }
    }

    private readonly List<(MeshInstance3D Node, ShaderMaterial Mat, float Left, float Life)> _bolts = new();
    public void Bolt(Vector3 from, Vector3 to, Color c, float life = .3f, float width = 1, int branches = 2)
    {
        var m = Res.Mat("Ultimates/lightning_bolt", ("tint", c), ("width", width)); var n = Mesh(EffectMeshes.Bolt(default, to - from, (int)(GD.Randi() & 0xFFFF), branches, .7f), m); n.GlobalPosition = from; n.Visible = true; _bolts.Add((n, m, life, life));
    }

    // ---------------------------------------------------------------- events
    public void Handle(in CombatEvent e)
    {
        var c = e.A is { } x && _view(x) is { } av ? av.Element : e.A?.Def.Element ?? Colors.White; var p = e.Pos;
        switch (e.Kind)
        {
            case EvKind.Hit: Hit(e, c); break;
            case EvKind.CounterHit: Fx.Star(p, 1, new(1, .3f, .25f), .12f); break;
            case EvKind.Block: Fx.Star(p, .4f, new(.6f, .9f, 1), .07f); Fx.Streaks(p, 6, -e.Dir, new(.6f, .9f, 1), 9, .5f, .1f); if (RingFree()) Fx.Ring(p, 1, new(.4f, .8f, 1), .2f); if (e.A != null) _view(e.A)?.ShieldHit(false); break;
            case EvKind.PerfectGuard: Fx.Star(p, 1, new(1, .85f, .35f), .14f); Fx.Ring(p, 3.2f, new(1, .82f, .3f), .35f); Fx.Sparks(p, 26, new(1, .85f, .4f), 11, default, .5f); Flash(p, new(1, .85f, .4f), 5); if (e.A != null) _view(e.A)?.ShieldHit(true); break;
            case EvKind.GuardBreak: if (e.B != null) _view(e.B)?.ShieldBreak(); Fx.Shards(p, 34, new(1, .3f, .3f), 9, default, .16f, .9f); Fx.Ring(p, 4, new(1, .25f, .2f), .4f); Fx.Star(p, 1.1f, new(1, .5f, .4f), .12f); Flash(p, new(1, .3f, .2f), 4); break;
            case EvKind.CounterTrigger: Fx.Ring(p, 5, new(1, .4f, .3f), .5f); Fx.Ring(p, 2.6f, Colors.White, .3f); Fx.Inhale(p, 30, new(1, .7f, .5f), 3.5f, .3f); Flash(p, new(1, .6f, .4f), 5); break;
            case EvKind.WallSplat: Crack(p + e.Dir * -.35f, 3.4f, c, .8f, 4, -e.Dir); Rubble(p, 10, 7); Fx.Smoke(p, 14, _dust, 5, .6f, .8f); Shock(p, 4, _dust with { A = 1 }, .35f, e.Dir); break;
            case EvKind.GroundImpact: Crack(p, 2.2f + 1.6f * e.Power, c, .5f); Fx.Smoke(p, (int)(12 * e.Power), _dust, 5, .5f, .7f); Rubble(p, (int)(5 * e.Power), 5); Shock(p with { Y = .06f }, 4.5f * e.Power, _dust with { A = 1 }, .35f); break;
            case EvKind.Ko: Fx.Star(p, 1.8f, c, .16f); Fx.Ring(p, 8, c, .6f); Fx.Streaks(p, 24, e.Dir, c, 22, .5f, .25f, .06f); Fx.Sparks(p, 40, c, 16, e.Dir * .5f, .9f, .06f); Crack(p with { Y = 0 }, 6, c, 1.2f, 6); Flash(p, c, 4); if (B is { } kb) { kb.Cam.Punch(e.Dir, 12, 6); kb.Screen.Punch(.06f, true); } break;
            case EvKind.Swing: if (e.Tier >= ImpactTier.Heavy && e.A!.Grounded) Fx.Smoke(e.A.Pos, 4, _dust, 2.5f, .35f, .45f); if (e.Move is { Fx: not MoveFx.None } m) { var (t, _) = Tones(m.Fx, c); Fx.Motes(e.A!.Pos, 12, t, .7f, 3.5f); Fx.Glow(p, .8f, t, .18f); } break;
            case EvKind.Dash: Fx.Ring(p + new Vector3(0, .9f, 0), 2.4f, new(.5f, .8f, 1), .25f); Shock(p with { Y = .06f }, 3.2f, new(.5f, .8f, 1), .3f); Fx.Smoke(p, 9, _dust, 4, .45f, .6f); if (e.Power >= 1) { Fx.Star(p + new Vector3(0, 1, 0), 1.3f, new(.6f, .85f, 1), .2f); Fx.Sparks(p + new Vector3(0, 1, 0), 18, new(.6f, .85f, 1), 10); } _arena.Ripple(p, 1); break;
            case EvKind.NinjaMove: Fx.Smoke(p, 6, _dust, 3, .35f, .45f); _arena.Ripple(p, .7f); break;
            case EvKind.Jump: Fx.Smoke(p, 5, _dust, 2.5f, .3f, .4f); if (e.Power > 0) Fx.Ring(p, 1.3f, new(.7f, .9f, 1), .22f, true); _arena.Ripple(p, .8f); break;
            case EvKind.Land: Fx.Smoke(p, 3 + (int)(6 * e.Power), _dust, 3, .35f, .5f); _arena.Ripple(p, .9f); if (e.Power > .7f) Crack(p, 1.2f + e.Power, c, .3f, 3); break;
            case EvKind.Step: if (_arena.Kind == ArenaKind.MoonlitLake) { _arena.Ripple(p, .35f + e.Power * .5f); if (e.Power >= 1) Fx.Sparks(p with { Y = .05f }, 4, new(.75f, .85f, 1), 3, Vector3.Up, .4f, .03f); } else if (e.Power >= 1) Fx.Smoke(p, 2, _dust, 1.6f, .3f, .55f, .7f); break;
            case EvKind.SprintStart: Shock(p with { Y = .06f }, 2.6f, _dust with { A = 1 }, .3f); Fx.Smoke(p, 8, _dust, 4, .4f, .6f); break;
            case EvKind.Skid: for (int i = 0; i < Fx.Scaled(12); i++) Fx.Add(new() { Pos = p + e.Dir * Fx.R(0, .06f) + Fx.Dir() * .2f, Vel = e.Dir * Fx.R(.2f, .6f) + Vector3.Up * Fx.R(.4f, 1.6f), Color = _dust, Size = .3f, Grow = .9f, Life = Fx.R(.5f, .8f), Drag = 2, Shape = Sprite.Smoke, Rot = Fx.R(0, 6) }); _arena.Ripple(p, 1.1f); break;
            case EvKind.Substitute:
                var mat = Get("decoy", () => Res.Mat("Arena/arena_toon", ("detail", .25f), ("rim_strength", .5f), ("fill", .12f))); Fx.Smoke(p + new Vector3(0, .9f, 0), 6, new(.93f, .92f, .96f, .3f), 3, .35f, .4f, .6f, .35f); Throw(EffectMeshes.Decoy, mat, p + new Vector3(0, 1, 0), new(Fx.R(-1, 1), 4.2f, Fx.R(-1, 1)), .8f, 1.1f);
                var to = p + e.Dir; Fx.Smoke(to + new Vector3(0, .9f, 0), 5, new(.93f, .92f, .96f, .3f), 2.5f, .35f, .4f); Fx.Shards(p + Vector3.Up, 10, new(.38f, .6f, .22f), 4, Vector3.Up, .09f, 1.1f, Sprite.Leaf); Fx.Shards(p + Vector3.Up, 6, new(.72f, .5f, .2f), 3.5f, Vector3.Up, .08f, 1, Sprite.Leaf); break;
            case EvKind.ClashStart: Fx.Star(p, 1.4f, c, .2f); Shock(p with { Y = .06f }, 8, c, .5f); Crack(p, 4.5f, c, 1); Rubble(p with { Y = .1f }, 8, 6); Flash(p, Colors.White, 8); break;
            case EvKind.ClashEnd: Fx.Star(p, 1.5f, c, .2f); Fx.Ring(p, 6, c, .5f); Fx.Sparks(p, 40, c, 15, e.Dir); Crack(p, 5, c, 1); break;
            case EvKind.JutsuSeal: Fx.Motes(e.A!.Pos, 16, c, .8f, 3); if (e.Power >= 1) { Shock(e.A.Pos with { Y = .06f }, 3, c, .4f); Fx.Glow(e.A.Chest, .9f, c, .3f); } break;
            case EvKind.JutsuFire: if (RingFree()) Fx.Ring(p, 2.6f, c, .3f); Fx.Star(p, .8f, c, .12f); Fx.Sparks(p, 20, c, 9, e.Dir); Flash(p, c, 5); break;
            case EvKind.Shuriken: Fx.Glow(p, .3f, e.Power > 0 ? c : Colors.White, .1f); break;
            case EvKind.ProjectileEnd: if (e.Move is { } pm) { Element(pm.Fx, p, default, .5f + e.Power * .7f, c); Fx.Star(p, .9f * e.Power, c, .2f); if (pm.Fx == MoveFx.Lightning) { Crack(p, 3.4f, c, 1.4f); Shock(p with { Y = .06f }, 4, c, .35f); } Flash(p, c, 4); } break;
            case EvKind.AwakenStart: Fx.Inhale(p + Vector3.Up, 50, c, 5, .5f, .06f); Crack(p, 4, c, 1.4f, 6); break;
            case EvKind.AwakenBurst: Shock(p with { Y = .07f }, 12, c, .7f); Fx.Ring(p + Vector3.Up, 7, c, .5f); Fx.Sparks(p + Vector3.Up, 60, c, 14, Vector3.Up * .4f, .9f, .06f, 2); Fx.Star(p + Vector3.Up, 2.6f, c, .35f); Rubble(p, 14, 8); Crack(p, 6, c, 1.6f, 7); Flash(p + Vector3.Up, c, 9); break;
            case EvKind.AwakenEnd: Fx.Smoke(e.A!.Pos + Vector3.Up, 10, c with { A = .4f }, 2, .5f, .8f, 1.4f); break;
            case EvKind.UltCharge: Shock(p with { Y = .06f }, 7, c, .5f); Fx.Motes(p, 40, c, 1.3f, 6, .07f, 1); Fx.Inhale(p + Vector3.Up, 30, c, 4, .45f); Crack(p, 3.4f, c, 1.5f); break;
            case EvKind.UltEnd: Crack(p, 8, c, 1.2f, 8); Shock(p with { Y = .07f }, 12, c, .7f); Fx.Smoke(p, 20, _dust, 7, .9f, 1); break;
            case EvKind.AssistIn or EvKind.AssistOut: if (e.Text == "blink") { Fx.Smoke(p + Vector3.Up, 10, c with { A = .55f }, 2.5f, .45f, .45f); } else { Fx.Smoke(p + Vector3.Up, 7, new(.9f, .9f, .95f, .4f), 3, .4f, .45f); Fx.Ring(p + Vector3.Up, 2, c, .25f); } break;
            case EvKind.Switch: Fx.Star(p + Vector3.Up, 1.8f, c, .3f); Fx.Ring(p + Vector3.Up, 4, c, .4f); Flash(p + Vector3.Up, c, 5); break;
            case EvKind.Ukemi: Fx.Ring(p, 1.8f, new(.6f, .95f, 1), .25f); Fx.Smoke(p, 5, _dust, 2, .3f, .4f); break;
            case EvKind.PhaseTwo: Shock(p with { Y = .07f }, 16, c, .9f); Fx.Inhale(p + Vector3.Up, 70, c, 7, .6f, .07f); Crack(p, 8, c, 2, 9); Fx.Smoke(p + Vector3.Up, 30, new(.12f, .04f, .22f, .8f), 6, 1, 1.2f); Flash(p + Vector3.Up, c, 10); break;
        }
    }

    private void Hit(in CombatEvent e, Color element)
    {
        var p = e.Pos; var m = e.Move!; var (a, _) = Tones(m.Fx, element); bool blade = m.Sound == HitSound.Blade; int t = (int)e.Tier; float k = t switch { 0 => .7f, 1 => 1, 2 => 1.4f, _ => 1.9f }; var dir = e.Dir.LengthSquared() > .01f ? e.Dir.Normalized() : Vector3.Up;
        // a small hot core (white only at its centre, from the shader), a slash along the blow, and sparks thrown the same way: 3 to 10 frames
        Fx.Star(p, .42f * k, a, .045f + .013f * t); Fx.Glow(p, .3f * k, a with { A = .7f }, .05f + .015f * t, 0);
        Fx.Add(new() { Pos = p, Color = blade ? Colors.White : a, Size = (blade ? 1f : .65f) * k, Grow = 2, Life = .05f + .015f * t, Shape = Sprite.Stroke, Rot = Fx.ScreenAngle(dir) });
        Fx.Streaks(p, 3 + 2 * t, dir, a, 13 + 3 * t, .3f, .07f + .015f * t);
        if (t >= 2 && RingFree()) Fx.Ring(p, (t == 2 ? 1.5f : 2.6f), a, .2f);
        if (t >= 2) { Fx.Smoke(e.B!.Pos, 4, _dust, 4, .45f, .5f); Flash(p, a, 1.2f * k); if (e.B.Grounded || m.LaunchType is LaunchType.Bounce or LaunchType.Slam) Crack(e.B.Pos, 1.7f * k, a, .8f); }
        if (t == 3) { Element(m.Fx, p, dir, 1.1f, element); Rubble(e.B!.Pos, 6, 7); }
        else if (m.Fx != MoveFx.None) Element(m.Fx, p, dir, .6f, element);
        // camera and screen: recoil along the blow on every hit, punch-in and an ink frame on heavies, speed lines on launchers
        if (B is { } b)
        {
            b.Cam.Punch(dir, t switch { 0 => 1.2f, 1 => 2.5f, 2 => 6, _ => 10 }, t switch { 0 => 0, 1 => .3f, 2 => 1.6f, _ => 3 });
            if (t == 3 || t == 2 && _speedTick - _impactTick > 40) { _impactTick = _speedTick; b.Screen.Punch(t == 3 ? .05f : .034f, true); }
            if (t >= 2 && m.LaunchType is LaunchType.Launch or LaunchType.Blowback or LaunchType.Bounce or LaunchType.Slam) b.Screen.LineBurst(t == 3 ? .8f : .55f, a);
        }
    }

    /// <summary>Called after each simulation tick.</summary>
    public void Capture()
    {
        foreach (var s in _world.Shots) if (!_shots.Exists(v => v.Sim == s)) { var v = new ShotView(s, Fx, _view(s.Owner)?.Element ?? s.Owner.Def.Element); AddChild(v); _shots.Add(v); }
        foreach (var v in _shots) v.Capture();
        _speedTick++;
        foreach (var t in _world.Teams) foreach (var f in new[] { t.Active, t.Partner })
        {
            if (f is not { Present: true }) continue; var c = _view(f)?.Element ?? f.Def.Element;
            if (f.State == FighterState.ChakraDash && f.Hitstop == 0) { Fx.Glow(f.Chest, .55f, new(.45f, .75f, 1), .22f, -1.2f); if ((_speedTick & 1) == 0) Fx.Sparks(f.Chest, 1, new(.6f, .85f, 1), 1.5f, default, .4f, .035f, 0); }
            if (f.State is FighterState.Charge or FighterState.AwakenCut && _speedTick % 2 == 0) { Fx.Motes(f.Pos, 2, c, .9f, 4.5f, .05f, .6f); if (_speedTick % 24 == 0) Shock(f.Pos with { Y = .05f }, 3.4f, c, .5f); }
            if (t.Awakened && _speedTick % 5 == 0) Fx.Motes(f.Pos, 1, c, .5f, 3, .045f, .6f);
            if (f.State == FighterState.Blowback && _speedTick % 2 == 0) Fx.Smoke(f.Chest, 1, _dust with { A = .35f }, .4f, .3f, .4f, 0, .1f);
        }
    }

    public void Show(float alpha, float delta)
    {
        for (int i = _shots.Count - 1; i >= 0; i--) if (!_shots[i].Show(alpha, delta)) { _shots[i].QueueFree(); _shots.RemoveAt(i); }
        foreach (var d in _cracks) if (d.Age < d.Life) { d.Age += delta; d.Mat.Param("age", d.Age / d.Life); d.Node.Visible = d.Age < d.Life; }
        foreach (var w in _waves) if (w.Age < w.Life) { w.Age += delta; w.Mat.Param("age", Math.Min(1, w.Age / w.Life)); w.Node.Visible = w.Age < w.Life; }
        for (int i = _bolts.Count - 1; i >= 0; i--) { var b = _bolts[i]; b.Left -= delta; b.Mat.Param("fade", Math.Max(0, b.Left / b.Life)); if (b.Left <= 0) { b.Node.QueueFree(); _bolts.RemoveAt(i); } else _bolts[i] = b; }
        for (int i = _loose.Count - 1; i >= 0; i--)
        {
            var l = _loose[i]; l.Left -= delta; if (l.Left <= 0) { l.Node.QueueFree(); _loose.RemoveAt(i); continue; }
            l.Vel.Y -= 17 * delta; var pos = l.Node.GlobalPosition + l.Vel * delta; if (pos.Y < .06f && l.Vel.Y < 0) { pos.Y = .06f; l.Vel = new(l.Vel.X * .5f, -l.Vel.Y * .32f, l.Vel.Z * .5f); l.Spin *= .4f; }
            l.Node.GlobalPosition = pos; l.Node.Rotation += l.Spin * delta; if (l.Left < .25f) l.Node.Scale *= 1 - delta * 5;
        }
        _light.LightEnergy = Mathf.MoveToward(_light.LightEnergy, 0, delta * 42); Fx.Advance(delta);
    }

    public void Clear()
    {
        foreach (var s in _shots) s.QueueFree(); _shots.Clear(); foreach (var l in _loose) l.Node.QueueFree(); _loose.Clear(); Fx.Clear(); foreach (var d in _cracks) { d.Age = 99; d.Node.Visible = false; } foreach (var w in _waves) { w.Age = 99; w.Node.Visible = false; } _light.LightEnergy = 0;
    }
}
