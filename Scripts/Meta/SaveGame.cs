using System;
using System.Collections.Generic;
using System.Linq;
using Duskbreaker.Combat;
using Duskbreaker.View;
using Godot;

namespace Duskbreaker.Meta;

/// <summary>What a finished match hands to progression.</summary>
public sealed record MatchReport(bool Won, MatchStats Stats, float HealthLeft, bool Flawless, int SurvivalWins = 0, bool TournamentWon = false);
public sealed record MatchReward(string Rank, int Xp, int Shards, int LevelsGained, List<string> MissionsDone, List<string> Feats);

/// <summary>Progress in user://save.json: Ninja Rank, Dusk Shards, colours, missions, records.</summary>
public static class SaveGame
{
    public const string Path = "user://save.json";
    public static int Xp, Shards, Wins, Losses, BestSurvival, BestCombo, Titles;
    public static bool EclipseUnlocked;
    /// <summary>Owned palettes per fighter as bits; the original is always owned.</summary>
    public static int[] Palettes = new int[7], Worn = new int[7], FighterWins = new int[7];
    public static readonly HashSet<int> SeenUltimates = new();
    public static readonly HashSet<int> Lessons = new();
    public static readonly int[] Active = { 0, 1, 2 }, Progress = new int[3];
    private static int _next = 3;

    // ---------------------------------------------------------------- missions
    /// <param name="Best">the best single value counts instead of the total</param>
    public sealed record Mission(string Key, int Goal, int Reward, Func<MatchReport, int> Count, bool Best = false);
    public static readonly Mission[] Missions =
    {
        new("m0", 3, 40, r => r.Stats.Parries), new("m1", 5, 40, r => r.Stats.Counters), new("m2", 3, 40, r => r.Stats.GuardBreaks), new("m3", 20, 50, r => r.Stats.BestCombo, true), new("m4", 3, 50, r => r.Won ? 1 : 0),
        new("m5", 1, 45, r => r.Won && RankOf(r) is "S" or "SS" ? 1 : 0), new("m6", 1, 40, r => r.Stats.UltimateKo ? 1 : 0), new("m7", 2, 45, r => r.Stats.ClashWins), new("m8", 1, 50, r => r.Won && r.HealthLeft >= .9f ? 1 : 0), new("m9", 3, 50, r => r.SurvivalWins),
    };

    // ---------------------------------------------------------------- levels
    public static int Need(int level) => 80 + 40 * (level - 1);
    public static (int Level, int Into, int Need) LevelOf(int xp) { int l = 1; while (xp >= Need(l)) { xp -= Need(l); l++; } return (l, xp, Need(l)); }
    public static int Level => LevelOf(Xp).Level;
    public static string TitleKey(int level) => $"nr{Math.Min(5, (level - 1) / 4)}";

    public static string RankOf(MatchReport r)
    {
        var s = r.Stats; float p = r.HealthLeft * 40 + Math.Min(30, s.BestCombo) + Math.Min(15, s.Parries * 5 + s.Counters * 3) + (s.UltimateKo ? 10 : 0) + Math.Min(10, s.GuardBreaks * 4 + s.ClashWins * 4) - Math.Min(12, s.HitsTaken * .2f);
        return !r.Won || p < 34 ? "B" : p < 52 ? "A" : p < 72 ? "S" : "SS";
    }

