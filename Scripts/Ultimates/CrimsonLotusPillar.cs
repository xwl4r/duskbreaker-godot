using System.Collections.Generic;
using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.Vfx;
using Duskbreaker.View;
using Godot;

namespace Duskbreaker.Ultimates;

/// <summary>Kaya: a ring of kicks around the foe, an ember rune underfoot, a lotus of fire that opens, and the pillar that erupts from its heart.</summary>
[GlobalClass]
public partial class CrimsonLotusPillar : UltimateScene
{
    private static readonly string[] Kicks = { "kickR", "spinK", "kickL", "axeR", "spinKL", "kneeR", "flipK" };
    private const float First = 1.15f, Gap = .33f;
    private readonly List<(MeshInstance3D Node, ShaderMaterial Mat, float Angle, int Layer, float Delay)> _petals = new();
    private ShaderMaterial _rune = null!, _pillar = null!, _core = null!; private MeshInstance3D _column = null!, _heart = null!; private GpuParticles3D _embers = null!, _blaze = null!;

    private static ArrayMesh Petal(int layer)
    {
        float len = 2.1f - layer * .42f, wide = .95f - layer * .16f; var f = new MeshForge();
        // cupped blade: narrow root, wide shoulder, pointed lip that curls out
        f.Sheet(10, 16, (u, v) => { float x = (u - .5f) * 2, w = wide * Mathf.Pow(Mathf.Sin(Mathf.Pi * Mathf.Pow(v, .72f) * .97f + .03f), .8f); return new(x * w, len * (v - .12f * v * v), -.34f * (1 - x * x) * Mathf.Sin(v * 2.6f) + .55f * v * v * v); }, (_, _) => Colors.White); return f.Build();
    }

