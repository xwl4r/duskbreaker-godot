using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.Vfx;
using Godot;

namespace Duskbreaker.Ultimates;

/// <summary>Mira: a flip kick throws the foe into an emerald tornado, her rings cut them all the way up, and a dive kick nails them to the ground.</summary>
[GlobalClass]
public partial class EmeraldCycloneSpike : UltimateScene
{
    private const float Launch = 1.0f, Apex = 4.3f, Spike = 5.15f, Land = 5.6f, Top = 8.6f;
    private const int Cuts = 9;
    private ShaderMaterial _ribbons = null!, _wisps = null!, _base = null!; private MeshInstance3D _a = null!, _b = null!, _c = null!; private GpuParticles3D _leaves = null!, _gust = null!;

    protected override void Build()
    {
        _ribbons = Res.Mat("Ultimates/cyclone_ribbon", ("tint", Tint), ("rise", 0f), ("power", 1f)); _a = Add(EffectMeshes.CycloneRibbons("ultCyclone", 16, 10.5f, .7f, 3.6f, 2.3f, 1.2f), _ribbons); _wisps = Res.Mat("Ultimates/cyclone_ribbon", ("tint", new Color(.85f, 1, .94f)), ("rise", 0f), ("power", .55f), ("speed", 2.6f)); _b = Add(EffectMeshes.CycloneRibbons("ultWisps", 10, 11.5f, 1.3f, 5.2f, 1.5f, .6f), _wisps);
        _base = Res.Mat("Ultimates/cyclone_ribbon", ("tint", Tint), ("rise", 0f), ("power", .8f)); _c = Add(EffectMeshes.CycloneRibbons("ultSkirt", 9, 1.1f, 1.6f, 5.4f, 1.1f, .4f), _base);
        _leaves = Gpu("Leaves", 420, 2, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up, EmissionRingHeight = .6f, EmissionRingRadius = 3, EmissionRingInnerRadius = 1, Direction = Vector3.Up, Spread = 14, InitialVelocityMin = 3, InitialVelocityMax = 7, Gravity = Vector3.Zero, TangentialAccelMin = 18, TangentialAccelMax = 30, RadialAccelMin = -10, RadialAccelMax = -2, ScaleMin = .5f, ScaleMax = 1.5f }, new(.05f, .2f), new Color(.45f, 1, .72f), true, true);
        _gust = Gpu("Gust", 700, 1.3f, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up, EmissionRingHeight = .3f, EmissionRingRadius = 1.2f, EmissionRingInnerRadius = .3f, Direction = Vector3.Up, Spread = 85, InitialVelocityMin = 8, InitialVelocityMax = 22, DampingMin = 5, DampingMax = 10, Gravity = new(0, -2, 0), ScaleMin = .5f, ScaleMax = 1.7f }, new(.05f, .34f), new Color(.6f, 1, .82f), true, true, true);

        At(.02f, () => { A.Act(K(0, "hookR", 8, 1), K(26, "hookL", 8, -1), K(44, "wUp", 7)); A.Expression = 2; Sfx("ult_charge", -1, 1.25f); Sfx("whoosh_blade", -1, 1.1f); }); At(.28f, () => Say("ult_start"));
        At(Launch - .12f, () => A.Act(K(0, "flipK", 9))); At(Launch, () => { Strike("jug", V.Chest, .9f, "hit_kick", Vector3.Up); V.Act(K(0, "jug", 8)); Sfx("wind_cyclone", 2, .8f); Vfx.Shock(new(0, .08f, 0), 8, Tint); _leaves.Emitting = true; }); At(1.9f, () => Sfx("wind_cyclone", 1, 1)); At(3, () => Sfx("wind_cyclone", 1, 1.2f));
        for (int i = 0; i < Cuts; i++)
        {
            int k = i; At(1.7f + i * .28f, () =>
            {
                A.Act(K(0, (k % 4) switch { 0 => "hookR", 1 => "heli", 2 => "hookL", _ => "spinK" }, 5, k % 2 == 0 ? 1 : -1)); A.Ghosts.Snap(8, Tint); Strike(k % 2 == 0 ? "hitA" : "hitC", V.Chest, .25f + k * .05f, "hit_blade", (V.Chest - A.Chest).Normalized()); V.Act(K(0, "jug", 5));
                Fx.Add(new() { Pos = V.Chest, Color = new(.8f, 1, .92f), Size = 1.8f, Grow = 7, Life = .16f, Shape = Sprite.Stroke, Rot = k * 1.1f, Spin = 6 }); Fx.Shards(V.Chest, 6, Tint, 6, default, .09f, .7f, Sprite.Leaf);
            });
        }
        At(Apex, () => { A.Act(K(0, "tuck", 8, 0, 1), K(26, "dive", 10)); Sfx("ninja_move", 2, .8f); }); At(4.5f, () => Say("ult_finish")); At(Spike, () => { A.Act(K(0, "dive", 3)); Strike("blown", V.Chest, 1, "hit_kick", Vector3.Down); V.Act(K(0, "blown", 4)); Sfx("whoosh_heavy", 3, .7f); Screen.Lines(1, new Color(.8f, 1, .9f)); });
        At(Land, () => { Screen.Lines(0); Finale(default, 9.5f, Tint); _gust.Emitting = true; _leaves.Emitting = false; Sfx("wind_cyclone", 4, .6f); Sfx("wall_splat", 3, .8f); V.Act(K(0, "down", 4)); Fx.Smoke(Vector3.Up * .3f, 26, new(.75f, .9f, .82f, .5f), 11, 1, 1.2f); Fx.Shards(Vector3.Up, 50, Tint, 12, Vector3.Up, .12f, 2, Sprite.Leaf); });
        At(Land + .35f, () => A.Act(K(0, "tuck", 8, 0, -1), K(22, "land", 5), K(44, "winUp", 14))); At(6.4f, () => A.Expression = 0);
    }

    protected override void Play()
    {
        float gale = Smooth(U(.6f, 1.7f)) * (1 - Smooth(U(6.8f, 7.6f))); Sky("top", new Color("041a1c"), gale); Sky("mid", new Color("0f4a44"), gale); Sky("horizon", new Color("5ab894"), gale); Sky("cloud_lit", new Color("a8f0cc"), gale); Sky("cloud_dark", new Color("0c3a38"), gale); Sky("storm", .35f, gale); Sky("clouds", 1.3f, gale); Dim(.8f, new Color("2c7a66"), gale);
        float rise = Out(U(Launch, 2)), gone = U(Land, Land + .5f); foreach (var m in new[] { _ribbons, _wisps, _base }) m.Param("rise", rise * 1.1f); _ribbons.Param("power", 1 - gone); _wisps.Param("power", .55f * (1 - gone)); _base.Param("power", .8f * (1 - gone));
        float flat = 1 + gone * 1.8f; _a.Rotation = new(0, T * 6.5f, 0); _b.Rotation = new(0, T * 4, 0); _c.Rotation = new(0, T * 8, 0); _a.Scale = _b.Scale = new(flat, 1 - gone * .6f, flat); _a.Visible = _b.Visible = _c.Visible = T > Launch && gone < 1;
        float climb = Smooth(U(Launch, Apex)), h = Top * climb; Vector3 v = new(Mathf.Sin(T * 3.2f) * .5f * climb, h, Mathf.Cos(T * 3.2f) * .5f * climb);
        if (T < Spike) V.Place(T < Launch ? default : v, Mathf.Pi + (T > Launch ? (T - Launch) * 4 : 0)); else if (T < Land) V.Place(new(0, Top * (1 - In(U(Spike, Land))), 0), Mathf.Pi); else V.Place(new(0, .5f * Mathf.Sin(U(Land, Land + .4f) * Mathf.Pi), 0), Mathf.Pi);
        if (T < Launch) A.Place(new(0, .4f * U(Launch - .12f, Launch), -3.4f + 2.3f * In(U(.5f, Launch - .1f))), 0);
        else if (T < Apex) { float a = 2.6f + (T - Launch) * 5.4f, r = 1.15f + .35f * Mathf.Sin(T * 11); var p = v + new Vector3(Mathf.Sin(a) * r, .1f, Mathf.Cos(a) * r); A.Place(p with { Y = Mathf.Max(.4f, p.Y) }, a + Mathf.Pi); A.SmearNow(HitboxSocket.RightHand, true); }
        else if (T < Spike) { A.SmearNow(HitboxSocket.RightHand, false); float u = U(Apex, Spike - .15f); A.Place(new(0, Top + 2.4f * Mathf.Sin(Mathf.Min(1, u * .75f) * Mathf.Pi * .66f), -.9f * (1 - u)), 0); }
        else if (T < Land) A.Place(V.Where + new Vector3(0, .95f, -.2f), 0); else if (T < Land + .35f) A.Place(new(0, .7f, -.2f), 0); else { float u = U(Land + .35f, Land + .85f); A.Place(new(0, .7f * (1 - u) + 2 * Mathf.Sin(u * Mathf.Pi), -.2f - 3.4f * u), T > 6.35f ? Mathf.Pi - .35f : 0); }
        if (T < Launch) { float u = Smooth(U(0, Launch)); Shot(new(1.7f - .4f * u, .6f, -1.2f + .4f * u), new(0, 1.1f, -2.7f + 1.2f * u), 46, .12f); }
        else if (T < 2) { float u = U(Launch, 2); Shot(new(7.6f, .7f + .6f * u, -6), new(0, 1.6f + 2.2f * u, 0), 58, -.06f); }
        else if (T < Apex) { float u = U(2, Apex); Shot(Around(new(0, h, 0), 2 + u * 3.6f, 5 - .8f * u, -.6f + .9f * u), new(0, h + .7f, 0), 52, .08f * Mathf.Sin(T * 1.7f)); }
        else if (T < Spike) { float u = Smooth(U(Apex, Spike)); Shot(new(2.4f - .5f * u, Top + 2.4f, 3.2f), new(0, Top + 1.5f, -.2f), 48 - 6 * u, -.12f); }
        else if (T < Land) Shot(A.Where + new Vector3(.5f, 3.4f, -2.3f), V.Where, 72);
        else if (T < 6.35f) { float u = U(Land, 6.35f); Shot(new(6.6f + u, .6f + u * .6f, 5.2f), new(0, 1.2f, 0), 58); }
        else { float u = Smooth(U(6.35f, 7.66f)); Shot(new(1.35f, 1, -6.2f - .2f * u), new(-.1f, 1.25f, -3.2f), 42); }
    }
}
