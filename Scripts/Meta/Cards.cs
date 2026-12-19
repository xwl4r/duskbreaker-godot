using System;
using System.Collections.Generic;
using System.Linq;
using Duskbreaker.Combat;

namespace Duskbreaker.Meta;

/// <summary>The ten survival upgrade cards. Text keys are cd0..cd9 and cd0d..cd9d.</summary>
public static class Cards
{
    public const int Count = 10, SecondWind = 2;
    public static readonly string[] Symbols = { "✦", "印", "♥", "↺", "⚔", "☾", "⇄", "◈", "»", "炎" };

    public static void Apply(int card, BuffSet b)
    {
        switch (card)
        {
            case 0: b.ChakraRate *= 1.25f; break;
            case 1: b.Jutsu *= 1.3f; break;
            case 3: b.MaxSubs = Math.Min(8, b.MaxSubs + 1); break;
            case 4: b.Attack *= 1.15f; break;
            case 5: b.Leech += .05f; break;
            case 6: b.AssistCooldown *= .65f; break;
            case 7: b.IronParry = true; break;
            case 8: b.FreeDash = true; break;
            case 9: b.Attack *= 1.3f; b.MaxHp *= .85f; break;
        }
    }

    /// <summary>Three different cards; one-time cards are not offered again.</summary>
    public static int[] Draw(IReadOnlyCollection<int> held, Random rng) => Enumerable.Range(0, Count).Where(c => c is not (7 or 8) || !held.Contains(c)).OrderBy(_ => rng.Next()).Take(3).ToArray();
}
