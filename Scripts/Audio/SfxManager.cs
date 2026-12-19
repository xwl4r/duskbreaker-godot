using System;
using System.Collections.Generic;
using Duskbreaker.Combat;
using Godot;

namespace Duskbreaker.Audio;

/// <summary>Sound effects. Each bank is an AudioStreamRandomizer that never plays the same take twice in a row; hits climb in pitch with the combo.</summary>
public partial class SfxManager : Node
{
    private const int Voices = 20;
    public static SfxManager? Instance { get; private set; }
    private static readonly Dictionary<string, AudioStreamRandomizer> Banks = new();
    /// <summary>Takes per bank, as written by tools/gen_sfx.py.</summary>
    public static readonly (string Name, int Takes)[] Catalog =
    {
        ("hit_light", 6), ("hit_medium", 6), ("hit_heavy", 6), ("hit_blade", 6), ("hit_kick", 5), ("hit_finisher", 4), ("guard_block", 5), ("perfect_parry", 4), ("guard_break", 3), ("counter_trigger", 3), ("wall_splat", 3), ("ko_impact", 2),
        ("dash", 4), ("ninja_move", 4), ("jump_land", 4), ("step", 4), ("substitution", 3), ("clash", 3), ("shuriken", 3), ("chakra_charge", 1), ("sand", 3), ("fire", 3), ("ice_crystal_shatter", 3), ("shadow_slash", 3), ("lightning", 3), ("wind_cyclone", 3), ("eclipse_void", 3),
        ("sword_sheathe", 1), ("awaken", 1), ("ult_charge", 1), ("whoosh_light", 5), ("whoosh_heavy", 4), ("whoosh_blade", 4), ("ui_move", 1), ("ui_select", 1), ("ui_back", 1), ("ui_toggle", 1), ("ui_error", 1), ("ui_start", 1), ("ui_rank", 1), ("ui_gong", 1),
    };

    private readonly AudioStreamPlayer[] _pool = new AudioStreamPlayer[Voices];
    private readonly ulong[] _started = new ulong[Voices];
    private readonly Dictionary<string, ulong> _last = new();
    private readonly AudioStreamPlayer[] _charge = new AudioStreamPlayer[2];

    public override void _Ready()
    {
        Instance = this; ProcessMode = ProcessModeEnum.Always;
        foreach (var (name, takes) in Catalog)
        {
            if (Banks.ContainsKey(name)) continue;
            var r = new AudioStreamRandomizer { PlaybackMode = AudioStreamRandomizer.PlaybackModeEnum.RandomNoRepeats, RandomPitch = takes > 1 ? 1.05f : 1, RandomVolumeOffsetDb = takes > 1 ? 1.2f : 0 };
            for (int i = 1; i <= takes; i++) r.AddStream(-1, GD.Load<AudioStream>(Path(name, i))); Banks[name] = r;
        }
        for (int i = 0; i < Voices; i++) AddChild(_pool[i] = new AudioStreamPlayer { Bus = "SFX" });
        for (int i = 0; i < 2; i++) AddChild(_charge[i] = new AudioStreamPlayer { Bus = "SFX", Stream = Banks["chakra_charge"], VolumeDb = -7 });
    }

    public override void _ExitTree() { if (Instance == this) Instance = null; }
    public static string Path(string bank, int take) => $"res://audio/sfx/{bank}_{take}.wav";

    public static void Play(string bank, float db = 0, float pitch = 1) => Instance?.Start(bank, db, pitch);

    private void Start(string bank, float db, float pitch)
    {
        if (bank.Length == 0) return; // moves without an element have no element layer
        ulong now = Time.GetTicksMsec(); if (_last.TryGetValue(bank, out ulong t) && now - t < 28) return; _last[bank] = now; // two copies in one frame only get louder
        int k = 0; for (int i = 0; i < Voices; i++) { if (!_pool[i].Playing) { k = i; break; } if (_started[i] < _started[k]) k = i; }
        var p = _pool[k]; p.Stream = Banks[bank]; p.VolumeDb = db; p.PitchScale = Mathf.Clamp(pitch, .4f, 2.2f); p.Play(); _started[k] = now;
    }

    public void Charging(int team, bool on) { var p = _charge[team]; if (on && !p.Playing) { p.PitchScale = .9f; p.Play(); } else if (!on && p.Playing) p.Stop(); if (on) p.PitchScale = Math.Min(1.5f, p.PitchScale + .004f); }
    public void Quiet() { Charging(0, false); Charging(1, false); }