    protected override void Build()
    {
        _rune = Res.Mat("Ultimates/rune_circle", ("tint", Tint), ("sides", 6f), ("progress", 0f), ("fade", 0f)); Ground(_rune, 7.5f);
        for (int layer = 0; layer < 3; layer++) { int n = 10 - layer * 2; var mesh = Petal(layer); for (int i = 0; i < n; i++) { var m = Res.Mat("Ultimates/lotus_petal", ("burn", 1f)); var p = Add(mesh, m); p.Visible = false; _petals.Add((p, m, (i + layer * .5f) / n * Mathf.Tau, layer, (2 - layer) * .12f + i % 2 * .06f)); } }
        _pillar = Res.Mat("Ultimates/plasma_pillar", ("tint", Tint), ("power", 0f), ("speed", 3f)); _column = Add(EffectMeshes.Lathe("firePillar", v => 1.9f + .5f * Mathf.Sin(v * 5) + v * v * 1.4f, 22), _pillar); _core = Res.Mat("Ultimates/plasma_pillar", ("tint", new Color(1, .75f, .3f)), ("core", Colors.White), ("power", 0f), ("speed", 4.5f)); _heart = Add(EffectMeshes.Lathe("fireHeart", v => .9f + .2f * Mathf.Sin(v * 8), 22), _core);
        _embers = Gpu("Embers", 320, 2.4f, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up, EmissionRingHeight = .2f, EmissionRingRadius = 5, EmissionRingInnerRadius = .5f, Direction = Vector3.Up, Spread = 25, InitialVelocityMin = 1, InitialVelocityMax = 4, Gravity = new(0, 1.2f, 0), TurbulenceEnabled = true, TurbulenceNoiseStrength = 2, TurbulenceNoiseScale = 2, ScaleMin = .4f, ScaleMax = 1.4f }, Vector2.One * .09f, new Color(1, .5f, .16f));
        _blaze = Gpu("Blaze", 700, 1.2f, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up, EmissionRingHeight = .4f, EmissionRingRadius = 2, EmissionRingInnerRadius = .3f, Direction = Vector3.Up, Spread = 16, InitialVelocityMin = 12, InitialVelocityMax = 26, Gravity = new(0, 4, 0), ScaleMin = .5f, ScaleMax = 1.8f }, new(.08f, .5f), new Color(1, .45f, .12f), true, true);

        At(.02f, () => { A.Act(K(0, "idleF", 4), K(14, "wKickR", 6), K(22, "spinK", 10, 1), K(40, "idleF", 10)); A.Expression = 2; A.AuraPower = .9f; Sfx("ult_charge", -1, 1.1f); Sfx("fire", 0, 1.1f); }); At(.3f, () => Say("ult_start")); At(.4f, () => _embers.Emitting = true);
        for (int i = 0; i < Kicks.Length; i++)
        {
            int k = i; float t = First + i * Gap; At(t - .1f, () => { A.Act(K(0, Kicks[k], 5, k % 3 == 1 ? 1 : 0)); A.Ghosts.Snap(8, Tint); Sfx("whoosh_heavy", -6, 1 + k * .05f); });
            At(t, () => { var at = V.Chest; var d = (at - A.Chest).Normalized(); Strike(k % 2 == 0 ? "hitA" : "hitC", at, .3f + k * .1f, "hit_kick", d); Sfx("fire", -4, 1 + k * .06f); Fx.Smoke(at, 5, new(1, .4f, .1f, .6f), 4, .5f, .35f); for (int j = 0; j < 5; j++) Fx.Add(new() { Pos = at, Vel = d * R(2, 7) + Fx.Dir() * 3, Color = new(1, R(.3f, .7f), .1f), Size = R(.3f, .7f), Life = .3f, Drag = 3, Shape = Sprite.Stroke, Rot = R(0, 6) }); });
        }
        At(3.55f, () => { A.SmearNow(HitboxSocket.RightFoot, false); A.Act(K(0, "tuck", 8, 0, -1), K(24, "land", 5), K(38, "seal1", 6), K(50, "seal3", 5), K(60, "stomp", 8)); Sfx("ninja_move"); V.Act(K(0, "gbrk", 10)); });
        At(4.55f, () => { Sfx("awaken", -1, 1.1f); Sfx("fire", 0, .8f); Vfx.Shock(new(0, .08f, 0), 8, Tint); Shake(.4f); }); At(5.7f, () => Say("ult_finish")); At(5.75f, () => { A.Act(K(0, "clap", 5)); Sfx("ui_gong", 0, 1.3f); });
        At(6.15f, () => { Finale(default, 10, Tint); _blaze.Emitting = true; Sfx("fire", 3, .6f); Sfx("fire", 2, .9f); V.Act(K(0, "blown", 5)); Fx.Smoke(Vector3.Up, 26, new(.3f, .1f, .06f, .7f), 9, 1.2f, 1.6f, 4); }); At(7.1f, () => { _blaze.Emitting = false; A.Act(K(0, "win", 16)); A.Expression = 0; V.Act(K(0, "down", 8)); });
    }

    protected override void Play()
    {
        float dusk = Smooth(U(.3f, 1.6f)) * (1 - Smooth(U(7.2f, 7.9f))); Sky("top", new Color("1c0608"), dusk); Sky("mid", new Color("5c1210"), dusk); Sky("horizon", new Color("d0501e"), dusk); Sky("cloud_lit", new Color("ff7a3a"), dusk); Sky("cloud_dark", new Color("3a0c10"), dusk); Sky("clouds", 1, dusk); Dim(.6f, new Color("7a2a18"), dusk);
        // the kick dance: a new angle around the foe for every blow
        if (T < First - .12f) A.Place(new(0, 0, -4 + 2.2f * In(U(.8f, First - .12f))), 0);
        else if (T < 3.55f) { float q = (T - First + .12f) / Gap; int k = Mathf.Min(Kicks.Length - 1, (int)q); float ang = Mathf.Pi + k * 2.35f, next = Out(Mathf.Min(1, (q - k) * 2.6f)), a = Mathf.LerpAngle(ang - 2.35f, ang, next); var at = new Vector3(Mathf.Sin(a) * 1.35f, k is 3 or 6 ? .35f * Mathf.Sin(Mathf.Min(1, q - k) * Mathf.Pi) : 0, Mathf.Cos(a) * 1.35f); A.Place(at, a + Mathf.Pi); V.Place(new(0, 0, 0), a); A.SmearNow(k % 2 == 0 ? HitboxSocket.RightFoot : HitboxSocket.LeftFoot, q - k < .7f); }
        else { float u = U(3.55f, 4); A.Place(new(0, 1.7f * Mathf.Sin(u * Mathf.Pi), -1.35f - 4.2f * u), 0); }
        float rune = U(4.35f, 5.1f), bloom = U(4.8f, 6.0f), end = U(6.15f, 7.0f); _rune.Param("progress", rune); _rune.Param("fade", rune > 0 ? 1 - U(6.5f, 7.2f) : 0);
        foreach (var (n, m, ang, layer, delay) in _petals)
        {
            float u = Smooth(Mathf.Clamp((bloom - delay * .5f) / .72f, 0, 1)), breathe = Mathf.Sin(T * 3 + ang) * .03f; n.Visible = bloom > 0 && end < 1; float open = Mathf.Lerp(-.28f, 1.12f - layer * .3f, u) + breathe + end * .5f; n.Basis = new Basis(Vector3.Up, ang) * new Basis(Vector3.Right, open) * Basis.Identity.Scaled(Vector3.One * Mathf.Lerp(.25f, 1.25f, Out(U(T, 4.8f + delay, 5.5f + delay))));
            n.Position = new Vector3(Mathf.Sin(ang), .04f + layer * .05f, Mathf.Cos(ang)) * new Vector3(.45f, 1, .45f); m.Param("burn", Mathf.Max(1 - Out(bloom * 1.3f > 1 ? 1 : bloom * 1.3f), end)); m.Param("heat", .95f + .4f * U(5.6f, 6.15f) + .7f * U(6.15f, 6.4f));
        }
        float fire = Out(U(6.15f, 6.45f)) * (1 - Smooth(U(6.9f, 7.4f))); _pillar.Param("power", fire); _core.Param("power", fire); _pillar.Param("rise", U(6.1f, 6.4f) * 1.1f); _core.Param("rise", U(6.1f, 6.35f) * 1.1f); _column.Visible = _heart.Visible = fire > .01f; _column.RotateY(Dt * 2); _heart.RotateY(-Dt * 3);
        if (fire > .3f) { Shake(.5f); Vfx.Flash(Vector3.Up * 2, Tint, 8); }
        if (T > 3.55f) V.Place(new(0, T > 6.15f ? 3.4f * Mathf.Sin(U(6.15f, 7.3f) * Mathf.Pi) : 0, 0), Mathf.Pi + (T > 6.15f ? (T - 6.15f) * 5 : 0));
        if (T < First - .12f) { float u = Smooth(U(0, 1)); Shot(new(-1.3f + .5f * u, .55f + .5f * u, -2.2f), new(0, 1.15f, -4 + u * .6f), 42, -.1f); }
        else if (T < 3.55f) { float u = U(First, 3.55f); Shot(Around(default, .6f - u * 3.4f, 4.6f - .7f * u, 1.1f + .9f * Mathf.Sin(u * 3)), new(0, 1.05f, 0), 50, .07f * Mathf.Sin(T * 2)); }
        else if (T < 4.5f) { float u = Smooth(U(3.55f, 4.5f)); Shot(new(1.6f, .7f + .3f * u, -7.7f), new(0, 1, -2), 44); }
        else if (T < 6.15f) { float u = Smooth(U(4.5f, 6.15f)); Shot(Around(default, 2.6f + u * 1.2f, 6.2f - 1.2f * u, 5.8f - 4.2f * u), new(0, .5f + .6f * u, 0), 46); }
        else if (T < 7.1f) { float u = U(6.15f, 7.1f); Shot(new(9 + 3 * u, .7f, 6 + 2 * u), new(0, 4.5f + 2 * u, 0), 66); }
        else { float u = Smooth(U(7.1f, 8)); Shot(new(-1.1f, 1.2f, -7.9f + .3f * u), new(0, 1.3f, -5.4f), 40); if (T > 7.1f) A.Place(new(0, 0, -5.55f), Mathf.Pi + .35f); }
    }
}
