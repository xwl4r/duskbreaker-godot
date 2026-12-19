using System;
using System.Collections.Generic;
using Godot;

namespace Duskbreaker.Settings;

public enum QualityPreset { Low, Medium, High, Ultra, Custom }

/// <summary>One row of the graphics page: the i18n keys of its label and choices, and how to read and write it.</summary>
public sealed record GraphicsOption(string LabelKey, string[] Choices, Func<int> Get, Action<int> Set);

/// <summary>Graphics options. Every setter applies live and saves to user://settings.cfg; nothing needs a restart.</summary>
public static class GraphicsSettings
{
    public static event Action? Changed;
    public static readonly int[] FpsChoices = { 30, 60, 90, 120 };
    public static readonly float[] Scales = { .5f, .65f, .75f, .85f, 1f };

    public static QualityPreset Preset { get; private set; } = QualityPreset.High;
    public static int Fps { get; private set; } = 1;
    // advanced, as indexes into their choices
    public static int Scale { get; private set; } = 4;
    public static bool DynamicResolution { get; private set; }
    public static int Shadows { get; private set; } = 3;
    public static int AntiAliasing { get; private set; } = 2;
    public static int Bloom { get; private set; } = 2;
    public static bool Outlines { get; private set; } = true;
    public static int Particles { get; private set; } = 2;
    public static int ArenaDetail { get; private set; } = 2;
    public static int Textures { get; private set; } = 2;
    public static bool Calm { get; private set; }
    public static bool ShowFps { get; private set; }

    //                                        scale dyn  shadow aa bloom outline particles arena textures
    private static readonly int[][] Presets = { new[] { 1, 1, 1, 0, 0, 0, 0, 0, 0 }, new[] { 2, 1, 2, 1, 1, 1, 1, 1, 1 }, new[] { 4, 0, 3, 2, 2, 1, 2, 1, 2 }, new[] { 4, 0, 4, 3, 2, 1, 3, 2, 2 } };

    /// <summary>Particle count multiplier and trail lengths follow the VFX density.</summary>
    public static float Density => Particles switch { 0 => .35f, 1 => .65f, 2 => 1, _ => 1.5f };
    public static int Ghosts => Particles switch { 0 => 0, 1 => 2, 2 => 5, _ => 8 };
    /// <summary>1 normally, lower in calm mode: scales shake, flashes and slow zooms.</summary>
    public static float Motion => Calm ? .25f : 1;

    public static readonly GraphicsOption[] Advanced =
    {
        new("g_scale", new[] { "50%", "65%", "75%", "85%", "100%" }, () => Scale, v => Edit(() => Scale = v)),
        new("g_dyn", new[] { "off", "on" }, () => DynamicResolution ? 1 : 0, v => Edit(() => DynamicResolution = v == 1)),
        new("g_shadow", new[] { "off", "g_low", "g_med", "g_high", "g_ultra" }, () => Shadows, v => Edit(() => Shadows = v)),
        new("g_aa", new[] { "off", "FXAA", "MSAA 2x", "MSAA 4x" }, () => AntiAliasing, v => Edit(() => AntiAliasing = v)),
        new("g_bloom", new[] { "off", "g_low", "g_high" }, () => Bloom, v => Edit(() => Bloom = v)),
        new("g_outline", new[] { "off", "on" }, () => Outlines ? 1 : 0, v => Edit(() => Outlines = v == 1)),
        new("g_vfx", new[] { "g_low", "g_med", "g_high", "g_ultra" }, () => Particles, v => Edit(() => Particles = v)),
        new("g_arena", new[] { "off", "g_low", "g_high" }, () => ArenaDetail, v => Edit(() => ArenaDetail = v)),
        new("g_tex", new[] { "g_low", "g_med", "g_high" }, () => Textures, v => Edit(() => Textures = v)),
        new("g_calm", new[] { "g_full", "g_reduced" }, () => Calm ? 1 : 0, v => { Calm = v == 1; Commit(); }),
        new("g_fps", new[] { "off", "on" }, () => ShowFps ? 1 : 0, v => { ShowFps = v == 1; Commit(); }),
    };

    // a manual quality edit turns the preset into Custom
    private static void Edit(Action set) { set(); Preset = QualityPreset.Custom; Commit(); }

    public static void SetPreset(QualityPreset p)
    {
        if (p != QualityPreset.Custom) Use(Presets[(int)p]);
        Preset = p; Commit();
    }

