using System;

namespace Duskbreaker.Combat;

public sealed class MatchStats
{
    public int Parries, Counters, GuardBreaks, ClashWins, HitsTaken, BestCombo, Substitutions;
    public float Damage;
    public bool UltimateKo;
}

/// <summary>Everything the leader and partner share: health, chakra, substitutions, combo, team gauge.</summary>
public sealed class Team
{
    public const int SubRegen = 12 * 60, DriveLength = 12 * 60, AssistLength = 15 * 60, SwitchLength = 5 * 60;
    public readonly int Index;
    public Fighter Active = null!;
    public Fighter? Partner;
    public float Health = 1, Chakra = 35, Gauge;
    public int[] SubCooldown = new int[4];
    public int AssistCooldown, SwitchCooldown, DriveLeft, DriveUse, AwakenLeft;
    public bool AwakenUsed;
    public int Combo, ComboGrace, WallSplats;
    public float ComboDamage;
    public BuffSet Buffs = new();
    public MatchStats Stats = new();

    public Team(int index) => Index = index;
    public bool Awakened => AwakenLeft > 0;

    public void ResetRound(float health)
    {
        Health = health; Chakra = 35; SubCooldown = new int[Buffs.MaxSubs]; Gauge = DriveLeft > 0 ? 0 : Gauge * .5f;
        AssistCooldown = SwitchCooldown = DriveLeft = DriveUse = AwakenLeft = 0; AwakenUsed = false; EndCombo();
    }

    public void EndCombo() { Combo = 0; ComboDamage = 0; WallSplats = 0; }

    public int Subs { get { int n = 0; foreach (int c in SubCooldown) if (c == 0) n++; return n; } }

    /// <summary>Uses one substitution bar. Each bar refills on its own 12 s timer.</summary>
    public bool SpendSub()
    {
        for (int i = SubCooldown.Length - 1; i >= 0; i--)
            if (SubCooldown[i] == 0) { SubCooldown[i] = SubRegen; Stats.Substitutions++; return true; }
        return false;
    }

    public bool Spend(float n)
    {
        if (Awakened) n *= .6f;
        if (Chakra < n) return false;
        Chakra -= n; return true;
    }

    public void Gain(float n) => Chakra = Math.Min(100, Chakra + n);

    public void Tick(bool foeReeling)
    {
        for (int i = 0; i < SubCooldown.Length; i++) if (SubCooldown[i] > 0) SubCooldown[i]--;
        if (AssistCooldown > 0) AssistCooldown--;
        if (SwitchCooldown > 0) SwitchCooldown--;
        if (DriveUse > 0) DriveUse--;
        if (DriveLeft > 0) { DriveLeft--; Gauge = 100f * DriveLeft / DriveLength; }
        if (foeReeling) ComboGrace = 14; else if (Combo > 0 && --ComboGrace <= 0) EndCombo();
    }

    /// <summary>Returns true when the gauge has just filled and Support Drive begins.</summary>
    public bool AddGauge(float n)
    {
        if (DriveLeft > 0 || Partner == null) return false;
        Gauge += n; if (Gauge < 100) return false;
        Gauge = 100; DriveLeft = DriveLength; return true;
    }
}
