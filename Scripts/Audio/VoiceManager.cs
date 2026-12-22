using System;
using System.Collections.Generic;
using Duskbreaker.Combat;
using Godot;

namespace Duskbreaker.Audio;

/// <summary>Japanese battle cries. One mouth per side: a line is only cut off by a more important one, and grunts are thinned out.</summary>
public partial class VoiceManager : Node
{
    public enum Priority { Grunt, Attack, Skill, Story }
    /// <summary>Clips every fighter must have in res://audio/vo/&lt;fighter&gt;/.</summary>
    public static readonly string[] Clips = { "atk_light_1", "atk_light_2", "atk_light_3", "atk_light_4", "atk_heavy_1", "atk_heavy_2", "atk_heavy_3", "tilt", "hurt_1", "hurt_2", "hurt_3", "parry_counter", "jutsu", "ult_start", "ult_finish", "awakening", "win", "ko", "intro", "dodge", "assist", "win_2", "low_hp" };
    public static VoiceManager? Instance { get; private set; }
    public static string Path(string fighter, string clip) => $"res://audio/vo/{fighter}/{clip}.ogg";

    private sealed class Mouth { public required AudioStreamPlayer Player; public Priority Level; public ulong Quiet; public readonly Dictionary<string, int> Last = new(); public readonly Dictionary<string, ulong> Cool = new(); public bool Low; }
    private readonly Mouth[] _mouths = new Mouth[2];
    private readonly Random _r = new();

    public override void _Ready() { Instance = this; ProcessMode = ProcessModeEnum.Always; for (int i = 0; i < 2; i++) { var p = new AudioStreamPlayer { Bus = "Voice" }; AddChild(p); _mouths[i] = new Mouth { Player = p }; } }
    public override void _ExitTree() { if (Instance == this) Instance = null; }

    public static bool Say(string fighter, string clip, Priority level, int side = 0) => Instance?.Speak(fighter, clip, level, side) ?? false;

    private bool Speak(string fighter, string clip, Priority level, int side)
    {
        var m = _mouths[side]; if (m.Player.Playing && level <= m.Level) return false;
        string path = Path(fighter, clip); if (!ResourceLoader.Exists(path)) return false; // an unfinished replacement voice pack stays silent
        m.Player.Stream = GD.Load<AudioStream>(path); m.Level = level; m.Player.Play(); if (level >= Priority.Skill) MusicManager.Instance?.Duck(level == Priority.Story ? 1.6f : .9f); return true;
    }

    private void Vary(Fighter f, string stem, int count, Priority level, float chance, ulong gapMs)
    {
        var m = _mouths[f.Team.Index]; ulong now = Time.GetTicksMsec(); if (now < m.Quiet || _r.NextDouble() > chance) return;
        int last = m.Last.GetValueOrDefault(stem), k = 1 + _r.Next(count); if (k == last) k = k % count + 1; if (Speak(f.Def.Id, $"{stem}_{k}", level, f.Team.Index)) { m.Last[stem] = k; m.Quiet = now + gapMs; }
    }

    /// <summary>A line with its own cooldown, so the fighters do not chatter.</summary>
    private void Once(Fighter f, string clip, Priority level, ulong gapMs)
    {
        var m = _mouths[f.Team.Index]; ulong now = Time.GetTicksMsec(); if (m.Cool.TryGetValue(clip, out ulong t) && now < t) return;
        if (Speak(f.Def.Id, clip, level, f.Team.Index)) m.Cool[clip] = now + gapMs;
    }

    /// <summary>The victory line: one of two, never the same twice in a row.</summary>
    public static void Win(string fighter, int side) { var m = Instance?._mouths[side]; if (m == null) return; int k = m.Last.GetValueOrDefault("win") ^ 1; m.Last["win"] = k; Say(fighter, k == 0 ? "win" : "win_2", Priority.Story, side); }

    public void Hush() { foreach (var m in _mouths) m.Player.Stop(); }

    public void Handle(in CombatEvent e)
    {
        if (e.A is not { } a) return;
        switch (e.Kind)
        {
            case EvKind.Swing:
                if (a.State == FighterState.TiltAttack) Speak(a.Def.Id, "tilt", Priority.Skill, a.Team.Index);
                else if (e.Tier >= ImpactTier.Heavy) Vary(a, "atk_heavy", 3, Priority.Attack, .85f, 500); else Vary(a, "atk_light", 4, Priority.Grunt, .5f, 420); break;
            case EvKind.Hit:
                if (e.B is { } b && b.Team.Health > 0)
                {
                    var m = _mouths[b.Team.Index]; if (b.Team.Health >= .5f) m.Low = false;
                    if (!m.Low && b.Team.Health < .25f) { m.Low = true; if (Speak(b.Def.Id, "low_hp", Priority.Skill, b.Team.Index)) break; }
                    Vary(b, "hurt", 3, Priority.Grunt, e.Tier >= ImpactTier.Heavy ? .9f : .28f, 650);
                }
                break;
            case EvKind.Substitute: Once(a, "dodge", Priority.Attack, 2500); break;
            case EvKind.AssistIn when e.Text != "blink": Once(a, "assist", Priority.Skill, 4000); break;
            case EvKind.CounterTrigger or EvKind.PerfectGuard: Speak(a.Def.Id, "parry_counter", Priority.Skill, a.Team.Index); break;
            case EvKind.JutsuSeal: if (e.Power >= 1) Speak(a.Def.Id, "jutsu", Priority.Skill, a.Team.Index); break;
            case EvKind.AwakenStart or EvKind.PhaseTwo: Speak(a.Def.Id, "awakening", Priority.Story, a.Team.Index); break;
            case EvKind.Ko: if (e.B != null) Speak(e.B.Def.Id, "ko", Priority.Story, e.B.Team.Index); break;
        }
    }
}
