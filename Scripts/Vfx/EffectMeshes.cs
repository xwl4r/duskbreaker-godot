using System;
using System.Collections.Generic;
using Duskbreaker.Core;
using Duskbreaker.View;
using Godot;

namespace Duskbreaker.Vfx;

/// <summary>Meshes and builders shared by the jutsu and the ultimates, created once.</summary>
public static class EffectMeshes
{
    private static readonly Dictionary<string, ArrayMesh> Cache = new();
    private static ArrayMesh Once(string key, Func<MeshForge> f) => Cache.TryGetValue(key, out var m) ? m : Cache[key] = f().Build();
    private static readonly Color W = Colors.White;

    public static ArrayMesh Falcon => Once("falcon", () => new MeshForge().Falcon(new(.35f, 0, 0), new(.6f, 0, 0), new(1, 0, 0)));
    public static ArrayMesh FalconDive => Once("falconDive", () => new MeshForge().Falcon(new(.35f, 0, 0), new(.6f, 0, 0), new(1, 0, 0), 1.6f));

    public static ArrayMesh Shuriken => Once("shuriken", () =>
    {
        var f = new MeshForge(); var steel = new Color(.75f, .78f, .85f); var dark = new Color(.2f, .2f, .26f);
        for (int i = 0; i < 4; i++) f.At(default, f => { var tip = new Vector3(.02f, 0, .25f); foreach (int s in new[] { -1, 1 }) { f.Face(new(-.055f, 0, .05f), tip, new(0, .018f * s, .07f), steel, new(0, s, 0)); f.Face(new(.06f, 0, .045f), tip, new(0, .018f * s, .07f), dark, new(0, s, 0)); f.Face(new(-.055f, 0, .05f), new(.06f, 0, .045f), new(0, .018f * s, .07f), steel * .7f, new(0, s, 0)); } }, i * Mathf.Pi / 2);
        f.Loft(new Vector3[] { new(0, -.016f, 0), new(0, .016f, 0) }, new Vector2[] { new(.06f, .06f), new(.06f, .06f) }, 10, (_, _) => dark); return f;
    });

    /// <summary>A fan of crystals. COLOR.g is the order they rise in, COLOR.r is unused height.</summary>
    public static ArrayMesh IceCluster(int seed, int count, float spread, float height, float lean) => Once($"ice{seed}/{count}/{spread}/{height}", () =>
    {
        var f = new MeshForge { Rng = new Random(seed) };
        for (int i = 0; i < count; i++) { float a = f.R(0, 6.28f), r = spread * Mathf.Sqrt(f.R(0, 1)), k = 1 - r / Math.Max(.01f, spread) * .6f; var c = new Color(0, i / (float)count, 0); f.Crystal(new(Mathf.Sin(a) * r, -.2f, Mathf.Cos(a) * r), new(Mathf.Sin(a) * lean + f.R(-.15f, .15f), 1, Mathf.Cos(a) * lean + f.R(-.15f, .15f)), height * k * f.R(.6f, 1.1f), height * .13f * f.R(.7f, 1.2f), c, c, 5 + f.Rng.Next(3)); }
        return f;
    });

