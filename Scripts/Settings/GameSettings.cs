using System;
using Godot;

namespace Duskbreaker.Settings;

/// <summary>The settings file (user://settings.cfg) and everything in it that is not graphics: volumes, language, controls, match rules.</summary>
public static class GameSettings
{
    public const string Path = "user://settings.cfg";
    public static readonly ConfigFile File = new();
    public static readonly string[] Buses = { "Master", "Music", "SFX", "Voice" };
    public static event Action? Changed;

    public static string Language = "en";
    public static float[] Volumes = { 1, .8f, .9f, 1 };
    public static int TouchMode, TouchSize = 1; // 0 simple, 1 pro; small, normal, large
    public static bool Vibration = true, UltimateMash = true, BestOfThree = true;

    public static void Load()
    {
        File.Load(Path); // a missing file just means defaults
        Language = File.GetValue("game", "language", Core.Loc.Guess()).AsString(); TouchMode = File.GetValue("game", "touch_mode", 0).AsInt32(); TouchSize = Math.Clamp(File.GetValue("game", "touch_size", 1).AsInt32(), 0, 2);
        Vibration = File.GetValue("game", "vibration", true).AsBool(); UltimateMash = File.GetValue("game", "mash", true).AsBool(); BestOfThree = File.GetValue("game", "best_of_three", true).AsBool();
        for (int i = 0; i < 4; i++) Volumes[i] = Mathf.Clamp(File.GetValue("audio", Buses[i].ToLower(), Volumes[i]).AsSingle(), 0, 1);
        GraphicsSettings.Load(); ApplyVolumes();
    }

    public static void Commit()
    {
        File.SetValue("game", "language", Language); File.SetValue("game", "touch_mode", TouchMode); File.SetValue("game", "touch_size", TouchSize); File.SetValue("game", "vibration", Vibration); File.SetValue("game", "mash", UltimateMash); File.SetValue("game", "best_of_three", BestOfThree);
        for (int i = 0; i < 4; i++) File.SetValue("audio", Buses[i].ToLower(), Volumes[i]);
        Save(); ApplyVolumes(); Changed?.Invoke();
    }

    public static void Save() { var e = File.Save(Path); if (e != Error.Ok) GD.PushWarning($"settings not saved: {e}"); }

    public static void ApplyVolumes()
    {
        for (int i = 0; i < 4; i++) { int b = AudioServer.GetBusIndex(Buses[i]); if (b < 0) continue; AudioServer.SetBusVolumeDb(b, Mathf.LinearToDb(Math.Max(.0001f, Volumes[i] * Volumes[i]))); AudioServer.SetBusMute(b, Volumes[i] < .005f); }
    }
}
