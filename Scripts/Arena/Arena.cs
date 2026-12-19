using System;
using Duskbreaker.Core;
using Duskbreaker.Settings;
using Duskbreaker.View;
using Godot;
using F = Duskbreaker.View.MeshForge;

namespace Duskbreaker.Arenas;

public enum ArenaKind { TwilightShrine, CrescentRuins, FrozenGlacier, MoonlitLake }

/// <summary>Light, sky and colours of one arena.</summary>
public sealed record ArenaMood(string NameKey, string Music, Vector3 Sun, Color Light, float Energy, Color Shade, Color Rim, Color Ink, Color Fog, float FogDensity, Color Dust, (string, Variant)[] Sky, (string, Variant)[] Ground);

/// <summary>Builds and lights an arena. Four scenes in Scenes/Arenas set <see cref="Kind"/>.</summary>
[GlobalClass]
public partial class Arena : Node3D
{
    [Export] public ArenaKind Kind;
    public DirectionalLight3D Key = null!, FighterFill = null!;
    public WorldEnvironment World = null!;
    public ShaderMaterial Sky = null!;
    public ArenaMood Mood = null!;
    private ShaderMaterial _surface = null!, _ground = null!;
    private ShaderMaterial? _water;
    private Node3D _details = null!;
    private SubViewport? _mirror;
    private Camera3D? _mirrorCam;
    private readonly Vector4[] _ripples = new Vector4[8];
    private int _ripple;

    private static Color C(uint c) => new(((c >> 16) & 255) / 255f, ((c >> 8) & 255) / 255f, (c & 255) / 255f);

    public static readonly ArenaMood[] Moods =
    {
        new("ar0", "battle1", new(-.72f, .62f, .5f), C(0xffd9ae), 1.25f, C(0x8a6f96), C(0xe09a62), C(0x1a0b12), C(0xb07c70), .0095f, C(0xb89a88),
            new (string, Variant)[] { ("top", C(0x33284a)), ("mid", C(0x94505a)), ("horizon", C(0xe09b6c)), ("disc_dir", new Vector3(-.35f, .16f, 1)), ("disc_color", C(0xffe2b0)), ("disc_size", .075f), ("stars", .35f), ("clouds", .75f), ("cloud_lit", C(0xf2a878)), ("cloud_dark", C(0x6b3f58)) },
            new (string, Variant)[] { ("kind", 0), ("base", C(0x8a7678)), ("alt", C(0x6f5c68)), ("line", C(0x3d2a34)), ("edge", C(0x6e4a3c)), ("glow", C(0xffb25e)) }),
        new("ar1", "battle2", new(.72f, .64f, .45f), C(0xdde6ff), 1.2f, C(0x61749c), C(0x6fa6cc), C(0x060c18), C(0x34617a), .0105f, C(0x9fb0b8),
            new (string, Variant)[] { ("top", C(0x0c1a30)), ("mid", C(0x1d3f5a)), ("horizon", C(0x4a7688)), ("disc_dir", new Vector3(.4f, .42f, 1)), ("disc_color", C(0xfff3cf)), ("disc_size", .085f), ("is_moon", 1f), ("stars", 1f), ("clouds", .35f), ("cloud_lit", C(0x7fa6b8)), ("cloud_dark", C(0x1a3348)) },
            new (string, Variant)[] { ("kind", 1), ("base", C(0x8d93a0)), ("alt", C(0x6f7889)), ("line", C(0x2a3346)), ("edge", C(0xa79a86)), ("glow", C(0xcfe4ff)) }),
        new("ar2", "battle1", new(.74f, .66f, .3f), C(0xfff6ea), .95f, C(0x6f88ba), C(0x9fc4e4), C(0x14233a), C(0x9db8ca), .0085f, C(0xeef6ff),
            new (string, Variant)[] { ("top", C(0x2c4f80)), ("mid", C(0x6c97bd)), ("horizon", C(0xbfd2de)), ("disc_dir", new Vector3(.5f, .45f, .8f)), ("disc_color", C(0xffffff)), ("disc_size", .06f), ("clouds", .55f), ("cloud_lit", C(0xe4eef6)), ("cloud_dark", C(0x8fa9c4)), ("aurora", .55f) },
            new (string, Variant)[] { ("kind", 2), ("base", C(0x86b4d0)), ("alt", C(0x5c92ba)), ("line", C(0x235a86)), ("edge", C(0xb6cede)), ("glow", C(0x7fe0ff)) }),
        new("ar3", "battle2", new(-.5f, .6f, .62f), C(0xe6e0ff), 1.25f, C(0x6164a4), C(0xb0a8f0), C(0x070a1c), C(0x514d80), .0095f, C(0xaab0dc),
            new (string, Variant)[] { ("top", C(0x0a0f2c)), ("mid", C(0x2c2a5e)), ("horizon", C(0x75608f)), ("disc_dir", new Vector3(-.22f, .3f, 1)), ("disc_color", C(0xf6eeff)), ("disc_size", .12f), ("is_moon", 1f), ("stars", 1.2f), ("clouds", .4f), ("cloud_lit", C(0x8f82b8)), ("cloud_dark", C(0x262450)) },
            new (string, Variant)[] { ("kind", 3), ("base", C(0x6d7092)), ("alt", C(0x54587c)), ("line", C(0x1c1f3c)), ("edge", C(0x3d5a5a)), ("glow", C(0x9fb6ff)) }),
    };

