using System.Collections.Generic;
using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.Settings;
using Duskbreaker.Vfx;
using Godot;

namespace Duskbreaker.Ultimates;

/// <summary>Zane: the staff plants a rune, the sky boils over, bolts fall faster and faster, and the last one is a pillar from sky to earth.</summary>
[GlobalClass]
public partial class AcceleratingThunderPillar : UltimateScene
{
    private const float Pillar = 5.65f;
    private readonly List<(float At, MeshInstance3D Node, ShaderMaterial Mat, Vector3 To)> _bolts = new(); private readonly List<ShaderMaterial> _cage = new();
    private ShaderMaterial _rune = null!, _small = null!, _column = null!, _core = null!; private MeshInstance3D _outer = null!, _inner = null!; private GpuParticles3D _static = null!, _surge = null!;

    protected override void Build()
    {
        _rune = Res.Mat("Ultimates/rune_circle", ("tint", Tint), ("sides", 5f), ("progress", 0f), ("spin", .6f)); Ground(_rune, 9); _small = Res.Mat("Ultimates/rune_circle", ("tint", Tint), ("sides", 3f), ("progress", 0f), ("spin", -1.2f)); Ground(_small, 2.8f).Position = new(0, .04f, -4.6f);
        float t = 1.95f, gap = .5f; int n = 0;
        while (t < 5.0f)
        {
            float a = n * 2.4f, far = Mathf.Lerp(4.2f, .25f, U(t, 1.95f, 3.9f)); var to = new Vector3(Mathf.Sin(a) * far, 0, Mathf.Cos(a) * far); var m = Res.Mat("Ultimates/lightning_bolt", ("tint", Tint), ("width", 1.1f + n * .05f), ("reveal", 0f), ("fade", 0f));
            var b = Add(EffectMeshes.Bolt(new(to.X * .3f + R(-3, 3), 19, to.Z * .3f + R(-3, 3)), to, 200 + n, 6), m); b.Visible = false; _bolts.Add((t, b, m, to)); t += gap; gap = Mathf.Max(.07f, gap * .84f); n++;
        }
        foreach (var (at, node, _, to) in _bolts)
        {
            bool hit = to.Length() < 1.6f;
            At(at, () =>
            {
                node.Visible = true; Sfx("lightning", hit ? 0 : -2, R(.85f, 1.25f)); Vfx.Flash(to + Vector3.Up, Tint, 9); Screen.Flash(new Color(1, .85f, .95f), .16f, 7); Shake(hit ? .5f : .3f); Vfx.Crack(to, hit ? 2 : 2.8f, Tint, 1.5f, 6); Fx.Sparks(to + Vector3.Up * .1f, 16, new(1, .85f, .95f), 10, Vector3.Up, .4f);
                if (hit) { V.Act(K(0, R(0, 1) < .5f ? "hitA" : "hitG", 2), K(5, "gbrk", 10)); V.Expression = 1; V.Toon.Param("flash", .8f); }
            });
        }
        _column = Res.Mat("Ultimates/plasma_pillar", ("tint", Tint), ("power", 0f), ("speed", 6f), ("streak", 2.5f)); _outer = Add(EffectMeshes.Lathe("thunderOuter", v => 2.6f + .25f * Mathf.Sin(v * 14) + 2.4f * v * v, 26), _column);
        _core = Res.Mat("Ultimates/plasma_pillar", ("tint", new Color(1, .8f, .95f)), ("core", Colors.White), ("power", 0f), ("speed", 9f), ("streak", 2f)); _inner = Add(EffectMeshes.Lathe("thunderInner", v => 1.4f + .1f * Mathf.Sin(v * 20), 26), _core);
        for (int i = 0; i < 5; i++) { float a = i / 5f * Mathf.Tau; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var m = Res.Mat("Ultimates/lightning_bolt", ("tint", Tint), ("width", 1.5f), ("reveal", 0f), ("fade", 0f)); Add(EffectMeshes.Bolt(d * 4.5f + Vector3.Up * 24, d * 2.4f, 500 + i, 7, 1.2f), m); _cage.Add(m); }
        _static = Gpu("Static", 260, .7f, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up, EmissionRingHeight = .1f, EmissionRingRadius = 4.5f, EmissionRingInnerRadius = .4f, Direction = Vector3.Up, Spread = 20, InitialVelocityMin = 2, InitialVelocityMax = 7, Gravity = Vector3.Zero, TurbulenceEnabled = true, TurbulenceNoiseStrength = 5, ScaleMin = .4f, ScaleMax = 1.2f }, new(.03f, .2f), new Color(1, .6f, .82f), true, true);
        _surge = Gpu("Surge", 900, 1, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up, EmissionRingHeight = .5f, EmissionRingRadius = 2.6f, EmissionRingInnerRadius = 1, Direction = Vector3.Up, Spread = 60, InitialVelocityMin = 8, InitialVelocityMax = 24, Gravity = new(0, -8, 0), ScaleMin = .4f, ScaleMax = 1.6f }, new(.05f, .4f), new Color(1, .7f, .88f), true, true);

        At(.02f, () => { A.Act(K(0, "slU0", 12, 1), K(34, "slU1", 8, -1), K(54, "hold", 5)); A.Expression = 2; Sfx("whoosh_heavy", 0, 1.1f); Sfx("ult_charge", -1, 1.1f); }); At(.4f, () => { Say("ult_start"); Sfx("whoosh_heavy", -1, .9f); });
        At(.95f, () => { Sfx("wall_splat", 1, .9f); Sfx("lightning", 0, .8f); Shake(.6f); Vfx.Crack(new(0, 0, -4.6f), 3, Tint, 1.6f, 8); Vfx.Shock(new(0, .08f, -4.6f), 7, Tint); _static.Emitting = true; A.AuraPower = .8f; }); At(1.5f, () => Sfx("eclipse_void", -3, .6f));
        At(5.02f, () => { A.Act(K(0, "raise", 8)); Say("ult_finish"); Sfx("ult_charge", 1, 1.4f); V.Act(K(0, "gbrk", 10)); }); At(Pillar - .12f, () => A.Act(K(0, "power", 5)));
        At(Pillar, () => { Finale(default, 12, Tint); _surge.Emitting = true; _static.Emitting = false; Sfx("lightning", 5, .55f); Sfx("awaken", 2, .8f); V.Act(K(0, "jug", 5)); Fx.Smoke(Vector3.Up * .3f, 24, new(.3f, .22f, .3f, .6f), 12, 1.2f, 1.4f); });
        At(Pillar + .12f, () => Sfx("lightning", 4, .8f)); At(Pillar + .4f, () => Sfx("lightning", 2, .7f)); At(6.7f, () => { _surge.Emitting = false; V.Act(K(0, "down", 8)); A.Act(K(0, "winS", 16)); A.Expression = 0; A.AuraPower = 0; });
    }

    protected override void Play()
    {
        float storm = Smooth(U(.8f, 1.9f)) * (1 - Smooth(U(6.9f, 7.6f))), flick = 0; foreach (var (at, _, _, _) in _bolts) if (T >= at) flick = Mathf.Max(flick, 1 - (T - at) * 7);
        float on = U(Pillar, Pillar + .12f) * (1 - Smooth(U(6.45f, 6.85f))); flick = Mathf.Max(0, Mathf.Max(flick, on * (.7f + .3f * Mathf.Sin(T * 60)))) * (GraphicsSettings.Calm ? .3f : 1);
        Sky("top", new Color("080612"), storm); Sky("mid", new Color("2a1c3a"), storm); Sky("horizon", new Color("6a4468"), storm); Sky("storm", 1f, storm); Sky("clouds", 1.5f, storm); Sky("stars", 0f, storm); Arena.Sky.Param("bolt", flick * storm); Dim(.4f, new Color("3a2a48"), storm); Arena.Key.LightEnergy += flick * .9f;
        _rune.Param("progress", Out(U(1.2f, 2.2f))); _rune.Param("fade", 1 - U(6.6f, 7.2f)); _small.Param("progress", Out(U(.95f, 1.4f))); _small.Param("fade", 1 - U(6.6f, 7.2f));
        foreach (var (at, n, m, _) in _bolts) { if (!n.Visible) continue; m.Param("reveal", U(T, at, at + .05f) * 1.2f); float f = 1 - U(T, at + .08f, at + .34f); m.Param("fade", f); if (f <= 0) n.Visible = false; }
        _column.Param("power", on); _core.Param("power", on); _column.Param("rise", 1.1f); _core.Param("rise", 1.1f); _outer.Visible = _inner.Visible = on > .01f; _outer.RotateY(Dt * 7); foreach (var m in _cage) { m.Param("reveal", on > 0 ? 1.2f : 0f); m.Param("fade", on); }
        if (on > .5f) { Shake(.7f); Vfx.Flash(Vector3.Up * 2, Tint, 11); }
        A.Place(new(0, 0, -4.6f), T > 6.75f ? Mathf.Pi - .4f : 0); V.Place(new(0, T > Pillar && T < 6.7f ? 1.3f + .06f * Mathf.Sin(T * 30) : 0, 0), Mathf.Pi);
        if (T < .95f) { float u = Smooth(U(0, .95f)); Shot(new(-1.9f + .5f * u, .8f, -2.2f), new(0, 1.25f, -4.6f), 46, -.1f); }
        else if (T < 1.95f) { float u = Smooth(U(1.05f, 1.95f)); Shot(new Vector3(1.4f, .35f, -6.4f), new Vector3(0, 1, -4).Lerp(new(0, 8, 4), u), 58); }
        else if (T < 3.9f) { float u = U(1.95f, 3.9f); Shot(Around(default, 2.5f - u * .7f, 9 - 2.2f * u, 1.1f + .9f * u), new(0, 2.1f - .6f * u, 0), 56); }
        else if (T < 5.02f) { float u = U(3.9f, 5.02f); Shot(Around(default, .7f + u * .5f, 4.2f - .7f * u, .7f), new(0, 1.2f, 0), 48, .1f); }
        else if (T < Pillar - .05f) { float u = Smooth(U(5.02f, Pillar)); Shot(new(.8f, .75f, -3 - .1f * u), new(0, 1.55f + .35f * u, -4.6f), 42); }
        else if (T < 6.75f) { float u = U(Pillar, 6.75f); Shot(new(-11 - 2 * u, .8f + u, 7 + u), new(0, 5.5f, 0), 68); }
        else { float u = Smooth(U(6.75f, 7.66f)); Shot(new(-1.3f, 1.15f, -6.3f - .2f * u), new(.15f, 1.3f, -4.2f), 44); }
    }
}