    public static void SetFps(int index) { Fps = Math.Clamp(index, 0, FpsChoices.Length - 1); Commit(); }

    private static void Use(IReadOnlyList<int> v) =>
        (Scale, DynamicResolution, Shadows, AntiAliasing, Bloom, Outlines, Particles, ArenaDetail, Textures) = (v[0], v[1] == 1, v[2], v[3], v[4], v[5] == 1, v[6], v[7], v[8]);

    private static void Commit() { Save(); Apply(); }

    private static Viewport? _viewport;
    private static float _dynamic = 1, _average = 1 / 60f, _since;

    public static void Attach(Viewport v) { _viewport = v; Apply(); }

    public static void Apply()
    {
        Engine.MaxFps = FpsChoices[Fps]; if (_viewport is not { } v || !GodotObject.IsInstanceValid(v)) { Changed?.Invoke(); return; }
        // vsync would hold 90 and 120 on a 60 Hz desktop screen; mailbox keeps tearing away
        DisplayServer.WindowSetVsyncMode(FpsChoices[Fps] > 60 ? DisplayServer.VSyncMode.Mailbox : DisplayServer.VSyncMode.Enabled);
        _dynamic = 1; v.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear; v.Scaling3DScale = Scales[Scale];
        v.Msaa3D = AntiAliasing switch { 2 => Viewport.Msaa.Msaa2X, 3 => Viewport.Msaa.Msaa4X, _ => Viewport.Msaa.Disabled }; v.ScreenSpaceAA = AntiAliasing == 1 ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
        // shortcut: lower texture quality biases mip selection, which saves bandwidth but not memory; ship half-size atlases if a 3 GB phone needs it
        v.TextureMipmapBias = Textures switch { 0 => 1.6f, 1 => .7f, _ => 0 };
        RenderingServer.DirectionalShadowAtlasSetSize(Shadows switch { 1 => 1024, 2 => 2048, 3 => 3072, 4 => 4096, _ => 256 }, true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(Shadows switch { 4 => RenderingServer.ShadowQuality.SoftMedium, 3 => RenderingServer.ShadowQuality.SoftLow, 2 => RenderingServer.ShadowQuality.SoftVeryLow, _ => RenderingServer.ShadowQuality.Hard });
        Changed?.Invoke();
    }

    /// <summary>Dynamic resolution: drops the 3D scale when frames run long and raises it again when there is room.</summary>
    public static void Tick(double delta)
    {
        if (!DynamicResolution || _viewport == null) return;
        _average = Mathf.Lerp(_average, (float)delta, .05f); _since += (float)delta; if (_since < .5f) return;
        _since = 0; float budget = 1f / FpsChoices[Fps], next = Math.Clamp(_dynamic + (_average > budget * 1.12f ? -.08f : _average < budget * 1.03f ? .04f : 0), .6f, 1);
        if (Math.Abs(next - _dynamic) < .001f) return;
        _dynamic = next; _viewport.Scaling3DScale = Math.Max(.4f, Scales[Scale] * _dynamic);
    }

    public static void Load()
    {
        var c = GameSettings.File; var s = "graphics";
        int I(string k, int d, int max) => Math.Clamp(c.GetValue(s, k, d).AsInt32(), 0, max);
        bool mobile = OS.HasFeature("mobile"); Preset = (QualityPreset)I("preset", mobile ? 2 : 1, 4); Use(Presets[Math.Min(3, (int)Preset)]);
        Fps = I("fps", 1, 3); Calm = I("calm", 0, 1) == 1; ShowFps = I("show_fps", 0, 1) == 1;
        if (Preset == QualityPreset.Custom) Use(new[] { I("scale", 4, 4), I("dynamic", 0, 1), I("shadows", 3, 4), I("aa", 2, 3), I("bloom", 2, 2), I("outlines", 1, 1), I("particles", 2, 3), I("arena", 1, 2), I("textures", 2, 2) });
    }

    private static void Save()
    {
        var c = GameSettings.File; foreach (var (k, v) in new[] { ("preset", (int)Preset), ("fps", Fps), ("scale", Scale), ("dynamic", DynamicResolution ? 1 : 0), ("shadows", Shadows), ("aa", AntiAliasing), ("bloom", Bloom), ("outlines", Outlines ? 1 : 0), ("particles", Particles), ("arena", ArenaDetail), ("textures", Textures), ("calm", Calm ? 1 : 0), ("show_fps", ShowFps ? 1 : 0) }) c.SetValue("graphics", k, v);
        GameSettings.Save();
    }
}