    public override void _Ready()
    {
        Mood = Moods[(int)Kind]; Sky = Res.Mat("Arena/dusk_sky", Mood.Sky);
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = Sky, RadianceSize = Godot.Sky.RadianceSizeEnum.Size32, ProcessMode = Godot.Sky.ProcessModeEnum.Incremental },
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Mood.Shade, AmbientLightEnergy = .35f, ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
            TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapExposure = 1, TonemapWhite = 6, FogEnabled = true, FogLightColor = Mood.Fog, FogDensity = Mood.FogDensity, FogSkyAffect = 0, FogSunScatter = 0,
            AdjustmentEnabled = true, AdjustmentSaturation = 1.12f, AdjustmentContrast = 1.04f,
        };
        World = new WorldEnvironment { Environment = env }; AddChild(World);
        Key = new DirectionalLight3D { LightColor = Mood.Light, LightEnergy = Mood.Energy, ShadowEnabled = true, DirectionalShadowMaxDistance = 42, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, ShadowBias = .04f, ShadowNormalBias = 1.4f, ShadowBlur = .8f, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly };
        AddChild(Key); Key.LookAtFromPosition(Mood.Sun * 10, Vector3.Zero);
        // camera-side light for the fighters only (layer 2), so faces read when the key is behind them
        FighterFill = new DirectionalLight3D { LightColor = Mood.Light.Lerp(Colors.White, .4f), LightEnergy = .3f, ShadowEnabled = false, LightCullMask = 2, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly }; AddChild(FighterFill);

        _surface = Res.Mat("Arena/arena_toon", ("shade_tint", Mood.Shade), ("rim_color", Mood.Rim)); _ground = Res.Mat("Arena/arena_ground", Mood.Ground); _ground.Param("shade_tint", Mood.Shade);
        var floor = new MeshInstance3D { Name = "Ground", Mesh = new PlaneMesh { Size = Vector2.One * 260, SubdivideWidth = 8, SubdivideDepth = 8 }, MaterialOverride = _ground, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        floor.Visible = Kind != ArenaKind.MoonlitLake; AddChild(floor); // the lake is fought on the water itself
        _details = new Node3D { Name = "Details" }; AddChild(_details);
        var far = new F { Rng = new Random(77 + (int)Kind * 13) }; var near = new F { Rng = new Random(31 + (int)Kind * 7) };
        Mountains(far); far.Spawn(this, _surface, "Horizon", false);
        switch (Kind) { case ArenaKind.TwilightShrine: Shrine(near); break; case ArenaKind.CrescentRuins: Ruins(near); break; case ArenaKind.FrozenGlacier: Glacier(near); break; default: Lake(near); break; }
        near.Spawn(this, _surface, "Structures");
        GraphicsSettings.Changed += Apply; Apply();
    }

    public override void _ExitTree() => GraphicsSettings.Changed -= Apply;

    private void Apply()
    {
        int d = GraphicsSettings.ArenaDetail; _details.Visible = d > 0; _surface.Param("detail", d == 0 ? 0f : 1f); _ground.Param("detail", d == 0 ? 0f : 1f); Key.ShadowEnabled = GraphicsSettings.Shadows > 0;
        var e = World.Environment; e.GlowEnabled = GraphicsSettings.Bloom > 0; e.GlowIntensity = GraphicsSettings.Bloom == 2 ? .75f : .5f; e.GlowStrength = 1; e.GlowBloom = .02f; e.GlowHdrThreshold = 1.15f; e.GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive;
        for (int i = 0; i < 7; i++) e.SetGlowLevel(i, i switch { 1 => .6f, 2 => 1, 3 => GraphicsSettings.Bloom == 2 ? .8f : 0, 4 => GraphicsSettings.Bloom == 2 ? .5f : 0, _ => 0 });
        if (_water == null) return;
        _water.Param("detail", d == 0 ? 0f : 1f); _water.Param("mirror_amount", d == 2 ? .85f : 0f);
        if (d == 2 && _mirror == null)
        {
            _mirror = new SubViewport { Size = new(640, 360), RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible, World3D = GetWorld3D(), Msaa3D = Viewport.Msaa.Disabled, PositionalShadowAtlasSize = 0 }; AddChild(_mirror); _mirrorCam = new Camera3D { CullMask = ~(1u << 9), Current = true }; _mirror.AddChild(_mirrorCam); _water.Param("mirror", _mirror.GetTexture());
        }
        if (_mirror != null) _mirror.RenderTargetUpdateMode = d == 2 ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
    }

    public override void _Process(double delta)
    {
        var cam = GetViewport().GetCamera3D(); if (cam == null) return;
        var back = cam.GlobalBasis.Z; FighterFill.GlobalBasis = Basis.LookingAt(-(back + new Vector3(0, .55f, 0) + cam.GlobalBasis.X * .35f).Normalized());
        if (_water == null) return;
        for (int i = 0; i < 8; i++) if (_ripples[i].W > 0) { _ripples[i].Z += (float)delta; if (_ripples[i].Z > 3) _ripples[i].W = 0; }
        _water.Param("ripples", _ripples);
        if (_mirrorCam != null && GraphicsSettings.ArenaDetail == 2)
        {
            // the camera mirrored under the water plane; the image comes out flipped sideways, which the shader undoes
            var t = cam.GlobalTransform; var pos = t.Origin * new Vector3(1, -1, 1) + new Vector3(0, 2 * WaterLevel, 0); var fwd = -t.Basis.Z * new Vector3(1, -1, 1); var up = t.Basis.Y * new Vector3(-1, 1, -1);
            _mirrorCam.Fov = cam.Fov; _mirrorCam.KeepAspect = cam.KeepAspect; _mirrorCam.LookAtFromPosition(pos, pos + fwd, up); _mirrorCam.Near = .3f;
            var want = GetViewport().GetVisibleRect().Size; var size = new Vector2I(640, Math.Max(2, (int)(640 * want.Y / Math.Max(1, want.X)))); if (_mirror!.Size != size) _mirror.Size = size;
        }
    }

    private const float WaterLevel = 0;

    public void Ripple(Vector3 p, float strength) { if (_water == null) return; _ripples[_ripple] = new(p.X, p.Z, 0, strength); _ripple = (_ripple + 1) % 8; }

    // ---------------------------------------------------------------- scenery
    private void Mountains(F m)
    {
        uint[] pal = Kind switch { ArenaKind.TwilightShrine => new[] { 0x7c4b58u, 0x634058u, 0x8f5a58u }, ArenaKind.CrescentRuins => new[] { 0x1f4157u, 0x18324au, 0x2b5064u }, ArenaKind.FrozenGlacier => new[] { 0x9dc4dfu, 0x86b2d4u, 0xb9d8eau }, _ => new[] { 0x2e2d58u, 0x25264cu, 0x3a3766u } };
        for (int i = 0; i < 40; i++)
        {
            float t = i / 40f * Mathf.Tau + m.R(-.07f, .07f); bool far = i % 2 == 1; float r = far ? m.R(120, 140) : m.R(78, 95), h = (far ? m.R(26, 48) : m.R(9, 21)) * (Kind == ArenaKind.CrescentRuins ? .62f : 1), w = m.R(15, 26) * (far ? 1.4f : 1); var c = F.Hex(pal[i % 3]); var snow = F.Hex(0xd2e4f0);
            if (Kind == ArenaKind.CrescentRuins && !far) m.Loft(new Vector3[] { new(Mathf.Sin(t) * r, -2, Mathf.Cos(t) * r), new(Mathf.Sin(t) * r, h * .4f, Mathf.Cos(t) * r), new(Mathf.Sin(t) * r, h * .46f, Mathf.Cos(t) * r), new(Mathf.Sin(t) * r, h * .95f, Mathf.Cos(t) * r), new(Mathf.Sin(t) * r, h, Mathf.Cos(t) * r) }, new Vector2[] { new(w, w), new(w * .84f, w * .8f), new(w * .72f, w * .7f), new(w * .64f, w * .62f), new(w * .5f, w * .5f) }, 11, (k, s) => c * (.85f + .25f * Mathf.PosMod(s * 7.3f, 1)), true);
            else m.Rock(new(Mathf.Sin(t) * r, -h * .12f, Mathf.Cos(t) * r), new(w, h * 1.15f, w), (p, n) => Kind == ArenaKind.FrozenGlacier && p.Y > .3f + .2f * n.X ? snow : c * (.86f + .3f * Math.Max(0, n.Y)), 3, 16, .1f);
        }
    }

    private static Color Jit(F m, uint c, float a = .12f) { var k = F.Hex(c) * m.R(1 - a, 1 + a); k.A = 1; return k; }

    private void Boulders(F m, int n, float r0, float r1, uint col, float s0, float s1, uint? cap = null)
    {
        for (int i = 0; i < n; i++)
        {
            float t = m.R(0, Mathf.Tau), r = m.R(r0, r1), s = m.R(s0, s1); var c = Jit(m, col); var k = cap is { } x ? F.Hex(x) : c;
            m.Rock(new(Mathf.Sin(t) * r, s * .2f, Mathf.Cos(t) * r), new Vector3(s * m.R(.8f, 1.3f), s * m.R(.6f, 1), s * m.R(.8f, 1.2f)), (p, nn) => nn.Y > .55f ? k : c * (.9f + .2f * nn.X), 2, 10);
        }
    }

    /// <summary>Scatters cards (grass, leaves) with one draw call.</summary>
    private MultiMeshInstance3D Scatter(Node3D parent, int count, Vector2 size, ShaderMaterial mat, Func<int, Transform3D?> place)
    {
        var list = new System.Collections.Generic.List<Transform3D>(count); for (int i = 0; i < count; i++) if (place(i) is { } t) list.Add(t);
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new QuadMesh { Size = size, CenterOffset = new(0, size.Y * .5f, 0) }, InstanceCount = list.Count }; for (int i = 0; i < list.Count; i++) mm.SetInstanceTransform(i, list[i]);
        var n = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; parent.AddChild(n); return n;
    }

    private void Grass(int count, float r0, float r1, uint root, uint tip, Vector2 size, int shape = 0)
    {
        var rng = new Random(5); float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        Scatter(_details, count, size, Res.Mat("Arena/foliage", ("shape", shape), ("root_color", C(root)), ("tip_color", C(tip)), ("shade_tint", Mood.Shade)), _ => { float t = R(0, Mathf.Tau), r = Mathf.Lerp(r0, r1, Mathf.Sqrt(R(0, 1))); float s = R(.6f, 1.3f); return new Transform3D(new Basis(Vector3.Up, R(0, 3.14f)).Scaled(new(s, s * R(.8f, 1.2f), s)), new(Mathf.Sin(t) * r, -.02f, Mathf.Cos(t) * r)); });
    }

    /// <summary>A gnarled trunk with branches; the crown is leaf clusters placed around the branch tips.</summary>
    private void Tree(F m, System.Collections.Generic.List<Vector3> crowns, Vector3 at, float s, uint bark)
    {
        var c = Jit(m, bark); float lean = m.R(-.5f, .5f), lz = m.R(-.4f, .4f); var top = at + new Vector3(lean * s, 3.1f * s, lz * s);
        m.Loft(new[] { at + new Vector3(0, -.1f, 0), at + new Vector3(.1f * s, .5f * s, 0), at + new Vector3(lean * .2f * s + .12f, 1.5f * s, lz * .4f * s), top }, new Vector2[] { new(.42f * s, .42f * s), new(.25f * s, .24f * s), new(.17f * s, .16f * s), new(.06f * s, .06f * s) }, 9, (t, k) => c * (.8f + .35f * Mathf.PosMod(k * 5, 1)), false, 0, true, k => 1 + .16f * Mathf.Sin(k * Mathf.Tau * 4));
        crowns.Add(top + new Vector3(0, .35f * s, 0));
        for (int i = 0; i < 5; i++)
        {
            float a = i * 1.257f + m.R(-.3f, .3f), l = m.R(.9f, 1.6f) * s; var b0 = at + new Vector3(lean * .35f * s, m.R(1.5f, 2.5f) * s, lz * .35f * s); var b1 = b0 + new Vector3(Mathf.Sin(a) * l, m.R(.5f, 1.1f) * s, Mathf.Cos(a) * l);
            m.Tube(new[] { b0, b0.Lerp(b1, .55f) + new Vector3(0, -.08f * s, 0), b1 }, new[] { .1f * s, .065f * s, .025f * s }, 6, c); crowns.Add(b1);
        }
    }

    private void Crowns(System.Collections.Generic.List<Vector3> at, uint dark, uint light, float spread, float size)
    {
        var rng = new Random(9); float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        var leaf = Scatter(this, at.Count * 16, Vector2.One * size, Res.Mat("Arena/foliage", ("shape", 1), ("root_color", C(dark)), ("tip_color", C(light)), ("shade_tint", Mood.Shade)), i =>
        {
            var d = new Vector3(R(-1, 1), R(-.5f, .8f), R(-1, 1)); d = d.Normalized() * Mathf.Pow(R(0, 1), .4f) * spread; var b = Basis.FromEuler(new(R(-.6f, .6f), R(0, 6.3f), R(-.5f, .5f))); return new Transform3D(b.Scaled(Vector3.One * R(.7f, 1.25f)), at[i / 16] + d * new Vector3(1.15f, .62f, 1.15f) - new Vector3(0, size * .5f, 0));
        });
        leaf.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    private static Vector3 Polar(float t, float r, float y = 0) => new(Mathf.Sin(t) * r, y, Mathf.Cos(t) * r);

    private void Lantern(F m, Vector3 p, float ry, uint stone, uint glow)
    {
        m.At(p, m =>
        {
            var s = Jit(m, stone); m.Loft(new Vector3[] { new(0, 0, 0), new(0, .12f, 0), new(0, .16f, 0), new(0, .3f, 0) }, new Vector2[] { new(.46f, .46f), new(.44f, .44f), new(.34f, .34f), new(.3f, .3f) }, 6, (_, _) => s, true); m.Loft(new Vector3[] { new(0, .28f, 0), new(0, .7f, 0), new(0, 1.12f, 0) }, new Vector2[] { new(.17f, .17f), new(.12f, .12f), new(.16f, .16f) }, 8, (_, _) => s); m.Block(new(0, 1.2f, 0), new(.66f, .14f, .66f), s, .04f);
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) m.Block(new(a * .2f, 1.48f, b * .2f), new(.08f, .44f, .08f), s, .02f);
            m.Lit = 0; m.Loft(new Vector3[] { new(0, 1.3f, 0), new(0, 1.48f, 0), new(0, 1.66f, 0) }, new Vector2[] { new(.13f, .13f), new(.17f, .17f), new(.13f, .13f) }, 10, (_, _) => F.Hex(glow)); m.Lit = 1;
            m.Loft(new Vector3[] { new(0, 1.68f, 0), new(0, 1.74f, 0), new(0, 1.9f, 0), new(0, 2.06f, 0) }, new Vector2[] { new(.64f, .64f), new(.6f, .6f), new(.26f, .26f), new(.05f, .05f) }, 4, (_, _) => s * .8f, true, Mathf.Pi / 4); m.Loft(new Vector3[] { new(0, 2.02f, 0), new(0, 2.12f, 0), new(0, 2.26f, 0) }, new Vector2[] { new(.05f, .05f), new(.09f, .09f), new(.01f, .01f) }, 8, (_, _) => s);
        }, ry);
    }

    private static void Roof(F m, float y, float w, float d, float h, Color tile, Color under)
    {
        // curved eaves: a sheet per side, corners swept up
        for (int s = 0; s < 4; s++) { float a = s * Mathf.Pi / 2; bool ew = s % 2 == 1; float hw = (ew ? d : w) * .5f, hd = (ew ? w : d) * .5f; m.At(new(0, y, 0), m => { Vector3 f(float u, float v) { float x = (u - .5f) * 2, e = v * v; return new(x * Mathf.Lerp(hw * .16f, hw, v), h * (1 - v) * (1 - v) + .42f * e * Mathf.Pow(Math.Abs(x), 3), Mathf.Lerp(hd * .1f, hd, v)); } m.Sheet(16, 7, (u, v) => f(1 - u, v), (u, _) => tile * (Mathf.PosMod(u * 16, 1) < .5f ? 1f : .86f)); m.Sheet(16, 3, (u, v) => f(u, .55f + v * .45f) - new Vector3(0, .12f, 0), (_, _) => under); }, a); }
        m.Block(new(0, y + h + .06f, 0), new(Math.Max(.5f, w * .2f), .2f, .34f), tile, .05f);
    }

    private void Shrine(F m)
    {
        var red = F.Hex(0xc2331f); var dark = F.Hex(0x3a1a22); var gold = F.Hex(0xd9a24a);
        void Gate(float t, float r, float s) => m.At(Polar(t, r), m =>
        {
            foreach (int q in new[] { -1, 1 })
            {
                m.Loft(new Vector3[] { new(q * 3.15f, 0, 0), new(q * 3.02f, 3, 0), new(q * 2.86f, 5.7f, 0) }, new Vector2[] { new(.31f, .31f), new(.27f, .27f), new(.25f, .25f) }, 14, (k, _) => red * (.9f + .15f * k)); m.Loft(new Vector3[] { new(q * 3.15f, 0, 0), new(q * 3.15f, .5f, 0), new(q * 3.14f, .62f, 0) }, new Vector2[] { new(.46f, .46f), new(.42f, .42f), new(.33f, .33f) }, 12, (_, _) => dark);
                m.Loft(new Vector3[] { new(q * 2.95f, 4.1f, 0), new(q * 2.95f, 4.22f, 0) }, new Vector2[] { new(.33f, .33f), new(.33f, .33f) }, 12, (_, _) => gold);
            }
            m.Block(new(0, 4.5f, 0), new(7.2f, .36f, .34f), red, .05f); m.Block(new(0, 5.12f, .02f), new(.62f, .9f, .22f), dark, .04f); m.Lit = 0; m.Block(new(0, 5.12f, .15f), new(.34f, .56f, .02f), F.Hex(0xe8a23c) * .5f, .01f); m.Lit = 1;
            Beam(5.98f, 9.2f, .9f, .26f, dark); Beam(5.66f, 8.2f, .5f, .3f, red);
            for (int i = 0; i < 7; i++) { float x = (i - 3) * .82f; m.Sheet(2, 4, (u, v) => new(x + (u - .5f) * .22f + .05f * Mathf.Sin(v * 9 + i), 4.28f - v * .62f, .2f + .04f * Mathf.Sin(v * 6)), (_, _) => F.Hex(0xf4ead6)); }
            m.Loft(new Vector3[] { new(-2.7f, 4.35f, .2f), new(-1.3f, 4.12f, .22f), new(0, 4.04f, .22f), new(1.3f, 4.12f, .22f), new(2.7f, 4.35f, .2f) }, new Vector2[] { new(.05f, .05f), new(.085f, .085f), new(.1f, .1f), new(.085f, .085f), new(.05f, .05f) }, 8, (k, s) => F.Hex(0xd8c9a4) * (Mathf.PosMod(k * 22 + s, 1) < .5f ? 1 : .8f));
            void Beam(float y, float w, float d, float h, Color c) { for (int f = 0; f < 4; f++) { float oz = f == 0 ? -d / 2 : f == 1 ? d / 2 : 0, oy = f == 2 ? h / 2 : f == 3 ? -h / 2 : 0; int ff = f; m.Sheet(14, 1, (u, v) => { if (ff is 0 or 3) u = 1 - u; float x = (u - .5f) * 2, lift = .42f * x * x; return ff < 2 ? new(x * w / 2, y + lift + (v - .5f) * h, oz) : new(x * w / 2, y + lift + oy, (ff == 2 ? .5f - v : v - .5f) * d); }, (_, _) => c); } foreach (int q in new[] { -1, 1 }) m.Quad(new(q * w / 2, y + .42f - h / 2, -d / 2), new(q * w / 2, y + .42f + h / 2, -d / 2), new(q * w / 2, y + .42f + h / 2, d / 2), new(q * w / 2, y + .42f - h / 2, d / 2), c, new(q, 0, 0)); }
        }, t, s);
        Gate(0, 25, 1.25f); Gate(Mathf.Pi, 25, 1.1f); Gate(Mathf.Pi / 2, 27, 1); Gate(-Mathf.Pi / 2, 27, 1);
        for (int i = 0; i < 12; i++) { float t = (i + .5f) / 12 * Mathf.Tau; Lantern(m, Polar(t, 18.6f), t, 0x8d7d84, 0xffb45a); }
        // pagoda behind the main gate
        m.At(new(0, 0, 54), m => { for (int k = 0; k < 4; k++) { float y = k * 3.3f, w = 8.4f - k * 1.5f; m.Block(new(0, y + 1.3f, 0), new(w * .72f, 2.6f, w * .72f), F.Hex(0x7a4038), .08f); for (int q = 0; q < 4; q++) foreach (int s in new[] { -1, 1 }) m.At(default, m => { m.Loft(new Vector3[] { new(s * w * .37f, y, w * .37f), new(s * w * .37f, y + 2.7f, w * .37f) }, new Vector2[] { new(.16f, .16f), new(.14f, .14f) }, 8, (_, _) => red); m.Lit = 0; m.Block(new(s * w * .17f, y + 1.35f, w * .365f), new(w * .2f, 1.3f, .04f), F.Hex(0xe08a3a) * .55f, .02f); m.Lit = 1; }, q * Mathf.Pi / 2); Roof(m, y + 2.6f, w * 1.25f, w * 1.25f, 1.2f, F.Hex(0x3c2838), F.Hex(0x6d3430)); } m.Tube(new Vector3[] { new(0, 14.2f, 0), new(0, 15.2f, 0), new(0, 17.4f, 0) }, new[] { .3f, .13f, .02f }, 8, gold); }, Mathf.Pi, 1.6f);
        var crowns = new System.Collections.Generic.List<Vector3>(); for (int i = 0; i < 26; i++) { float t = i / 26f * Mathf.Tau + m.R(-.09f, .09f); if (Math.Abs(Mathf.AngleDifference(t, Mathf.Round(t / (Mathf.Pi / 2)) * Mathf.Pi / 2)) < .2f) continue; Tree(m, crowns, Polar(t, m.R(23, 38)), m.R(1.1f, 1.8f), 0x4a2a2c); }
        Crowns(crowns, 0x7a2a26, 0xd8683a, 1.5f, 1.9f); Boulders(m, 22, 19.5f, 40, 0x7a6468, .4f, 1.5f); Grass(900, 18.5f, 34, 0x5a3426, 0xc08048, new(.55f, .42f)); Fireflies(new Color(1, .72f, .35f), 50);
    }

    private void Ruins(F m)
    {
        var st = 0x8f9aa8u; void Column(Vector3 p, float h, bool broken) => m.At(p, m =>
        {
            var c = Jit(m, st, .08f); m.Block(new(0, .18f, 0), new(1.5f, .36f, 1.5f), c, .07f); m.Loft(new Vector3[] { new(0, .36f, 0), new(0, .5f, 0), new(0, .62f, 0) }, new Vector2[] { new(.66f, .66f), new(.7f, .7f), new(.56f, .56f) }, 18, (_, _) => c); float y = .6f; int drum = 0;
            while (y < h) { float d = Math.Min(1.1f, h - y); float ox = m.R(-.04f, .04f); m.Loft(new Vector3[] { new(ox, y, 0), new(ox, y + .04f, 0), new(ox, y + d - .05f, 0), new(ox, y + d, 0) }, new Vector2[] { new(.48f, .48f), new(.53f, .53f), new(.52f, .52f), new(.47f, .47f) }, 24, (_, s) => c * (Mathf.PosMod(s * 12, 1) < .5f ? 1 : .82f), false, drum * .2f, true, s => 1 - .05f * Mathf.Abs(Mathf.Sin(s * Mathf.Pi * 12))); y += d; drum++; }
            if (broken) m.Rock(new(.05f, h, 0), new(.52f, .35f, .52f), (_, _) => c * .9f, 1, 5); else { m.Loft(new Vector3[] { new(0, h, 0), new(0, h + .3f, 0), new(0, h + .42f, 0) }, new Vector2[] { new(.5f, .5f), new(.78f, .78f), new(.8f, .8f) }, 18, (_, _) => c); m.Block(new(0, h + .58f, 0), new(1.7f, .32f, 1.7f), c, .06f); }
        }, m.R(0, 6));
        for (int i = 0; i < 14; i++) { float t = (i + .5f) / 14 * Mathf.Tau; bool br = i % 3 != 0; Column(Polar(t, 20.5f), br ? m.R(1.6f, 4.2f) : 6.2f, br); if (br) { float a = t + .12f; m.At(Polar(a, m.R(19.5f, 23), .45f), m => m.Loft(new Vector3[] { new(-1.1f, 0, 0), new(1.1f, 0, 0) }, new Vector2[] { new(.5f, .5f), new(.48f, .48f) }, 20, (_, s) => F.Hex(st) * (Mathf.PosMod(s * 10, 1) < .5f ? .92f : .76f)), m.R(0, 3)); } }
        // the great broken crescent arch
        m.At(new(0, 0, 33), m => { int n = 18; for (int i = 0; i < n; i++) { float a = Mathf.Lerp(-.35f, 2.75f, i / (float)(n - 1)), w = 1.1f + 2.3f * Mathf.Sin(i / (float)(n - 1) * Mathf.Pi); var c = new Vector3(Mathf.Cos(a) * 9.5f, 5.5f + Mathf.Sin(a) * 9.5f, 0); m.At(c, m => m.Block(default, new(w, 1.9f, 1.7f), Jit(m, 0xa6b2c0, .1f), .12f, .07f), 0, 1, 0, a); } m.Lit = 0; for (int i = 2; i < 16; i += 2) { float a = Mathf.Lerp(-.35f, 2.75f, i / 17f); m.At(new(Mathf.Cos(a) * 9.4f, 5.5f + Mathf.Sin(a) * 9.4f, -.9f), m => m.Crystal(default, new(0, 1, 0), .5f, .12f, F.Hex(0x9fd8ff), F.Hex(0xd8f0ff), 4), 0, 1, 0, a); } m.Lit = 1; });
        for (int s = -1; s <= 1; s += 2) for (int k = 0; k < 5; k++) m.Block(new(s * (9 + k * 1.2f), .5f + k * .42f, 30 + k * 1.4f), new(9, 1 + k * .84f, 1.4f), Jit(m, 0x7f8998, .08f), .08f, .04f);
        var palms = new System.Collections.Generic.List<(Vector3, float)>(); for (int i = 0; i < 12; i++) { float t = i / 12f * Mathf.Tau + m.R(-.2f, .2f); palms.Add((Polar(t, m.R(27, 42)), m.R(5, 8.5f))); }
        foreach (var (p, h) in palms)
        {
            float b = m.R(-1.2f, 1.2f); var top = p + new Vector3(b, h, b * .4f); m.Loft(new[] { p, p + new Vector3(b * .25f, h * .4f, 0), p + new Vector3(b * .6f, h * .75f, b * .2f), top }, new Vector2[] { new(.34f, .34f), new(.22f, .22f), new(.18f, .18f), new(.15f, .15f) }, 9, (t, _) => F.Hex(0x5a5048) * (Mathf.PosMod(t * 14, 1) < .5f ? 1 : .75f));
            for (int i = 0; i < 11; i++) { float a = i / 11f * Mathf.Tau, l = m.R(2.4f, 3.4f), up = m.R(.2f, .9f); var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var s = new Vector3(d.Z, 0, -d.X); for (int side = -1; side <= 1; side += 2) { int sd = side; m.Sheet(1, 12, (u, v) => { if (sd < 0) u = 1 - u; float k = u * sd; return top + d * (l * v) + Vector3.Up * (up * Mathf.Sin(v * 2.2f) - 1.9f * v * v) + (s * k * .5f + Vector3.Down * Math.Abs(k) * .34f) * Mathf.Sin(Math.Min(1, v * 1.05f) * 3f) * (Mathf.PosMod(v * 12, 1) < .5f ? 1 : .72f); }, (_, v) => F.Hex(0x2f6a5a).Lerp(F.Hex(0x7fae7a), v)); } }
        }
        Boulders(m, 30, 18.8f, 44, 0x76828f, .4f, 1.6f, 0xb3a88f); for (int i = 0; i < 4; i++) Lantern(m, Polar(i * Mathf.Pi / 2 + .4f, 18.4f), i, 0x76828f, 0x8fd0ff); Grass(420, 18.5f, 36, 0x3a4a3c, 0x9aa87a, new(.6f, .5f)); Fireflies(new Color(.6f, .85f, 1), 40);
    }

    private void Glacier(F m)
    {
        Color lo = F.Hex(0x3f8fc0), hi = F.Hex(0xe4f7ff);
        for (int i = 0; i < 30; i++) { float t = i / 30f * Mathf.Tau + m.R(-.06f, .06f); var p = Polar(t, m.R(19, 24)); int k = 3 + m.Rng.Next(4); for (int j = 0; j < k; j++) { var ax = new Vector3(m.R(-.5f, .5f), 1, m.R(-.5f, .5f)) + p.Normalized() * .3f; m.Crystal(p + new Vector3(m.R(-.8f, .8f), -.3f, m.R(-.8f, .8f)), ax, m.R(1.2f, 4.6f), m.R(.25f, .7f), lo, hi, 5 + m.Rng.Next(3)); } }
        // layered ice cliffs
        for (int i = 0; i < 20; i++) { float t = i / 20f * Mathf.Tau, h = m.R(7, 15); m.At(Polar(t, m.R(38, 46)), m => { for (int k = 0; k < 4; k++) m.Rock(new(m.R(-2, 2), h * (.08f + k * .2f), m.R(-1, 1)), new(m.R(6, 9), h * .34f, m.R(3.4f, 5.4f)), (p, n) => n.Y > .5f ? F.Hex(0xd6e6f2) : lo.Lerp(hi, .25f + k * .16f + .15f * n.X), 2, 12, .06f); }, t); }
        for (int i = 0; i < 24; i++)
        {
            var p = Polar(m.R(0, Mathf.Tau), m.R(25, 36)); float s = m.R(1.6f, 3.2f); m.Tube(new[] { p, p + new Vector3(0, s * 1.2f, 0) }, new[] { .16f * s, .1f * s }, 7, F.Hex(0x4a3a38)); // snow-loaded firs: drooping tiers of boughs
            for (int k = 0; k < 5; k++) { float y = s * (.55f + k * .52f), r = s * (1.02f - k * .19f); for (int b = 0; b < 9; b++) { float a = b / 9f * Mathf.Tau + k * .35f; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var sd = new Vector3(d.Z, 0, -d.X); m.Sheet(4, 4, (u, v) => p + new Vector3(0, y + s * .46f * (1 - v) - .22f * r * v * v, 0) + d * (r * v) + sd * ((.5f - u) * 2 * r * .42f * v * (1.15f - v * .45f)) + Vector3.Down * (Math.Abs(u - .5f) * .34f * r * v), (u, v) => v > .42f + .3f * Math.Abs(u - .5f) ? F.Hex(0xc8dcea) : F.Hex(0x2f5a5c)); } }
        }
        Boulders(m, 34, 18.7f, 40, 0x6d8ba6, .4f, 1.8f, 0xd0e2ee); Grass(260, 18.5f, 34, 0xc8dcea, 0xffffff, new(.9f, .3f), 2); Fireflies(new Color(.95f, .98f, 1), 90, true);
    }

    private void Lake(F m)
    {
        _water = Res.Mat("Arena/lake_water", ("moon_dir", new Vector3(-.22f, .3f, 1))); var w = new MeshInstance3D { Name = "Water", Mesh = new PlaneMesh { Size = new(260, 260) }, Position = new(0, WaterLevel, 0), MaterialOverride = _water, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = 1u << 9 }; AddChild(w);
        for (int i = 0; i < 44; i++) { float t = i / 44f * Mathf.Tau + m.R(-.04f, .04f), s = m.R(.45f, 1.0f); m.Rock(Polar(t, 17.5f + m.R(-.1f, .5f), -.25f), new(s * 1.3f, s * .62f, s), (p, n) => n.Y > .6f ? F.Hex(0x55706a) : Jit(m, 0x5d6080, .08f), 2, 9); }
        void Maple(Vector3 at, float s, System.Collections.Generic.List<Vector3> c) { m.Rock(at + new Vector3(0, -.5f, 0), new(3.4f * s, 1.1f, 3.0f * s), (p, n) => n.Y > .5f ? F.Hex(0x3f5c58) : F.Hex(0x4b4d6e), 3, 12, .06f); Tree(m, c, at + new Vector3(0, .35f, 0), s * 1.3f, 0x3a2c40); }
        var crowns = new System.Collections.Generic.List<Vector3>(); for (int i = 0; i < 9; i++) Maple(Polar(i / 9f * Mathf.Tau + .35f + m.R(-.1f, .1f), m.R(25, 38)), m.R(1, 1.7f), crowns); Crowns(crowns, 0x4a2c6a, 0xc88ad0, 1.6f, 2.0f);
        // plank bridge to a moon-viewing pavilion
        for (int i = 0; i < 22; i++) m.Block(new(0, .02f, 18 + i * .62f), new(2.3f, .1f, .54f), Jit(m, 0x5c4858), .03f, .015f); foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 8; i++) m.Loft(new Vector3[] { new(s * 1.2f, -.8f, 18 + i * 1.9f), new(s * 1.2f, .95f, 18 + i * 1.9f), new(s * 1.2f, 1.06f, 18 + i * 1.9f) }, new Vector2[] { new(.1f, .1f), new(.09f, .09f), new(.03f, .03f) }, 8, (_, _) => F.Hex(0x8c3a4a)); m.Block(new(s * 1.2f, .8f, 24.7f), new(.09f, .09f, 13.6f), F.Hex(0x8c3a4a), .02f); }
        m.At(new(0, 0, 36), m => { m.Block(new(0, .0f, 0), new(8.4f, .5f, 8.4f), F.Hex(0x5f5a78), .1f); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) m.Loft(new Vector3[] { new(a * 3.2f, .2f, b * 3.2f), new(a * 3.2f, 4, b * 3.2f) }, new Vector2[] { new(.2f, .2f), new(.17f, .17f) }, 10, (_, _) => F.Hex(0x8c3a4a)); m.Block(new(0, 3.9f, 0), new(7.2f, .3f, 7.2f), F.Hex(0x6a2e40), .05f); Roof(m, 4, 10.4f, 10.4f, 2.4f, F.Hex(0x2c2a4c), F.Hex(0x6a2e40)); m.Lit = 0; foreach (int a in new[] { -1, 1 }) m.Loft(new Vector3[] { new(a * 2.6f, 2.7f, -3.2f), new(a * 2.6f, 3.0f, -3.2f), new(a * 2.6f, 3.3f, -3.2f) }, new Vector2[] { new(.16f, .16f), new(.27f, .27f), new(.16f, .16f) }, 10, (_, _) => F.Hex(0xffb070)); m.Lit = 1; });
        for (int i = 0; i < 46; i++) { var p = Polar(m.R(0, Mathf.Tau), m.R(19.2f, 31), WaterLevel + .015f); float r = m.R(.25f, .6f), a = m.R(0, 6); m.Sheet(14, 2, (u, v) => p + new Vector3(Mathf.Cos(a + u * 5.7f) * r * v, .015f * v, Mathf.Sin(a + u * 5.7f) * r * v), (_, v) => F.Hex(0x2f6a5c).Lerp(F.Hex(0x58907a), v)); if (i % 4 == 0) for (int k = 0; k < 10; k++) { float b = k / 10f * Mathf.Tau, tl = k % 2 == 0 ? .5f : 1.0f; var d = new Vector3(Mathf.Sin(b), tl, Mathf.Cos(b)).Normalized(); var sd = new Vector3(d.Z, 0, -d.X).Normalized(); m.Lit = .4f; m.Sheet(2, 4, (u, v) => p + new Vector3(0, .05f, 0) + d * (.24f * v) + sd * ((u - .5f) * .15f * Mathf.Sin(v * 2.9f + .15f)), (_, v) => F.Hex(0xc06ab0).Lerp(F.Hex(0xffe4f6), v) * .35f); m.Lit = 1; } }
        for (int i = 0; i < 5; i++) Lantern(m, Polar(i / 5f * Mathf.Tau + .63f, 16.9f), i, 0x6d7092, 0xa8b8ff); Grass(500, 16.9f, 18.2f, 0x2a4448, 0x7fa09a, new(.4f, .55f)); Fireflies(new Color(.7f, .8f, 1), 70);
    }

    /// <summary>Slow ambient motes: fireflies, dust, or snow.</summary>
    private void Fireflies(Color c, int count, bool snow = false)
    {
        var p = new GpuParticles3D { Amount = count * (snow ? 4 : 1), Lifetime = snow ? 9 : 7, Preprocess = 8, VisibilityAabb = new(new(-30, -2, -30), new(60, 18, 60)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        p.ProcessMaterial = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new(24, snow ? 1 : 2.5f, 24), EmissionShapeOffset = new(0, snow ? 11 : 2, 0), Gravity = new(.25f, snow ? -1.1f : .02f, .1f), InitialVelocityMin = .1f, InitialVelocityMax = .5f, Spread = 180, TurbulenceEnabled = true, TurbulenceNoiseStrength = .6f, TurbulenceNoiseScale = 3, ScaleMin = .5f, ScaleMax = 1.4f, Color = c };
        var g = new GradientTexture2D { Width = 32, Height = 32, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(.5f, .5f), FillTo = new(.5f, 0), Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 1f } } };
        p.DrawPass1 = new QuadMesh { Size = Vector2.One * (snow ? .07f : .09f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = snow ? BaseMaterial3D.BlendModeEnum.Mix : BaseMaterial3D.BlendModeEnum.Add, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, VertexColorUseAsAlbedo = true, AlbedoTexture = g, AlbedoColor = new Color(snow ? 1 : 2.2f, snow ? 1 : 2.2f, snow ? 1 : 2.2f), DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelAlpha, DistanceFadeMinDistance = 1, DistanceFadeMaxDistance = 4 } };
        _details.AddChild(p);
    }
}