    public static MatchReward Settle(MatchReport r)
    {
        string rank = RankOf(r); float k = rank switch { "B" => 1, "A" => 1.25f, "S" => 1.5f, _ => 2 }; int before = Level, best = r.Stats.BestCombo;
        int xp = Mathf.RoundToInt((r.Won ? 60 : 20) * k + Math.Min(40, best) * 1.5f), shards = Mathf.RoundToInt((r.Won ? 12 : 4) * k + best / 4f) + (r.TournamentWon ? 60 : 0); var done = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            var m = Missions[Active[i]]; int n = m.Count(r); Progress[i] = m.Best ? Math.Max(Progress[i], n) : Progress[i] + n; if (Progress[i] < m.Goal) continue;
            shards += m.Reward; done.Add(m.Key); do { Active[i] = _next; _next = (_next + 1) % Missions.Length; } while (Active.Where((_, j) => j != i).Contains(Active[i])); Progress[i] = 0;
        }
        Xp += xp; Shards += shards; BestCombo = Math.Max(BestCombo, best); if (r.Won) Wins++; else Losses++; if (r.TournamentWon) { Titles++; EclipseUnlocked = true; }
        var feats = new List<string>(); if (r.Won && r.Flawless) feats.Add("flw"); if (r.Stats.UltimateKo) feats.Add("ulko"); if (r.Stats.Parries >= 3) feats.Add("h_pa"); if (best >= 35) feats.Add("rk3"); else if (best >= 20) feats.Add("rk2"); else if (best >= 10) feats.Add("rk1"); if (r.Stats.GuardBreaks >= 2) feats.Add("h_gb");
        Save(); return new(rank, xp, shards, Level - before, done, feats);
    }

    // ---------------------------------------------------------------- colours
    public static bool Owns(int fighter, int palette) => palette == 0 || (palette == 3 ? Level >= Palette.All[3].Level : palette == 4 ? EclipseUnlocked : (Palettes[fighter] & 1 << palette) != 0);
    public static bool Buy(int fighter, int palette) { int price = Palette.All[palette].Price; if (Owns(fighter, palette) || price == 0 || Shards < price) return false; Shards -= price; Palettes[fighter] |= 1 << palette; Save(); return true; }
    public static bool Unlocked(int fighter) => fighter != FighterDef.EclipseIndex || EclipseUnlocked;

    // ---------------------------------------------------------------- file
    public static void Load()
    {
        if (!FileAccess.FileExists(Path)) return;
        using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Read); if (f == null || Json.ParseString(f.GetAsText()).Obj is not Godot.Collections.Dictionary d)
        {
            GD.PushWarning("save.json is damaged; it is kept as save.broken.json"); f?.Close(); DirAccess.CopyAbsolute(Path, "user://save.broken.json"); return; // never overwrite progress that might be recoverable
        }
        int I(string k) => d.TryGetValue(k, out var v) ? Math.Max(0, v.AsInt32()) : 0; int[] A(string k, int n) { var r = new int[n]; if (d.TryGetValue(k, out var v) && v.Obj is Godot.Collections.Array a) for (int i = 0; i < Math.Min(n, a.Count); i++) r[i] = Math.Max(0, a[i].AsInt32()); return r; }
        (Xp, Shards, Wins, Losses, BestSurvival, BestCombo, Titles) = (I("xp"), I("shards"), I("wins"), I("losses"), I("best_survival"), I("best_combo"), I("titles")); EclipseUnlocked = I("eclipse") == 1; Palettes = A("palettes", 7); Worn = A("worn", 7); FighterWins = A("fighter_wins", 7);
        for (int i = 0; i < 7; i++) if (Worn[i] > 4 || !Owns(i, Worn[i])) Worn[i] = 0;
        SeenUltimates.UnionWith(Bits(I("seen_ultimates"))); Lessons.UnionWith(Bits(I("lessons"))); var act = A("missions", 3); if (act.Distinct().Count() == 3 && act.All(m => m < Missions.Length)) { act.CopyTo(Active, 0); A("mission_progress", 3).CopyTo(Progress, 0); _next = I("next_mission") % Missions.Length; }
    }

    private static IEnumerable<int> Bits(int v) { for (int i = 0; i < 31; i++) if ((v >> i & 1) != 0) yield return i; }

    public static void Save()
    {
        var d = new Godot.Collections.Dictionary { ["version"] = 1, ["xp"] = Xp, ["shards"] = Shards, ["wins"] = Wins, ["losses"] = Losses, ["best_survival"] = BestSurvival, ["best_combo"] = BestCombo, ["titles"] = Titles, ["eclipse"] = EclipseUnlocked ? 1 : 0, ["palettes"] = Palettes, ["worn"] = Worn, ["fighter_wins"] = FighterWins, ["seen_ultimates"] = SeenUltimates.Sum(i => 1 << i), ["lessons"] = Lessons.Sum(i => 1 << i), ["missions"] = Active, ["mission_progress"] = Progress, ["next_mission"] = _next };
        // write beside the old file, then swap, so a crash cannot leave half a save
        using (var f = FileAccess.Open(Path + ".new", FileAccess.ModeFlags.Write)) { if (f == null) { GD.PushWarning($"save failed: {FileAccess.GetOpenError()}"); return; } f.StoreString(Json.Stringify(d, "  ")); }
        DirAccess.RenameAbsolute(Path + ".new", Path);
    }
}