    public static string ElementBank(MoveFx fx) => fx switch { MoveFx.Sand => "sand", MoveFx.Fire => "fire", MoveFx.Ice => "ice_crystal_shatter", MoveFx.Shadow => "shadow_slash", MoveFx.Lightning => "lightning", MoveFx.Wind => "wind_cyclone", MoveFx.Void => "eclipse_void", _ => "" };

    public void Handle(in CombatEvent e)
    {
        switch (e.Kind)
        {
            case EvKind.Hit:
                var m = e.Move!; float climb = 1 + Math.Min(24, e.A!.Team.Combo) * .011f;
                string bank = e.Tier switch { ImpactTier.Finisher => "hit_finisher", ImpactTier.Heavy => "hit_heavy", _ => m.Sound switch { HitSound.Blade => "hit_blade", HitSound.Kick => "hit_kick", _ => e.Tier == ImpactTier.Medium ? "hit_medium" : "hit_light" } };
                Start(bank, e.Tier switch { ImpactTier.Light => -3, ImpactTier.Medium => -1.5f, _ => 0 }, climb); if (e.Tier >= ImpactTier.Heavy && m.Sound != HitSound.Punch) Start(m.Sound == HitSound.Blade ? "hit_blade" : "hit_kick", -3, climb * .9f);
                if (m.Fx != MoveFx.None) Start(ElementBank(m.Fx), e.Tier == ImpactTier.Finisher ? -2 : -6, climb); break;
            case EvKind.Swing: if (e.Move is { } s) { if (s.ImpactTier >= ImpactTier.Heavy) Start("whoosh_heavy", -8, 1); else Start(s.Slash ? "whoosh_blade" : "whoosh_light", -10, 1); } break;
            case EvKind.Block: Start("guard_block", -2, 1.15f - .25f * (1 - e.Power)); break;
            case EvKind.PerfectGuard: Start("perfect_parry", 1, 1); break;
            case EvKind.GuardBreak: Start("guard_break", 1, 1); break;
            case EvKind.CounterTrigger: Start("counter_trigger", 1, 1); break;
            case EvKind.WallSplat: Start("wall_splat", 0, 1); break;
            case EvKind.GroundImpact: Start("wall_splat", -6, 1.15f); break;
            case EvKind.Ko: Start("ko_impact", 2, 1); break;
            case EvKind.Dash: Start("dash", e.Power >= 1 ? 0 : -3, e.Power >= 1 ? 1.12f : 1); break;
            case EvKind.NinjaMove or EvKind.Ukemi: Start("ninja_move", -4, 1); break;
            case EvKind.Jump: Start("ninja_move", -9, 1.15f); break;
            case EvKind.Land: Start("jump_land", -9 + 5 * e.Power, 1); break;
            case EvKind.Step: Start("step", -15 + 4 * e.Power, 1); break;
            case EvKind.Skid: Start("jump_land", -6, .85f); break;
            case EvKind.Substitute: Start("substitution", 0, 1); break;
            case EvKind.ClashStart or EvKind.ClashEnd: Start("clash", 1, e.Kind == EvKind.ClashEnd ? .85f : 1); break;
            case EvKind.JutsuSeal: Start("ui_toggle", -8, 1.3f); break;
            case EvKind.JutsuFire: Start(ElementBank(e.A!.Def.Fx), 0, 1); break;
            case EvKind.ProjectileEnd: if (e.Move is { } pm) Start(ElementBank(pm.Fx), -3, .9f); break;
            case EvKind.Shuriken: Start("shuriken", -4, e.Power > 0 ? .85f : 1); break;
            case EvKind.AwakenStart: Start("ult_charge", -2, 1.1f); break;
            case EvKind.AwakenBurst or EvKind.PhaseTwo: Start("awaken", 1, 1); break;
            case EvKind.UltCharge: Start("ult_charge", 0, 1); break;
            case EvKind.AssistIn or EvKind.AssistOut: Start("substitution", -9, 1.25f); break;
            case EvKind.Switch: Start("dash", -2, .9f); break;
            case EvKind.NoChakra or EvKind.NoSubs or EvKind.NotReady: if (e.A is { Team.Index: 0 }) Start("ui_error", -8, 1); break;
            case EvKind.DriveReady: if (e.A is { Team.Index: 0 }) Start("ui_rank", -6, 1.2f); break;
            case EvKind.UltEnd: Start("wall_splat", 1, .8f); break;
        }
    }
}
