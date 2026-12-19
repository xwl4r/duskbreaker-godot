using System.Collections.Generic;
using Duskbreaker.Audio;
using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.Vfx;
using Godot;

namespace Duskbreaker.Ultimates;

/// <summary>Vane: under an eclipsed moon eight cuts hang in the air as torn rifts; the blade clicks home and all of them go off at once.</summary>
[GlobalClass]
public partial class BlackMoonSeverance : UltimateScene
{
    private const int Cuts = 8;
    private const float First = 2.25f, Gap = .27f, Click = 5.55f, Boom = 5.95f;
    private readonly List<(MeshInstance3D Node, ShaderMaterial Mat)> _rifts = new(); private GpuParticles3D _motes = null!, _ash = null!;
    private static readonly Vector3 Moon = new(-.32f, .42f, 1);

    private static (Vector3 From, Vector3 To) Path(int i) { float a = i * 2.2f + .4f, h = .35f + i * .62f % 1.5f; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); return (-d * 3.6f + Vector3.Up * h * .3f, d * 3.6f + Vector3.Up * (1.5f - h) * .3f); }

    protected override void Build()
    {
        for (int i = 0; i < Cuts; i++)
        {
            var (f, t) = Path(i); var m = Res.Mat("Ultimates/slash_rift", ("seed", i * .173f), ("edge", Tint)); var n = Add(EffectMeshes.Strip, m); var d = (t - f).Normalized(); float tilt = (i * 1.37f % 1.6f) - .8f; n.Position = new Vector3(0, .75f + i * .37f % 1.1f, 0) + d.Cross(Vector3.Up) * ((i % 3 - 1) * .4f);
            var axis = (d + Vector3.Up * tilt).Normalized(); var side = axis.Cross(new Vector3(.3f, .9f, .2f)).Normalized(); n.Basis = new Basis(axis * R(4.4f, 5.6f), side.Cross(axis) * 1.1f, side); _rifts.Add((n, m));
        }
        _motes = Gpu("Motes", 260, 4, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new(8, 3, 8), EmissionShapeOffset = new(0, 2.5f, 0), Gravity = new(0, .25f, 0), InitialVelocityMin = .05f, InitialVelocityMax = .4f, Spread = 180, TurbulenceEnabled = true, TurbulenceNoiseStrength = .8f, ScaleMin = .4f, ScaleMax = 1.4f }, Vector2.One * .06f, Tint);
        _ash = Gpu("Ash", 800, 1.8f, new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = 1.4f, EmissionShapeOffset = new(0, 1.2f, 0), Direction = Vector3.Up, Spread = 180, InitialVelocityMin = 6, InitialVelocityMax = 20, DampingMin = 8, DampingMax = 16, Gravity = new(0, -1, 0), ScaleMin = .5f, ScaleMax = 1.8f }, new(.04f, .3f), Tint, true, true, true);

        At(.02f, () => { A.Act(K(0, "wThru", 16), K(50, "slR0", 10)); A.Expression = 2; Sfx("ult_charge", -1, .8f); Sfx("sword_sheathe", -2, 1.2f); }); At(.35f, () => Say("ult_start")); At(.5f, () => _motes.Emitting = true); At(1.15f, () => Sfx("eclipse_void", 0, .7f));
        At(First - .1f, () => Screen.Lines(.7f, new Color(.8f, .65f, 1)));
        for (int i = 0; i < Cuts; i++)
        {
            int k = i; float t = First + i * Gap; At(t, () => { A.Act(K(0, k % 2 == 0 ? "thru" : "slL1", 3)); A.Ghosts.Snap(8, Tint, .4f); Sfx("whoosh_blade", 0, .9f + k * .04f); });
            At(t + .09f, () => { A.Ghosts.Snap(8, Tint, .4f); Strike(k % 2 == 0 ? "hitB" : "hitD", V.Chest, .2f + k * .07f, "hit_blade", Vector3.Up * .3f); Sfx("shadow_slash", -3, 1 + k * .05f); Fx.Add(new() { Pos = V.Chest, Color = Colors.White, Size = 2.6f, Grow = 8, Life = .14f, Shape = Sprite.Stroke, Rot = k * 1.3f }); });
        }
        At(4.5f, () => { Screen.Lines(0); A.Act(K(0, "slR1", 6), K(20, "wThru", 40)); A.Expression = 0; V.Act(K(0, "gbrk", 16)); MusicManager.Instance?.Duck(2); }); At(4.85f, () => Say("ult_finish"));
        At(Click, () => { A.Act(K(0, "idleS", 6)); Sfx("sword_sheathe", 5, 1); Fx.Star(A.Bone(0).Origin + new Vector3(-.25f, .05f, .1f), 1.3f, Colors.White, .3f); Screen.Flash(new Color(.85f, .75f, 1), .35f, 5); });
        At(Boom, () =>
        {
            Finale(new(0, 1, 0), 9, Tint, true); _ash.Emitting = true; Sfx("shadow_slash", 4, .6f); Sfx("eclipse_void", 3, 1.2f); Sfx("hit_blade", 3, .7f); V.Act(K(0, "blown", 4), K(46, "down", 10));
            for (int i = 0; i < 10; i++) Fx.Add(new() { Pos = new(R(-.6f, .6f), R(.5f, 1.8f), R(-.6f, .6f)), Color = i % 2 == 0 ? Colors.White : Tint, Size = R(2, 4), Grow = 9, Life = R(.15f, .35f), Shape = Sprite.Stroke, Rot = i * .7f }); Fx.Smoke(Vector3.Up, 24, new(.16f, .05f, .3f, .7f), 8, 1.1f, 1.5f);
        });
    }

    protected override void Play()
    {
        float night = Smooth(U(.15f, 1.2f)) * (1 - Smooth(U(7.3f, 8))); Sky("top", new Color("04030f"), night); Sky("mid", new Color("191046"), night); Sky("horizon", new Color("553a86"), night); Sky("cloud_lit", new Color("5a3f96"), night); Sky("cloud_dark", new Color("0c0722"), night); Sky("stars", 1.4f, night); Sky("is_moon", 1, night); Sky("disc_color", new Color("e6dcff"), night); Sky("disc_dir", Moon, night); Sky("disc_size", .17f, night); Sky("clouds", .5f, night);
        Arena.Sky.Param("corona", Tint); Arena.Sky.Param("eclipse", Smooth(U(.7f, 1.9f)) * (1 - U(7.3f, 7.9f))); Dim(.45f, new Color("2a1c58"), night);
        float burst = U(Boom, Boom + .75f); for (int i = 0; i < Cuts; i++) { float t = First + i * Gap + .05f; _rifts[i].Mat.Param("open", Out(U(T, t, t + .25f)) * (1 + .12f * Mathf.Sin(T * 7 + i))); _rifts[i].Mat.Param("burst", burst); _rifts[i].Node.Visible = T > t && burst < 1; }
        if (T < First) A.Place(new(0, 0, -4.4f), 0);
        else if (T < 4.5f) { float q = (T - First) / Gap; int k = Mathf.Min(Cuts - 1, (int)q); var (f, t) = Path(k); float u = Out(Mathf.Min(1, (q - k) * 1.5f)); A.Place(f.Lerp(t, u) with { Y = Mathf.Sin(u * Mathf.Pi) * .35f }, Mathf.Atan2(t.X - f.X, t.Z - f.Z)); A.SmearNow(HitboxSocket.WeaponTip, u < .95f); }
        else { A.SmearNow(HitboxSocket.WeaponTip, false); A.Place(new(0, 0, 3.4f), T > 6.9f ? -.5f * Smooth(U(6.9f, 8)) : 0); }
        if (T < Boom) V.Place(new(0, T > First ? .036f * Mathf.Sin(T * 21) : 0, 0), Mathf.Pi); else { float u = U(Boom, Boom + .9f); V.Place(new(0, 1.7f * Mathf.Sin(u * Mathf.Pi), -2.6f * Out(u)), Mathf.Pi); }
        if (T < 1.2f) { float u = Smooth(U(0, 1.2f)); Shot(new(1.15f - .25f * u, .95f, -2.3f - .2f * u), new(0, .8f, -4.4f), 42, .06f); }
        else if (T < First) { float u = Smooth(U(1.2f, First)); Shot(new(.9f, .7f, -6.6f), new Vector3(0, 1.6f, -4.4f).Lerp(new(-2.7f, 4.9f, 4), u), 50 - 8 * u); }
        else if (T < 4.5f) { int cut = (int)((T - First) / (Gap * 2)); float u = (T - First) / (Gap * 2) - cut; float a = cut * 1.9f + .6f; Shot(Around(default, a + u * .25f, 5.3f, cut % 2 == 0 ? .6f : 2.9f), new(0, 1.1f, 0), 52, cut % 2 == 0 ? .16f : -.14f); }
        else if (T < Click - .2f) { float u = Smooth(U(4.5f, Click - .2f)); Shot(new(1.9f - .3f * u, 1.05f, 7), new(-.35f, 1.35f, 2), 46 - 6 * u); }
        else if (T < Boom) Shot(A.Bone(0).Origin + new Vector3(-1.05f, .22f, .8f), A.Bone(0).Origin + new Vector3(-.12f, .12f, 0), 34, .1f);
        else if (T < 6.9f) { float u = U(Boom, 6.9f); Shot(new(1.2f + .3f * u, .75f, 8.4f + u), new(-.4f, 1.7f, 0), 54 - 4 * u); }
        else { float u = Smooth(U(6.9f, 8)); Shot(new(-1.2f, 1.1f + .2f * u, 5.7f + .3f * u), new(.1f, 1.35f, 3.2f), 40); }
    }
}
