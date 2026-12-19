using System;
using System.Collections.Generic;
using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.Vfx;
using Duskbreaker.View;
using Godot;

namespace Duskbreaker.Ultimates;

/// <summary>Eclipse: the moon covers the sun, shadow clones strike in three waves, then a singularity swallows the arena floor and collapses.</summary>
[GlobalClass]
public partial class TotalEclipse : UltimateScene
{
    private const float Wave1 = 2.75f, Wave2 = 3.65f, Wave3 = 4.65f, Well = 5.75f, Implode = 7.75f;
    private sealed class Clone { public required FighterView View; public required ShaderMaterial Mat; public float Start = 99; public Vector3 From, To; public bool Struck; }
    private sealed class Debris { public required MeshInstance3D Node; public float Angle, Radius, Speed, Delay; public Vector3 Spin; }
    private readonly List<Clone> _clones = new(); private readonly List<Debris> _debris = new(); private MeshInstance3D _well = null!; private ShaderMaterial _wellMat = null!, _rune = null!; private GpuParticles3D _infall = null!, _dark = null!;
    private static readonly Vector3 Heart = new(0, 4.4f, 0), Sun = new(.1f, .5f, 1);

    protected override void Build()
    {
        for (int i = 0; i < 6; i++)
        {
            var v = FighterView.Create(A.Def, 0); v.Directed = true; AddChild(v); var m = Res.Mat("Ultimates/shadow_clone", ("tint", Tint), ("fade", 0f)); foreach (var n in v.Meshes) { n.MaterialOverride = m; n.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }
            v.Place(new(0, -20, 0), 0); _clones.Add(new Clone { View = v, Mat = m });
        }
        var rock = Res.Mat("Arena/arena_toon", ("shade_tint", new Color(.4f, .3f, .6f)), ("rim_color", Tint), ("rim_strength", 2f)); var shapes = new Mesh[8]; for (int i = 0; i < 8; i++) { var f = new MeshForge { Rng = new Random(300 + i) }; f.Rock(default, new(.5f, .34f, .44f), (_, _) => new Color(.2f, .17f, .24f), 1, 8, .18f); shapes[i] = f.Build(); }
        for (int i = 0; i < 34; i++) { var n = Add(shapes[i % 8], rock); n.Visible = false; n.Scale = Vector3.One * R(.4f, 1.5f); _debris.Add(new Debris { Node = n, Angle = R(0, 6.28f), Radius = R(2.5f, 8.5f), Speed = R(1.2f, 2.8f), Delay = R(0, .9f), Spin = new(R(-5, 5), R(-5, 5), R(-5, 5)) }); }
        _wellMat = Res.Mat("Ultimates/singularity", ("tint", Tint), ("power", 0f)); _well = Add(new QuadMesh { Size = Vector2.One * 9 }, _wellMat, Heart); _rune = Res.Mat("Ultimates/rune_circle", ("tint", Tint), ("sides", 8f), ("progress", 0f), ("spin", -.5f)); Ground(_rune, 11);
        _infall = Gpu("Infall", 900, 1.1f, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.SphereSurface, EmissionSphereRadius = 8, Spread = 180, InitialVelocityMin = 0, InitialVelocityMax = .5f, Gravity = Vector3.Zero, RadialAccelMin = -22, RadialAccelMax = -12, TangentialAccelMin = 4, TangentialAccelMax = 10, ScaleMin = .4f, ScaleMax = 1.5f }, new(.035f, .3f), Tint, true, true); _infall.Position = Heart;
        _dark = Gpu("Dark", 900, 1.6f, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = 1, Direction = Vector3.Up, Spread = 180, InitialVelocityMin = 9, InitialVelocityMax = 28, DampingMin = 6, DampingMax = 14, Gravity = new(0, -5, 0), ScaleMin = .5f, ScaleMax = 2 }, new(.05f, .36f), Tint, true, true, true); _dark.Position = new(0, 1.2f, 0);

        At(.02f, () => { A.Act(K(0, "idle", 8), K(20, "raise", 26)); A.Expression = 2; A.AuraPower = .9f; Sfx("eclipse_void", 0, .6f); Sfx("ult_charge", 0, .7f); }); At(.4f, () => Say("ult_start")); At(1.9f, () => { Sfx("awaken", 0, .65f); Shake(.4f); Vfx.Shock(new(0, .08f, -5.2f), 9, Tint); });
        int[] sizes = { 2, 4, 6 }; float[] starts = { Wave1, Wave2, Wave3 };
        for (int w = 0; w < 3; w++)
        {
            int wave = w; At(starts[w] - .18f, () =>
            {
                for (int i = 0; i < sizes[wave]; i++) { var c = _clones[i]; float a = i / (float)sizes[wave] * Mathf.Tau + wave * 1.1f; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); c.From = -d * 5; c.To = d * 4.2f; c.Start = starts[wave] + i * .085f; c.Struck = false; c.View.Act(K(0, "wThru", 8)); Fx.Smoke(c.From + Vector3.Up, 7, new(.12f, .04f, .24f, .7f), 2.5f, .5f, .6f); }
                Sfx("eclipse_void", -2, 1 + wave * .15f); Screen.Lines(.5f + wave * .2f, new Color(.75f, .6f, 1));
            });
        }
        At(Well - .25f, () => { Screen.Lines(0); A.Act(K(0, "chargeUp", 12)); });
        At(Well, () => { _infall.Emitting = true; Sfx("eclipse_void", 3, .5f); Sfx("wind_cyclone", -2, .5f); V.Act(K(0, "jug", 14)); V.Expression = 1; foreach (var d in _debris) d.Node.Visible = true; Vfx.Crack(default, 7, Tint, 1.6f, 6); Vfx.Rubble(Vector3.Up * .1f, 14, 6); }); At(6.5f, () => Sfx("eclipse_void", 2, .7f));
        At(6.95f, () => { Say("ult_finish"); A.Act(K(0, "power", 10)); }); At(7.45f, () => { A.Act(K(0, "clap", 5)); Sfx("ui_gong", 2, .7f); _infall.Emitting = false; });
        At(Implode, () =>
        {
            Finale(default, 14, Tint, true); _dark.Emitting = true; Sfx("eclipse_void", 5, .8f); Sfx("wall_splat", 4, .55f); Sfx("awaken", 2, .6f); for (int i = 0; i < 5; i++) { float a = i * 1.256f; Vfx.Crack(new(Mathf.Sin(a) * 4.5f, 0, Mathf.Cos(a) * 4.5f), 6, Tint, 1.5f, 10); }
            Vfx.Rubble(Vector3.Up * .2f, 26, 15); V.Act(K(0, "blown", 4), K(34, "down", 6)); Fx.Smoke(Vector3.Up, 34, new(.12f, .04f, .22f, .8f), 14, 1.5f, 1.7f, 2);
        });
        At(8.4f, () => { A.Act(K(0, "win", 18)); A.Expression = 0; A.AuraPower = .5f; });
    }

    protected override void Play()
    {
        float dark = Smooth(U(.5f, 2.2f)) * (1 - Smooth(U(8.8f, 9.3f))), show = Smooth(U(0, .7f)); Sky("top", new Color("020108"), dark); Sky("mid", new Color("140a30"), dark); Sky("horizon", new Color("4a2a7a"), dark); Sky("cloud_lit", new Color("4a3080"), dark); Sky("cloud_dark", new Color("080414"), dark); Sky("stars", 1.6f, dark); Sky("disc_dir", Sun, show); Sky("disc_color", new Color("fff0d8"), show); Sky("disc_size", .21f, show); Sky("is_moon", 0f, 1); Sky("clouds", .35f, dark);
        Arena.Sky.Param("corona", Tint); Arena.Sky.Param("eclipse", Smooth(U(.5f, 2.15f)) * (1 - U(8.9f, 9.3f))); Dim(.3f, new Color("1c1040"), dark);
        for (int i = 0; i < _clones.Count; i++)
        {
            var c = _clones[i]; float u = (T - c.Start) / .42f; bool on = u is > -.5f and < 1.5f; if (!on) { c.View.Place(new(0, -20, 0), 0); c.View.Perform(Dt, T, false); continue; }
            float k = Mathf.Clamp(u, 0, 1); c.Mat.Param("fade", Mathf.Clamp(u < .5f ? (u + .45f) * 2.2f : (1.45f - u) * 1.6f, 0, 1)); var d = c.To - c.From; c.View.Place(c.From.Lerp(c.To, Smooth(k)) with { Y = .5f * Mathf.Sin(k * Mathf.Pi) }, Mathf.Atan2(d.X, d.Z)); c.View.SmearNow(HitboxSocket.WeaponTip, u is > .2f and < .8f);
            if (!c.Struck && u >= .42f) { c.Struck = true; c.View.Act(K(0, "thru", 3)); Strike(i % 2 == 0 ? "hitB" : "hitD", V.Chest, .35f, "hit_blade", d.Normalized()); Sfx("shadow_slash", -5, R(.9f, 1.2f)); Fx.Add(new() { Pos = V.Chest, Color = new(.85f, .7f, 1), Size = 2.3f, Grow = 8, Life = .15f, Shape = Sprite.Stroke, Rot = R(0, 6) }); }
            c.View.Perform(Dt, T, false);
        }
        float grow = Smooth(U(Well, 6.9f)), crush = In(U(7.45f, Implode)); _wellMat.Param("power", grow * (1 - crush)); _well.Visible = grow > 0 && crush < 1; _rune.Param("progress", U(Well - .5f, Well + .6f)); _rune.Param("fade", (1 - U(Implode, Implode + .4f)) * .8f);
        foreach (var d in _debris)
        {
            if (!d.Node.Visible) continue; float u = Mathf.Clamp((T - Well - d.Delay) / 1.75f, 0, 1); if (T > Implode || u >= 1) { d.Node.Visible = false; continue; }
            float r = d.Radius * (1 - In(u) * .97f), a = d.Angle + u * d.Speed * 3; d.Node.Position = new(Mathf.Sin(a) * r, Mathf.Lerp(-.1f, Heart.Y, Smooth(u)), Mathf.Cos(a) * r); d.Node.Rotation += d.Spin * Dt;
        }
        if (T > Well && T < Implode) { Shake(.28f + .3f * grow); Vfx.Flash(Heart, Tint, 5); }
        A.Place(new(0, 2.2f * Smooth(U(Well - .25f, Well + .6f)) * (1 - Smooth(U(7.9f, 8.5f))), -5.2f), 0);
        if (T < Well) V.Place(default, Mathf.Pi); else if (T < Implode) { float u = Smooth(U(Well, 7.2f)); V.Place((Heart - Vector3.Up * 1.1f) * u + new Vector3(Mathf.Sin(T * 5) * .12f, 0, 0), Mathf.Pi + (T - Well) * 1.4f); } else { float u = U(Implode, Implode + .3f); V.Place(new(0, 3.3f * (1 - u) * (1 - u), 0), Mathf.Pi); }
        if (T < 1.15f) { float u = Smooth(U(0, 1.15f)); Shot(new(-.9f, .9f + .3f * u, -3.2f - .2f * u), new(0, 1.45f, -5.2f), 42, -.08f); }
        else if (T < Wave1 - .2f) { float u = Smooth(U(1.15f, Wave1 - .4f)); Shot(new(.8f - .3f * u, .6f, -8.4f), new(0, 2.5f + 1.8f * u, 0), 60 - 10 * u); }
        else if (T < Wave2 - .2f) { float u = U(Wave1 - .2f, Wave2 - .2f); Shot(Around(default, 1.2f + u * .5f, 5.6f, .8f), new(0, 1.1f, 0), 54, .12f); }
        else if (T < Wave3 - .2f) { float u = U(Wave2 - .2f, Wave3 - .2f); Shot(Around(default, 3.9f - u * .5f, 5.8f, 2.8f), new(0, .9f, 0), 54, -.1f); }
        else if (T < Well) { float u = U(Wave3 - .2f, Well); Shot(Around(default, 5.4f + u * .9f, 6.8f, 1.1f + 3.4f * u), new(0, 1, 0), 56); }
        else if (T < 7.45f) { float u = Smooth(U(Well, 7.45f)); Shot(Around(default, 2.55f + u * .7f, 10.5f - 2 * u, 1 + .6f * u), new(0, 2.9f, 0), 56, .05f); }
        else if (T < Implode) Shot(new(.75f, 2.9f, -3.5f), A.Where + new Vector3(0, 1.3f, 0), 40);
        else if (T < 8.45f) { float u = U(Implode, 8.45f); Shot(new(10 + 2 * u, 2 + 2.5f * u, 8), new(0, .9f, 0), 62); }
        else { float u = Smooth(U(8.45f, 9.33f)); Shot(new(.75f, .55f, -2.5f + .1f * u), new(0, 1.35f, -5.2f), 44); }
        _well.GlobalBasis = Cam.GlobalBasis.Orthonormalized().Scaled(Vector3.One * Mathf.Max(.01f, (.5f + .7f * grow) * (1 - .8f * crush)));
    }
}
