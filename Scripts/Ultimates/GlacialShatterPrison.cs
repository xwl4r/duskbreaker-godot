using System.Collections.Generic;
using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.Vfx;
using Godot;

namespace Duskbreaker.Ultimates;

/// <summary>Torin: frost fissures race to the foe, prisms close around them, and one punch after a slow walk turns the prison into shards.</summary>
[GlobalClass]
public partial class GlacialShatterPrison : UltimateScene
{
    private sealed class Piece { public required MeshInstance3D Node; public Vector3 Vel, Spin, Pos; public float Scale; }
    private readonly List<Piece> _shards = new(); private ShaderMaterial _fissure = null!, _ice = null!, _shardMat = null!; private MeshInstance3D _prison = null!; private GpuParticles3D _frost = null!, _splinters = null!;
    private const float Hit = 5.75f; private bool _broken;

    protected override void Build()
    {
        _fissure = Res.Mat("Ultimates/frost_fissure", ("progress", 0f)); Ground(_fissure, 19); _ice = Res.Mat("Ultimates/ice_crystal", ("grow", 0f), ("crack", 0f)); _prison = Add(EffectMeshes.IcePrison, _ice); _prison.Visible = false; _shardMat = Res.Mat("Ultimates/ice_crystal", ("crack", .35f), ("clear", .7f));
        for (int i = 0; i < 54; i++)
        {
            float a = i * 2.4f, h = R(.2f, 3.6f); var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var n = Add(EffectMeshes.IceShard(i % 8), _shardMat); n.Visible = false; float s = R(.28f, .85f);
            _shards.Add(new Piece { Node = n, Pos = d * R(.5f, 1.2f) + Vector3.Up * h, Vel = d * R(2, 8) + new Vector3(0, R(1.5f, 8), R(3, 11)), Spin = new(R(-7, 7), R(-7, 7), R(-7, 7)), Scale = s });
        }
        _frost = Gpu("Frost", 420, 3.2f, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new(8, 3.5f, 8), EmissionShapeOffset = new(0, 3.5f, 0), Gravity = new(.3f, -.5f, .2f), InitialVelocityMin = .1f, InitialVelocityMax = .7f, Spread = 180, TurbulenceEnabled = true, TurbulenceNoiseStrength = .9f, ScaleMin = .4f, ScaleMax = 1.5f }, Vector2.One * .055f, new Color(.8f, .95f, 1, .9f));
        _splinters = Gpu("Splinters", 800, 1.7f, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new(.9f, 1.8f, .9f), EmissionShapeOffset = new(0, 1.8f, 0), Direction = new(0, .35f, 1), Spread = 75, InitialVelocityMin = 5, InitialVelocityMax = 19, Gravity = new(0, -9, 0), DampingMin = 2, DampingMax = 5, ScaleMin = .4f, ScaleMax = 1.6f }, new(.035f, .2f), new Color(.75f, .95f, 1), true, true, true);

        At(.02f, () => { A.Act(K(0, "wHam", 12), K(46, "pound", 6)); A.Expression = 2; Sfx("ult_charge", 0, .85f); }); At(.25f, () => Say("ult_start"));
        At(.82f, () => { Sfx("ice_crystal_shatter", 1, .7f); Sfx("wall_splat", 1, .8f); Shake(.7f); Vfx.Crack(new(0, 0, -5.2f), 3.4f, Tint, 1.5f, 9); Vfx.Shock(new(0, .08f, -5.2f), 6, Tint); Fx.Shards(new(0, .3f, -5), 24, Tint, 8, Vector3.Up); _frost.Emitting = true; });
        At(1.55f, () => { _prison.Visible = true; Sfx("ice_crystal_shatter", 0, 1.15f); V.Act(K(0, "faceA", 5), K(16, "gut", 18)); V.Expression = 1; }); At(1.85f, () => Sfx("ice_crystal_shatter", 0, .95f)); At(2.2f, () => { Sfx("ice_crystal_shatter", 1, .75f); Shake(.4f); Fx.Smoke(new(0, .4f, 0), 18, new(.85f, .95f, 1, .5f), 5, .8f, 1.1f); });
        At(2.5f, () => { A.Act(K(0, "hunch", 20)); A.Expression = 0; });
        float[] steps = { 2.95f, 3.5f, 4.05f, 4.6f };
        for (int i = 0; i < steps.Length; i++)
        {
            int k = i; At(steps[i], () => { Sfx("wall_splat", -3, .62f + k * .03f); Sfx("jump_land", 0, .6f); Shake(.38f + k * .07f); var foot = A.Where + new Vector3(k % 2 == 0 ? .16f : -.16f, 0, .25f); Vfx.Crack(foot, 1.5f, Tint, 1.2f, 6); Fx.Shards(foot, 8, Tint, 3.5f, Vector3.Up, .07f); Fx.Smoke(foot, 5, new(.85f, .95f, 1, .45f), 2, .35f, .7f); });
        }
        At(4.75f, () => { A.Act(K(0, "wHookR", 26)); A.Expression = 2; A.AuraPower = 1; Sfx("ult_charge", -3, 1.25f); }); At(4.95f, () => Say("ult_finish"));
        At(Hit - .07f, () => { A.Act(K(0, "hookR", 4)); Sfx("whoosh_heavy", 3, .7f); });
        At(Hit, () => { _broken = true; _prison.Visible = false; foreach (var p in _shards) p.Node.Visible = true; _splinters.Emitting = true; Finale(new(0, 1.2f, 0), 8.5f, Tint); Sfx("ice_crystal_shatter", 4, .7f); V.Act(K(0, "blown", 5), K(50, "down", 10)); Fx.Shards(new(0, 1.6f, 0), 60, new(.8f, .97f, 1), 14, new(0, .2f, .8f), .16f, 1.5f); Fx.Smoke(new(0, 1.2f, 0), 26, new(.88f, .97f, 1, .55f), 9, 1.1f, 1.4f); });
        At(Hit + .08f, () => Sfx("ice_crystal_shatter", 3, 1.1f)); At(6.2f, () => Sfx("ice_crystal_shatter", -5, 1.4f)); At(6.9f, () => { A.Act(K(0, "idleB", 20)); A.AuraPower = 0; A.Expression = 0; });
    }

    protected override void Play()
    {
        float cold = Smooth(U(.5f, 1.8f)) * (1 - Smooth(U(7.6f, 8.3f))); Sky("top", new Color("06182e"), cold); Sky("mid", new Color("174a72"), cold); Sky("horizon", new Color("6fb4d8"), cold); Sky("cloud_lit", new Color("9fd0ea"), cold); Sky("cloud_dark", new Color("123450"), cold); Sky("aurora", 1.6f, cold); Sky("stars", .8f, cold); Dim(.7f, new Color("4a86a8"), cold);
        _fissure.Param("progress", Out(U(.82f, 2)) * 1.05f); _fissure.Param("fade", 1 - Smooth(U(7.3f, 8.2f))); _ice.Param("grow", Out(U(1.55f, 2.35f)) * 1.08f); _ice.Param("crack", In(U(Hit - .12f, Hit + .05f)) * .9f + .1f * U(2.95f, 4.7f)); V.Toon.Param("frost", U(1.9f, 2.6f) * (1 - U(Hit + .8f, Hit + 1.6f)) * .85f);
        float walk = U(2.6f, 4.72f), z = -5.2f + 3.75f * walk; A.Place(new(0, 0, z), 0); A.WalkPhase = T is > 2.6f and < 4.72f ? walk * Mathf.Pi * 4 : null;
        if (!_broken) V.Place(new(0, .12f * U(1.8f, 2.5f), 0), Mathf.Pi); else { float u = U(Hit, Hit + 1.1f); V.Place(new(0, 1.9f * Mathf.Sin(Mathf.Min(1, u * 1.08f) * Mathf.Pi), 5.2f * Out(u)), Mathf.Pi); }
        if (_broken)
        {
            float d = Dt * (T < Hit + .95f ? .42f : 1); // the burst hangs in slow motion
            foreach (var p in _shards) { p.Vel.Y -= 7.5f * d; p.Pos += p.Vel * d; if (p.Pos.Y < .12f) { p.Pos.Y = .12f; p.Vel = new(p.Vel.X * .55f, Mathf.Abs(p.Vel.Y) * .3f, p.Vel.Z * .55f); p.Spin *= .5f; } p.Node.Rotation += p.Spin * d; p.Node.Position = p.Pos; p.Node.Scale = Vector3.One * Mathf.Max(.01f, p.Scale * (1 - Smooth(U(7.5f, 8.2f)))); }
        }
        if (T < .85f) { float u = Smooth(U(0, .85f)); Shot(new(1.5f, 1.9f - .9f * u, -2.6f), new(0, 1.2f - .5f * u, -5), 46, .1f); }
        else if (T < 1.55f) { float u = U(.85f, 1.55f); Shot(new(.9f, .28f, -4.2f + 2.4f * u), new(0, .35f + .5f * u, 2), 62); }
        else if (T < 2.6f) { float u = Smooth(U(1.55f, 2.6f)); Shot(Around(default, 2.4f - u * 1.5f, 6.4f - .8f * u, .7f + 1.6f * u), new(0, 1.7f, 0), 48); }
        else if (T < 3.7f) { float u = U(2.6f, 3.7f); Shot(new(.75f, .22f, z - 1.5f + .2f * u), new(-.1f, .95f, z + 3), 54); }
        else if (T < 4.75f) { float u = U(3.7f, 4.75f); Shot(new(-1.5f, 1.45f, z + 2.1f - .3f * u), new(.2f, 1.45f, z), 36, -.05f); }
        else if (T < Hit - .02f) { float u = Smooth(U(4.75f, Hit)); var fist = A.Bone(8).Origin; Shot(fist + new Vector3(-.75f + .3f * u, .12f, .85f - .25f * u), fist + new Vector3(.1f, 0, 0), 46 - 10 * u, .12f * u); Fx.Inhale(fist, 1, Tint, .9f, .25f, .02f); }
        else if (T < 6.75f) { float u = U(Hit, 6.75f); Shot(new(4.6f + u, .55f + .4f * u, 6.6f + 1.4f * u), new(0, 1.5f, .6f), 54, -.08f); }
        else { float u = Smooth(U(6.75f, 8.3f)); Shot(new(1.9f, .75f + .25f * u, 1.7f + .5f * u), new(0, 1.35f, -1.45f), 42); }
    }
}
