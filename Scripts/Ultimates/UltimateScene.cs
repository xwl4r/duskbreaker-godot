using System;
using System.Collections.Generic;
using Duskbreaker.Anim;
using Duskbreaker.Arenas;
using Duskbreaker.Audio;
using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.Settings;
using Duskbreaker.Vfx;
using Duskbreaker.View;
using Godot;

namespace Duskbreaker.Ultimates;

/// <summary>
/// Base of the seven ultimate cinematics. The simulation owns the clock (see CineState); a scene only draws the moment it is told to.
/// Everything is staged around the arena centre: the victim at the origin, the attacker coming from -Z.
/// </summary>
public abstract partial class UltimateScene : Node3D
{
    protected FighterView A = null!, V = null!;
    protected Arena Arena = null!;
    protected VfxDirector Vfx = null!;
    protected ScreenFx Screen = null!;
    protected Camera3D Cam = null!;
    protected ParticleField Fx => Vfx.Fx;
    protected Color Tint => A.Element;
    protected float T, Dt;
    private readonly List<(float At, Action Do)> _cues = new(); private int _cue;
    private readonly Dictionary<string, Variant> _sky = new();
    private float _keyEnergy, _shake, _fogDensity, _roll; private Color _fog; private int _side; private Camera3D? _before;
    private readonly RandomNumberGenerator _rng = new() { Seed = 11 };

    public static readonly string[] Scenes = { "SandFalconMeteor", "CrimsonLotusPillar", "GlacialShatterPrison", "BlackMoonSeverance", "AcceleratingThunderPillar", "EmeraldCycloneSpike", "TotalEclipse" };
    public static string PathOf(FighterDef d) => $"res://Scenes/Ultimates/{Scenes[d.Index]}.tscn";

    public void Begin(FighterView attacker, FighterView victim, Arena arena, VfxDirector vfx, ScreenFx screen, int side)
    {
        (A, V, Arena, Vfx, Screen, _side) = (attacker, victim, arena, vfx, screen, side); PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; Cam = GetNode<Camera3D>("Camera"); Cam.Near = .05f; Cam.Far = 320; Cam.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        _before = GetViewport().GetCamera3D(); _keyEnergy = arena.Key.LightEnergy; var env = arena.World.Environment; _fog = env.FogLightColor; _fogDensity = env.FogDensity;
        foreach (var k in new[] { "top", "mid", "horizon", "disc_dir", "disc_color", "disc_size", "is_moon", "stars", "clouds", "cloud_lit", "cloud_dark", "storm", "bolt", "eclipse", "corona", "aurora" }) _sky[k] = arena.Sky.GetShaderParameter(k);
        foreach (var f in new[] { A, V }) { f.Directed = true; f.AuraPower = 0; f.Expression = 0; } A.Act(new PoseKey(0, A.Def.IdlePose, 1)); V.Act(new PoseKey(0, "hunch", 4)); A.Place(new(0, 0, -4), 0); V.Place(default, Mathf.Pi);
        Screen.Letterbox(true); Build(); _cues.Sort((x, y) => x.At.CompareTo(y.At)); Cam.Current = true; Advance(0, 0);
    }

    protected abstract void Build();
    /// <summary>Positions, camera and shader values for time T (seconds).</summary>
    protected abstract void Play();

    public void Advance(float time, float delta)
    {
        T = time; Dt = delta; while (_cue < _cues.Count && _cues[_cue].At <= T) _cues[_cue++].Do(); Play();
        A.Perform(delta, T, A.Where.Y < .02f); V.Perform(delta, T, V.Where.Y < .02f); _shake = Mathf.MoveToward(_shake, 0, delta * 1.9f);
        float s = _shake * _shake * .2f * GraphicsSettings.Motion; if (s > 0) { Cam.HOffset = Mathf.Sin(T * 73) * s; Cam.VOffset = Mathf.Sin(T * 61 + 1) * s; } else Cam.HOffset = Cam.VOffset = 0;
    }

    public void End()
    {
        foreach (var (k, v) in _sky) Arena.Sky.Param(k, v); Arena.Key.LightEnergy = _keyEnergy; var env = Arena.World.Environment; env.FogLightColor = _fog; env.FogDensity = _fogDensity;
        foreach (var f in new[] { A, V }) { f.Directed = false; f.AuraPower = 0; f.Expression = 0; f.Visible = true; f.Toon.Param("frost", 0f); f.Toon.Param("silhouette", 0f); f.Ghosts.Advance(9); }
        Screen.Clear(); if (_before != null && IsInstanceValid(_before)) _before.Current = true; QueueFree();
    }

    // ---------------------------------------------------------------- staging helpers
    protected void At(float time, Action a) => _cues.Add((time, a));
    protected static float U(float t, float a, float b) => Mathf.Clamp((t - a) / (b - a), 0, 1);
    protected float U(float a, float b) => U(T, a, b);
    protected static float Smooth(float u) => u * u * (3 - 2 * u);
    protected static float Out(float u) => 1 - Mathf.Pow(1 - u, 4);
    protected static float In(float u) => u * u * u;
    protected bool In(float a, float b) => T >= a && T < b;
    protected float R(float a, float b) => _rng.RandfRange(a, b);