    /// <summary>The walls of an ice prison: prisms leaning together around the middle, then a crown.</summary>
    public static ArrayMesh IcePrison => Once("prison", () =>
    {
        var f = new MeshForge { Rng = new Random(12) }; var n = 11;
        for (int i = 0; i < n; i++) { float a = i / (float)n * Mathf.Tau, r = 1.15f; var c = new Color(0, i / (float)n * .6f, 0); var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); f.Crystal(d * r - Vector3.Up * .3f, Vector3.Up - d * f.R(.2f, .3f), f.R(3.1f, 4.4f), f.R(.42f, .56f), c, c, 6); }
        for (int i = 0; i < 12; i++) { float a = i / 12f * Mathf.Tau + .2f; var c = new Color(0, .6f + i / 12f * .4f, 0); var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); f.Crystal(d * 1.75f - Vector3.Up * .2f, Vector3.Up + d * f.R(.4f, .9f), f.R(1, 2.3f), f.R(.16f, .32f), c, c, 5); }
        return f;
    });

    public static ArrayMesh IceShard(int i) => Once("shard" + i, () => { var f = new MeshForge { Rng = new Random(50 + i) }; f.Rock(default, new(f.R(.5f, 1), f.R(.25f, .6f), f.R(.4f, .9f)), (_, _) => new Color(0, 0, 0), 0, 4, .45f); return f; });

    /// <summary>Lathe surface from a radius profile; UV.y runs bottom to top.</summary>
    public static ArrayMesh Lathe(string key, Func<float, float> radius, float height, int nu = 36, int nv = 16) => Once(key, () => new MeshForge().Sheet(nu, nv, (u, v) => new(Mathf.Sin(u * Mathf.Tau) * radius(v), v * height, Mathf.Cos(u * Mathf.Tau) * radius(v)), (_, _) => W));

    /// <summary>Ribbons winding up a funnel.</summary>
    public static ArrayMesh CycloneRibbons(string key, int count, float height, float r0, float r1, float turns, float width) => Once(key, () =>
    {
        var f = new MeshForge { Rng = new Random(4) };
        for (int i = 0; i < count; i++) { float o = i / (float)count * Mathf.Tau + f.R(-.3f, .3f), k = f.R(.8f, 1.15f), w = width * f.R(.6f, 1.2f), t = turns * f.R(.8f, 1.2f); f.Sheet(60, 2, (u, v) => { float a = o + u * t * Mathf.Tau, r = Mathf.Lerp(r0, r1, u * u * .6f + u * .4f) * k; return new(Mathf.Sin(a) * r, u * height + (v - .5f) * w * (.5f + u), Mathf.Cos(a) * r); }, (_, _) => W); }
        return f;
    });

    public static ArrayMesh Crescent => Once("crescent", () => new MeshForge().Sheet(40, 5, (u, v) => { float a = (u - .5f) * 2.5f, r = 1.5f - v * .75f * Mathf.Sin(u * Mathf.Pi); return new(Mathf.Sin(a) * r, .16f * Mathf.Sin(u * 9), Mathf.Cos(a) * r - .95f); }, (_, _) => W));
    public static ArrayMesh FireBody => Once("fire", () => { var f = new MeshForge(); f.Loft(new Vector3[] { new(0, 0, .42f), new(0, 0, .34f), new(0, 0, .1f), new(0, 0, -.3f), new(0, 0, -.8f), new(0, 0, -1.5f) }, new Vector2[] { new(.03f, .03f), new(.26f, .26f), new(.4f, .4f), new(.34f, .34f), new(.2f, .2f), new(.02f, .02f) }, 18, (_, _) => W, false, 0, false); return f; });

    /// <summary>Flat strip along +X for rifts: unit length, unit width.</summary>
    public static ArrayMesh Strip => Once("strip", () => new MeshForge().Sheet(48, 2, (u, v) => new(u - .5f, v - .5f, 0), (_, _) => W));

    /// <summary>Branching bolt between two points as camera-facing ribbons (see lightning_bolt.gdshader).</summary>
    public static ArrayMesh Bolt(Vector3 from, Vector3 to, int seed, int branches = 5, float jag = .9f)
    {
        var r = new Random(seed); float R(float a, float b) => a + (b - a) * (float)r.NextDouble(); var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var ix = new List<int>();
        List<Vector3> Path(Vector3 a, Vector3 b, float j, int seg) { var p = new List<Vector3> { a }; var d = (b - a) / seg; float l = (b - a).Length(); for (int i = 1; i < seg; i++) p.Add(a + d * i + new Vector3(R(-1, 1), R(-.4f, .4f), R(-1, 1)) * j * l / seg); p.Add(b); return p; }
        void Strip(List<Vector3> p, float delay, float w)
        {
            for (int i = 0; i < p.Count; i++) { var d = (p[Math.Min(p.Count - 1, i + 1)] - p[Math.Max(0, i - 1)]).Normalized(); for (int s = 0; s < 2; s++) { v.Add(p[i]); n.Add(d); uv.Add(new(i / (float)(p.Count - 1), s)); c.Add(new(delay, w * (delay > 0 ? 1 - .8f * i / (p.Count - 1) : 1), 0)); } if (i == 0) continue; int b = v.Count - 4; ix.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 }); }
        }
        var main = Path(from, to, jag, 16); Strip(main, 0, 1);
        for (int i = 0; i < branches; i++) { int k = 2 + r.Next(main.Count - 5); var d = (to - from) * R(.15f, .4f) + new Vector3(R(-1, 1), 0, R(-1, 1)) * (to - from).Length() * .28f; var b = Path(main[k], main[k] + d, jag, 7); Strip(b, .2f + k / 16f * .6f, .5f); if (i % 2 == 0) Strip(Path(b[3], b[3] + d * .5f + new Vector3(R(-1, 1), R(-1, 0), R(-1, 1)) * d.Length() * .3f, jag, 4), .4f + k / 16f * .5f, .3f); }
        var m = new ArrayMesh(); var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = v.ToArray(); a[(int)Mesh.ArrayType.Normal] = n.ToArray(); a[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); a[(int)Mesh.ArrayType.Color] = c.ToArray(); a[(int)Mesh.ArrayType.Index] = ix.ToArray(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); return m;
    }

    /// <summary>The decoy left behind by a substitution: one split log, dark bark with pale ridges, cut ends with rings, a rope band and a paper charm.</summary>
    public static ArrayMesh Decoy => Once("decoy", () =>
    {
        var f = new MeshForge { Rng = new Random(8) }; var dark = MeshForge.Hex(0x3a2214); var ridge = MeshForge.Hex(0x7a5030); var cut = MeshForge.Hex(0xe3c48e); var ring = MeshForge.Hex(0x9a6a3a);
        var path = new Vector3[14]; var radii = new Vector2[14]; for (int i = 0; i < 14; i++) { float u = i / 13f, r = .2f * (1 + .07f * Mathf.Sin(u * 11) + (i is 0 or 13 ? .12f : 0)); path[i] = new(0, (u - .5f) * 1.5f, 0); radii[i] = new(r, r); }
        f.Loft(path, radii, 14, (t, s) => t is 0 or 1 ? (s < .5f ? cut : ring) : Mathf.PosMod(s * 7 + Mathf.Sin(t * 9) * .4f, 1) < .45f ? dark : ridge * (.85f + .3f * Mathf.PosMod(t * 5, 1)));
        foreach (float y in new[] { -.3f, .3f }) f.Loft(new Vector3[] { new(0, y - .035f, 0), new(0, y + .035f, 0) }, new Vector2[] { new(.225f, .225f), new(.225f, .225f) }, 14, (_, _) => MeshForge.Hex(0xc9b27a), true);
        f.Sheet(2, 3, (u, v) => new((u - .5f) * .15f, .22f - v * .4f, .215f + .02f * Mathf.Sin(v * 4)), (_, _) => MeshForge.Hex(0xf3ead2)); f.Sheet(1, 1, (u, v) => new((u - .5f) * .05f, .12f - v * .22f, .235f), (_, _) => MeshForge.Hex(0x8a2230)); return f;
    });
}
