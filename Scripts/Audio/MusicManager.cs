using System;
using Godot;

namespace Duskbreaker.Audio;

/// <summary>Looping music on two decks with equal-power crossfades, and ducking under voices and big moments.</summary>
public partial class MusicManager : Node
{
    public static readonly string[] Tracks = { "menu", "battle1", "battle2", "boss" };
    public static MusicManager? Instance { get; private set; }
    public static string Path(string track) => $"res://audio/music/{track}.ogg";
    private readonly AudioStreamPlayer[] _deck = new AudioStreamPlayer[2];
    private readonly float[] _level = new float[2];
    private int _on; private float _fade = 1, _duckLeft, _duck = 1; private string _track = "";

    public override void _Ready() { Instance = this; ProcessMode = ProcessModeEnum.Always; for (int i = 0; i < 2; i++) AddChild(_deck[i] = new AudioStreamPlayer { Bus = "Music", VolumeDb = -80 }); }
    public override void _ExitTree() { if (Instance == this) Instance = null; }

    public static void Play(string track, float fade = 1.2f) => Instance?.Change(track, fade);

    private void Change(string track, float fade)
    {
        if (_track == track) return; _track = track; _fade = Math.Max(.05f, fade); _on ^= 1; var p = _deck[_on];
        var s = GD.Load<AudioStreamOggVorbis>(Path(track)); s.Loop = true; p.Stream = s; _level[_on] = 0; p.VolumeDb = -80; p.Play();
    }

    public void Duck(float seconds) => _duckLeft = Math.Max(_duckLeft, seconds);

    public override void _Process(double delta)
    {
        float d = (float)delta; _duckLeft = Math.Max(0, _duckLeft - d); _duck = Mathf.MoveToward(_duck, _duckLeft > 0 ? .42f : 1, d * (_duckLeft > 0 ? 5 : 1.4f));
        for (int i = 0; i < 2; i++) { _level[i] = Mathf.MoveToward(_level[i], i == _on && _track != "" ? 1 : 0, d / _fade); var p = _deck[i]; if (_level[i] <= 0 && i != _on) { if (p.Playing) p.Stop(); continue; } p.VolumeDb = Mathf.LinearToDb(Math.Max(.0001f, Mathf.Sin(_level[i] * Mathf.Pi / 2) * _duck)); }
    }
}