    protected void Shot(Vector3 pos, Vector3 look, float fov = 45, float roll = 0) { Cam.LookAtFromPosition(pos, look); Cam.Fov = fov; if (roll != 0) Cam.RotateObjectLocal(Vector3.Back, roll); }
    protected static Vector3 Around(Vector3 c, float angle, float r, float h) => c + new Vector3(Mathf.Sin(angle) * r, h, Mathf.Cos(angle) * r);
    protected void Shake(float a) => _shake = Math.Max(_shake, a);
    protected void Say(string clip) => VoiceManager.Say(A.Def.Id, clip, VoiceManager.Priority.Story, _side);
    protected static void Sfx(string bank, float db = 0, float pitch = 1) => SfxManager.Play(bank, db, pitch);

    protected void Sky(string key, Variant to, float u) => Arena.Sky.Param(key, _sky[key].VariantType switch
    {
        Variant.Type.Color => _sky[key].AsColor().Lerp(to.AsColor(), u), Variant.Type.Vector3 => _sky[key].AsVector3().Lerp(to.AsVector3(), u), Variant.Type.Nil => to.AsSingle() * u, _ => Mathf.Lerp(_sky[key].AsSingle(), to.AsSingle(), u),
    });
    protected void Dim(float light, Color fog, float u) { Arena.Key.LightEnergy = Mathf.Lerp(_keyEnergy, light, u); Arena.World.Environment.FogLightColor = _fog.Lerp(fog, u); }

    protected MeshInstance3D Add(Mesh mesh, Material mat, Vector3 at = default, bool shadow = false) { var m = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, Position = at, ExtraCullMargin = 2 }; AddChild(m); return m; }
    protected MeshInstance3D Ground(ShaderMaterial mat, float size, float y = .035f) => Add(new PlaneMesh { Size = Vector2.One * size }, mat, new(0, y, 0));

    /// <summary>One of the scene's GPU particle systems (children in the .tscn), configured and stopped.</summary>
    protected GpuParticles3D Gpu(string node, int amount, float life, ParticleProcessMaterial p, Vector2 size, Color color, bool add = true, bool streak = false, bool oneShot = false)
    {
        var g = GetNode<GpuParticles3D>(node); g.Emitting = false; g.Amount = Math.Max(8, (int)(amount * GraphicsSettings.Density)); g.Lifetime = life; g.OneShot = oneShot; g.Explosiveness = oneShot ? .95f : 0; g.VisibilityAabb = new(new(-25, -5, -25), new(50, 45, 50)); g.LocalCoords = false; g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        p.Color = color; g.ProcessMaterial = p; var tex = new GradientTexture2D { Width = 32, Height = 32, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(.5f, .5f), FillTo = new(.5f, 0), Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, .55f), new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, .4f, 1f } } };
        g.DrawPass1 = new QuadMesh { Size = size, Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = add ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix, BillboardMode = streak ? BaseMaterial3D.BillboardModeEnum.Disabled : BaseMaterial3D.BillboardModeEnum.Particles, CullMode = BaseMaterial3D.CullModeEnum.Disabled, VertexColorUseAsAlbedo = true, AlbedoTexture = tex, AlbedoColor = add ? new Color(1.8f, 1.8f, 1.8f) : Colors.White, DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelAlpha, DistanceFadeMinDistance = .4f, DistanceFadeMaxDistance = 2 } };
        g.TransformAlign = streak ? GpuParticles3D.TransformAlignEnum.ZBillboardYToVelocity : GpuParticles3D.TransformAlignEnum.Disabled; return g;
    }

    protected static PoseKey K(int frame, string pose, float frames, float spinY = 0, float spinX = 0) => new(frame, pose, frames, spinY, spinX);

    /// <summary>A blow on the victim: reaction pose, sparks, sound, shake.</summary>
    protected void Strike(string pose, Vector3 at, float weight, string sound, Vector3 dir)
    {
        V.Act(K(0, pose, 3), K(10, "hunch", 14)); V.Expression = 1; Fx.Star(at, .8f + weight, new(1, .93f, .75f), .14f); Fx.Sparks(at, (int)(10 + 14 * weight), Tint, 9 + 5 * weight, dir); Fx.Ring(at, 1.4f + weight, Tint, .2f); Sfx(sound, -2 + weight, .95f + .1f * weight); Shake(.25f + .4f * weight); V.Toon.Param("flash", .6f);
    }

    /// <summary>The finishing blow every ultimate ends on.</summary>
    protected void Finale(Vector3 at, float size, Color c, bool invert = false)
    {
        Screen.Impact(.1f, invert, c.Lerp(Colors.White, .75f)); Screen.Flash(c.Lerp(Colors.White, .6f), .95f, 2.2f); Shake(1); Vfx.Crack(at with { Y = 0 }, size, c, 1.6f, 12); Vfx.Shock(at with { Y = .08f }, size * 2.2f, c, .8f); Vfx.Shock(at with { Y = .3f }, size * 1.4f, Colors.White, .5f); Vfx.Flash(at + Vector3.Up, c, 12); Vfx.Rubble(at with { Y = .2f }, 20, 11); Fx.Sparks(at + Vector3.Up, 70, c, 18, Vector3.Up * .5f, 1.1f, .07f); Sfx("ko_impact", 3); Sfx("hit_finisher", 2, .8f);
    }
}
