using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.Vfx;
using Godot;

namespace Duskbreaker.Ultimates;

/// <summary>Kael: a sandstorm lifts the foe while a falcon of burning sand takes shape above and dives like a meteor.</summary>
[GlobalClass]
public partial class SandFalconMeteor : UltimateScene
{
    private MeshInstance3D _falcon = null!, _outer = null!, _inner = null!; private ShaderMaterial _bird = null!, _wall = null!, _core = null!; private GpuParticles3D _grains = null!, _dust = null!, _burst = null!;
    private static readonly Vector3 Perch = new(3.5f, 13, -15);

    protected override void Build()
    {
        _wall = Res.Mat("Ultimates/sand_vortex", ("power", 0f), ("speed", 1.4f)); _outer = Add(EffectMeshes.Lathe("sandOuter", v => 1.5f + 3.2f * v * v + .5f * Mathf.Sin(v * 9), 9), _wall); _core = Res.Mat("Ultimates/sand_vortex", ("power", 0f), ("speed", 2.6f), ("lit", new Color(1, .82f, .45f))); _inner = Add(EffectMeshes.Lathe("sandInner", v => .8f + 1.7f * v, 7), _core);
        _bird = Res.Mat("Ultimates/spirit_form", ("tint", Tint), ("dark", new Color(.5f, .22f, .04f)), ("grain", 1f), ("dissolve", 1f)); _falcon = Add(EffectMeshes.Falcon, _bird, Perch); _falcon.Scale = Vector3.One * 4.2f;
        _grains = Gpu("Grains", 1400, 1.8f, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up, EmissionRingHeight = .4f, EmissionRingRadius = 2.6f, EmissionRingInnerRadius = 1, Direction = Vector3.Up, Spread = 12, InitialVelocityMin = 3, InitialVelocityMax = 7, Gravity = Vector3.Zero, TangentialAccelMin = 22, TangentialAccelMax = 38, RadialAccelMin = -14, RadialAccelMax = -4, ScaleMin = .5f, ScaleMax = 1.5f }, new(.035f, .16f), new Color(1, .74f, .36f, .9f), true, true);
        _dust = Gpu("Dust", 90, 2.2f, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up, EmissionRingHeight = .2f, EmissionRingRadius = 4, EmissionRingInnerRadius = 1.5f, Direction = Vector3.Up, Spread = 35, InitialVelocityMin = .6f, InitialVelocityMax = 2, Gravity = Vector3.Zero, TangentialAccelMin = 4, TangentialAccelMax = 8, ScaleMin = .7f, ScaleMax = 1.6f }, Vector2.One * 2.2f, new Color(.62f, .42f, .22f, .22f), false);
        _burst = Gpu("Burst", 900, 1.6f, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = .8f, Direction = Vector3.Up, Spread = 88, InitialVelocityMin = 8, InitialVelocityMax = 26, Gravity = new(0, -12, 0), DampingMin = 4, DampingMax = 9, ScaleMin = .6f, ScaleMax = 2 }, new(.05f, .24f), Tint, true, true, true);

        At(.02f, () => { A.Act(K(0, "charge", 8), K(22, "seal1", 5), K(32, "seal3", 5), K(44, "raise", 9)); A.Expression = 2; A.AuraPower = 1; Sfx("ult_charge"); }); At(.35f, () => Say("ult_start"));
        At(1.25f, () => { _grains.Emitting = _dust.Emitting = true; Sfx("sand", 2, .7f); Sfx("wind_cyclone", 0, .7f); Vfx.Shock(new(0, .08f, 0), 9, Tint); V.Act(K(0, "jug", 12)); V.Expression = 1; }); At(2.1f, () => Sfx("sand", 0, .9f)); At(2.7f, () => Sfx("sand", -1, 1.1f));
        At(3.15f, () => { Sfx("eclipse_void", -4, 1.5f); Sfx("awaken", -2, 1.2f); A.Act(K(0, "raise", 6)); }); At(4.3f, () => { Say("ult_finish"); Sfx("wind_cyclone", 1, 1.4f); });
        At(4.75f, () => { _falcon.Mesh = EffectMeshes.FalconDive; Sfx("fire", 1, .7f); Sfx("whoosh_heavy", 3, .6f); Screen.Lines(1, new Color(1, .88f, .6f)); A.Act(K(0, "thrust", 6)); });
        At(5.8f, () => { Screen.Lines(0); Finale(default, 11, Tint); _burst.Emitting = true; _grains.Emitting = false; Sfx("sand", 3, .6f); Sfx("wall_splat", 2, .7f); V.Act(K(0, "blown", 5), K(40, "down", 12)); Fx.Smoke(Vector3.Up, 40, new(.72f, .5f, .28f, .75f), 12, 1.3f, 1.5f, 3); });
        At(6.25f, () => { A.Act(K(0, "land", 4), K(22, "winUp", 16)); A.Expression = 0; Vfx.Shock(new(2.6f, .08f, -5.2f), 4, Tint); });
    }

    protected override void Play()
    {
        float storm = Smooth(U(.4f, 2)) * (1 - Smooth(U(6.4f, 7.4f))); Sky("top", new Color("3a2210"), storm); Sky("mid", new Color("8a4e1e"), storm); Sky("horizon", new Color("d88a3a"), storm); Sky("cloud_lit", new Color("ffb860"), storm); Sky("cloud_dark", new Color("4a2810"), storm); Sky("clouds", 1.5f, storm); Dim(.85f, new Color("a8672c"), storm);
        float spin = U(1.25f, 2), gone = U(5.8f, 6.3f); _wall.Param("power", spin * (1 - gone) * .9f); _core.Param("power", U(1.5f, 2.3f) * (1 - gone)); _outer.Scale = Vector3.One * (.5f + .5f * Out(spin) + gone * 1.5f); _inner.Scale = _outer.Scale;
        float lift = Smooth(U(1.4f, 3)); var held = new Vector3(Mathf.Sin(T * 5) * .25f * lift, 2.6f * lift + Mathf.Sin(T * 3) * .12f * lift, Mathf.Cos(T * 5) * .25f * lift);
        if (T < 5.8f) V.Place(held, Mathf.Pi + (T > 1.4f ? (T - 1.4f) * 3.4f : 0)); else { float u = U(5.8f, 6.5f); V.Place(new Vector3(0, 2.6f * (1 - u) * (1 - u), 1.6f * u), Mathf.Pi); }
        // the falcon gathers out of drifting sand, beats its wings, then folds them
        float form = U(3.0f, 4.1f), dive = In(U(4.75f, 5.8f)); float flap = Mathf.Sin(T * 8) * (1 - dive); _falcon.Visible = T is > 3 and < 5.82f; _bird.Param("dissolve", 1.02f - form * 1.02f); _bird.Param("power", 1.1f + dive * 1.2f); var from = Perch + new Vector3(0, flap * .4f, 0); var to = held with { Y = .8f }; var p = from.Lerp(to, dive); _falcon.Position = p;
        if (_falcon.Visible) { var dir = T < 4.6f ? new Vector3(-.15f, -.12f, 1) : to - from; _falcon.LookAt(p - dir.Normalized(), Vector3.Up); _falcon.Scale = new Vector3(1, 1 + flap * .45f, 1) * Mathf.Lerp(4.2f, 2.6f, dive); if (T < 4.7f) Fx.Inhale(p, 5, Tint, 6, .5f, .08f); else { Fx.Glow(p, 2.2f, Tint, .25f, -3); Fx.Sparks(p, 9, new(1, .8f, .4f), 4, -dir.Normalized() * 2, .5f, .07f, 2); } }
        if (T < 6.25f) A.Place(new(0, 0, -5.4f), 0); else A.Place(new(2.6f, 0, -5.2f), 2.5f);
        if (T < 1.25f) { float u = Smooth(U(0, 1.25f)); Shot(new(1.15f - .5f * u, .9f + .35f * u, -5.4f + 1.75f - .25f * u), new(0, 1.35f, -5.4f), 40, .08f); }
        else if (T < 3) { float u = U(1.25f, 3); Shot(Around(default, 2.6f + u * 1.5f, 8.5f - 1.8f * u, .8f + 2.4f * u), new(0, 1.4f + 1.4f * u, 0), 52); }
        else if (T < 4.75f) { float u = Smooth(U(3, 4.75f)); Shot(new Vector3(-2.2f, 1, 5.6f).Lerp(new(.6f, 6.6f, -5.2f), u), new Vector3(2, 8, -9).Lerp(Perch, Mathf.Min(1, u * 1.6f)), 56 - 12 * u, -.06f); }
        else if (T < 5.45f) { var d = (held - Perch).Normalized(); Shot(p - d * 7.5f + Vector3.Up * 2.6f + Vector3.Right * .6f, p + d * 8, 68); }
        else if (T < 6.25f) { float u = U(5.45f, 6.25f); Shot(new(7.5f + u * 2, 1.1f + u * 1.4f, 4.5f + u), new(0, 2 - u, 0), 58); }
        else { float u = Smooth(U(6.25f, 7.5f)); Shot(new(4.1f + .3f * u, 1.25f, -7.6f - .4f * u), new(1.2f, 1.25f, -2.5f), 42); }
    }
}
