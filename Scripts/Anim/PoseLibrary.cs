using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Duskbreaker.Anim;

/// <summary>Named body poses: 32 channels each, radians except the first three (hip offset in metres).</summary>
public static class PoseLibrary
{
    public const int Channels = 32;
    // channel offsets: hip offset, body, spine, head, left arm/elbow, right arm/elbow, left leg/knee/foot, right leg/knee/foot, hands
    public const int Hip = 0, Body = 3, Spine = 6, Head = 9, ArmL = 12, ElbowL = 15, ArmR = 16, ElbowR = 19, LegL = 20, KneeL = 23, FootL = 24, LegR = 25, KneeR = 28, FootR = 29, HandL = 30, HandR = 31;

    private static readonly Lazy<Dictionary<string, float[]>> Table = new(Load);
    public static IReadOnlyDictionary<string, float[]> All => Table.Value;
    public static float[] Get(string name) => Table.Value[name];

    private static Dictionary<string, float[]> Load()
    {
        var d = new Dictionary<string, float[]>();
        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString("res://assets/data/poses.json"));
        foreach (var p in doc.RootElement.EnumerateObject())
        {
            var a = new float[Channels]; int i = 0;
            foreach (var v in p.Value.EnumerateArray()) a[i++] = v.GetSingle();
            d[p.Name] = a;
        }
        return d;
    }
}

/// <summary>Rest joints of one fighter's 18-bone skeleton.</summary>
public sealed class RigData
{
    public const int Bones = 18;
    public static readonly string[] Names = { "Hips", "Chest", "Head", "ArmL", "ForearmL", "HandL", "ArmR", "ForearmR", "HandR", "ThighL", "ShinL", "FootL", "ThighR", "ShinR", "FootR", "Tail1", "Tail2", "Tail3" };
    public const int Hips = 0, Chest = 1, HeadB = 2, ArmL = 3, ForeL = 4, HandL = 5, ArmR = 6, ForeR = 7, HandR = 8, ThighL = 9, ShinL = 10, FootL = 11, ThighR = 12, ShinR = 13, FootR = 14, Tail1 = 15;
    private static readonly Lazy<(int[] Parents, Dictionary<string, Vector3[]> Joints)> Table = new(Load);

    public static int[] Parents => Table.Value.Parents;
    public readonly Vector3[] Offsets = new Vector3[Bones];
    public readonly float HipHeight;
    public readonly string Id;

    public RigData(string id)
    {
        Id = id; var j = Table.Value.Joints[id]; HipHeight = j[0].Y;
        for (int i = 1; i < Bones; i++) Offsets[i] = j[i] - j[Parents[i]];
    }

    private static (int[], Dictionary<string, Vector3[]>) Load()
    {
        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString("res://assets/data/rigs.json"));
        var par = new int[Bones]; int i = 0;
        foreach (var v in doc.RootElement.GetProperty("parents").EnumerateArray()) par[i++] = v.GetInt32();
        var d = new Dictionary<string, Vector3[]>();
        foreach (var f in doc.RootElement.GetProperty("joints").EnumerateObject())
        {
            var a = new Vector3[Bones]; i = 0;
            foreach (var v in f.Value.EnumerateArray()) a[i++] = new(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle());
            d[f.Name] = a;
        }
        return (par, d);
    }
}
