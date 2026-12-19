using System;
using System.Collections.Generic;
using Godot;

namespace Duskbreaker.View;

/// <summary>Builds the sculpted meshes the game draws (arena pieces, crystals, petals, falcons): lofts, bevelled blocks, displaced rocks, sheets.</summary>
public sealed class MeshForge
{
    private readonly List<Vector3> _v = new(), _n = new();
    private readonly List<Color> _c = new();
    private readonly List<Vector2> _uv = new();
    private readonly List<int> _i = new();
    private readonly Stack<Transform3D> _stack = new();
    private Transform3D _x = Transform3D.Identity;
    public Random Rng = new(7);
    /// <summary>1 = lit surface, 0 = emitter (see arena_toon.gdshader).</summary>
    public float Lit = 1;

    public int VertexCount => _v.Count;
    public float R(float a, float b) => a + (b - a) * (float)Rng.NextDouble();
    public static Color Hex(uint c) => new Color(((c >> 16) & 255) / 255f, ((c >> 8) & 255) / 255f, (c & 255) / 255f).SrgbToLinear();

    public MeshForge At(Vector3 p, Action<MeshForge> f, float ry = 0, float scale = 1, float rx = 0, float rz = 0)
    {
        _stack.Push(_x); _x *= new Transform3D(Basis.FromEuler(new(rx, ry, rz)).Scaled(Vector3.One * scale), p); f(this); _x = _stack.Pop(); return this;
    }

    private int Add(Vector3 p, Vector3 n, Color c, Vector2 uv) { _v.Add(_x * p); _n.Add((_x.Basis * n).Normalized()); _c.Add(new(c.R, c.G, c.B, Lit)); _uv.Add(uv); return _v.Count - 1; }
    private void Tri(int a, int b, int c) { _i.Add(a); _i.Add(b); _i.Add(c); }

    /// <summary>One flat triangle, wound clockwise from outside as Godot expects.</summary>
    public void Face(Vector3 a, Vector3 b, Vector3 c, Color col, Vector3 outward)
    {
        var n = (b - a).Cross(c - a); if (n.LengthSquared() < 1e-12f) return; n = n.Normalized(); if (n.Dot(outward) < 0) { n = -n; (b, c) = (c, b); }
        int i = Add(a, n, col, new(0, 0)); Add(b, n, col, new(1, 0)); Add(c, n, col, new(0, 1)); Tri(i, i + 2, i + 1);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, Vector3 outward) { Face(a, b, c, col, outward); Face(a, c, d, col, outward); }

    /// <summary>Loft along a path of rings. Radii may differ in x and z; flat gives faceted sides.</summary>
    public MeshForge Loft(Vector3[] path, Vector2[] radii, int sides, Func<float, float, Color> color, bool flat = false, float twist = 0, bool caps = true, Func<float, float>? profile = null)
    {
        int rings = path.Length; var pts = new Vector3[rings, sides + 1]; var up = Vector3.Zero;
        for (int r = 0; r < rings; r++)
        {
            var t = (path[Math.Min(rings - 1, r + 1)] - path[Math.Max(0, r - 1)]).Normalized(); if (t == Vector3.Zero) t = Vector3.Up;
            var side = r == 0 ? (Math.Abs(t.Y) > .9f ? Vector3.Right : t.Cross(Vector3.Up).Normalized()) : (up - t * up.Dot(t)).Normalized(); up = side; var bi = t.Cross(side).Normalized();
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.Tau + twist; float k = profile?.Invoke(s / (float)sides) ?? 1; pts[r, s] = path[r] + side * (Mathf.Cos(a) * radii[r].X * k) + bi * (Mathf.Sin(a) * radii[r].Y * k);
            }
        }
        if (flat)
        {
            for (int r = 0; r < rings - 1; r++) for (int s = 0; s < sides; s++)
            { var c = color(r / (float)(rings - 1), s / (float)sides); var mid = (path[r] + path[r + 1]) * .5f; Quad(pts[r, s], pts[r, s + 1], pts[r + 1, s + 1], pts[r + 1, s], c, (pts[r, s] + pts[r + 1, s + 1]) * .5f - mid); }
        }
        else
        {
            int b0 = _v.Count;
            for (int r = 0; r < rings; r++) for (int s = 0; s <= sides; s++)
            {
                var du = pts[r, s == sides ? 1 : s + 1] - pts[r, s == 0 ? sides - 1 : s - 1]; var dv = pts[Math.Min(rings - 1, r + 1), s] - pts[Math.Max(0, r - 1), s]; var n = du.Cross(dv); if (n.Dot(pts[r, s] - path[r]) < 0) n = -n; if (n.LengthSquared() < 1e-10f) n = pts[r, s] - path[r] + (path[r] - path[Math.Max(0, r - 1)]) + Vector3.Up * 1e-4f;
                Add(pts[r, s], n.Normalized(), color(r / (float)(rings - 1), s / (float)sides), new(s / (float)sides, r / (float)(rings - 1)));
            }
            for (int r = 0; r < rings - 1; r++) for (int s = 0; s < sides; s++)
            {
                int a = b0 + r * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1; bool cw = (_v[b] - _v[a]).Cross(_v[c] - _v[a]).Dot(_n[a] + _n[d]) > 0;
                if (cw) { Tri(a, c, b); Tri(b, c, d); } else { Tri(a, b, c); Tri(b, d, c); }
            }
        }
        if (caps) foreach (int r in new[] { 0, rings - 1 }) { if (radii[r].X < .004f) continue; var o = r == 0 ? path[0] - path[1] : path[r] - path[r - 1]; var c = color(r == 0 ? 0 : 1, 0); for (int s = 0; s < sides; s++) Face(path[r], pts[r, s], pts[r, s + 1], c, o); }
        return this;
    }

    public MeshForge Tube(Vector3[] path, float[] radii, int sides, Color c, bool flat = false, float twist = 0) => Loft(path, Array.ConvertAll(radii, r => new Vector2(r, r)), sides, (_, _) => c, flat, twist);

    /// <summary>A block with chamfered edges, so it catches the rim light like cut stone or timber.</summary>
    public MeshForge Block(Vector3 center, Vector3 size, Color c, float bevel = .06f, float wobble = 0)
    {
        var h = size * .5f; float b = Math.Min(bevel, Math.Min(h.X, Math.Min(h.Y, h.Z)) * .6f);
        var off = new Vector3[8]; for (int i = 0; i < 8; i++) off[i] = wobble == 0 ? default : new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)) * wobble;
        Vector3 P(int sx, int sy, int sz, int axis) { var v = new Vector3(sx * (h.X - (axis == 0 ? 0 : b)), sy * (h.Y - (axis == 1 ? 0 : b)), sz * (h.Z - (axis == 2 ? 0 : b))); return center + v + off[(sx > 0 ? 1 : 0) + (sy > 0 ? 2 : 0) + (sz > 0 ? 4 : 0)]; }
        int[] S = { -1, 1 };
        foreach (int s in S)
        {
            Quad(P(s, -1, -1, 0), P(s, 1, -1, 0), P(s, 1, 1, 0), P(s, -1, 1, 0), c, new(s, 0, 0)); Quad(P(-1, s, -1, 1), P(1, s, -1, 1), P(1, s, 1, 1), P(-1, s, 1, 1), c, new(0, s, 0)); Quad(P(-1, -1, s, 2), P(1, -1, s, 2), P(1, 1, s, 2), P(-1, 1, s, 2), c, new(0, 0, s));
            foreach (int t in S)
            {
                Quad(P(s, t, -1, 0), P(s, t, 1, 0), P(s, t, 1, 1), P(s, t, -1, 1), c, new(s, t, 0)); Quad(P(s, -1, t, 0), P(s, 1, t, 0), P(s, 1, t, 2), P(s, -1, t, 2), c, new(s, 0, t)); Quad(P(-1, s, t, 1), P(1, s, t, 1), P(1, s, t, 2), P(-1, s, t, 2), c, new(0, s, t));
                foreach (int q in S) Face(P(s, t, q, 0), P(s, t, q, 1), P(s, t, q, 2), c, new(s, t, q));
            }
        }
        return this;
    }

    /// <summary>Boulder or crag: a subdivided icosahedron cut by random planes, faceted.</summary>
    public MeshForge Rock(Vector3 center, Vector3 size, Func<Vector3, Vector3, Color> color, int subdivisions = 2, int cuts = 9, float rough = .12f)
    {
        float g = (1 + Mathf.Sqrt(5)) / 2; var v = new List<Vector3> { new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g), new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1) };
        for (int i = 0; i < 12; i++) v[i] = v[i].Normalized();
        var f = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
        for (int s = 0; s < subdivisions; s++)
        {
            var cache = new Dictionary<(int, int), int>(); var nf = new List<int>();
            int Mid(int a, int b) { var k = a < b ? (a, b) : (b, a); if (!cache.TryGetValue(k, out int m)) { v.Add(((v[a] + v[b]) * .5f).Normalized()); m = cache[k] = v.Count - 1; } return m; }
            for (int i = 0; i < f.Count; i += 3) { int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a); nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca }); }
            f = nf;
        }
        var planes = new (Vector3 N, float D)[cuts]; for (int i = 0; i < cuts; i++) planes[i] = (new Vector3(R(-1, 1), R(-.6f, 1), R(-1, 1)).Normalized(), R(.55f, .85f));
        for (int i = 0; i < v.Count; i++) { var p = v[i] * R(1 - rough, 1); foreach (var (n, d) in planes) { float o = p.Dot(n) - d; if (o > 0) p -= n * o; } v[i] = p; }
        for (int i = 0; i < f.Count; i += 3) { Vector3 a = v[f[i]] * size, b = v[f[i + 1]] * size, c = v[f[i + 2]] * size, m = (a + b + c) / 3, n = (b - a).Cross(c - a).Normalized(); if (n.Dot(m) < 0) n = -n; Face(center + a, center + b, center + c, color(m / size, n), m); }
        return this;
    }

    /// <summary>A parametric sheet f(u,v) with smooth normals, two sided through the shader.</summary>
    public MeshForge Sheet(int nu, int nv, Func<float, float, Vector3> f, Func<float, float, Color> color)
    {
        int b = _v.Count; const float e = .004f;
        for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++)
        {
            float u = i / (float)nu, v = j / (float)nv; var n = (f(Math.Min(1, u + e), v) - f(Math.Max(0, u - e), v)).Cross(f(u, Math.Min(1, v + e)) - f(u, Math.Max(0, v - e))); if (n.LengthSquared() < 1e-14f) n = Vector3.Up; Add(f(u, v), n.Normalized(), color(u, v), new(u, v));
        }
        for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { int a = b + j * (nu + 1) + i, c = a + nu + 1; Tri(a, c, a + 1); Tri(a + 1, c, c + 1); }
        return this;
    }

    /// <summary>Pointed crystal: an irregular prism with a chiselled tip.</summary>
    public MeshForge Crystal(Vector3 root, Vector3 axis, float length, float radius, Color low, Color high, int sides = 6)
    {
        var q = new Quaternion(Vector3.Up, axis.Normalized().IsEqualApprox(Vector3.Down) ? new Vector3(.01f, -1, 0).Normalized() : axis.Normalized()); var a = new Vector3[sides]; var b = new Vector3[sides]; var c = new Vector3[sides]; float tw = R(0, 6);
        for (int i = 0; i < sides; i++) { float t = (i + R(-.18f, .18f)) / sides * Mathf.Tau + tw, r = radius * R(.8f, 1.1f); var d = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)); a[i] = root + q * (d * r * .82f); b[i] = root + q * (d * r + Vector3.Up * length * R(.55f, .68f)); c[i] = root + q * (d * r * .34f + Vector3.Up * length * R(.84f, .93f)); }
        var tip = root + q * new Vector3(R(-.2f, .2f) * radius, length, R(-.2f, .2f) * radius);
        for (int i = 0; i < sides; i++) { int j = (i + 1) % sides; var o = (b[i] + b[j]) * .5f - (root + q * (Vector3.Up * length * .6f)); Quad(a[i], a[j], b[j], b[i], low.Lerp(high, R(.1f, .5f)), o); Quad(b[i], b[j], c[j], c[i], low.Lerp(high, R(.5f, .9f)), o); Face(c[i], c[j], tip, high, o + q * Vector3.Up * radius); }
        return this;
    }

    public ArrayMesh Build()
    {
        var m = new ArrayMesh(); if (_v.Count == 0) return m; var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = _v.ToArray(); a[(int)Mesh.ArrayType.Normal] = _n.ToArray(); a[(int)Mesh.ArrayType.Color] = _c.ToArray(); a[(int)Mesh.ArrayType.TexUV] = _uv.ToArray(); a[(int)Mesh.ArrayType.Index] = _i.ToArray();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); return m;
    }

    public MeshInstance3D Spawn(Node3D parent, Material mat, string name, bool shadow = true)
    {
        var mi = new MeshInstance3D { Mesh = Build(), MaterialOverride = mat, Name = name, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }; parent.AddChild(mi); return mi;
    }

    /// <summary>The gliding falcon used by Kael's and Eclipse's jutsu and ultimates: body loft, layered feathers, fanned tail, hooked beak. Faces +Z, about 2.8 m across.</summary>
    public MeshForge Falcon(Color body, Color feather, Color bright, float sweep = 0)
    {
        Loft(new Vector3[] { new(0, 0, -.62f), new(0, .01f, -.36f), new(0, .03f, -.02f), new(0, .05f, .3f), new(0, .09f, .47f), new(0, .1f, .58f), new(0, .06f, .68f) }, new Vector2[] { new(.03f, .025f), new(.1f, .08f), new(.18f, .15f), new(.13f, .13f), new(.095f, .1f), new(.06f, .06f), new(.008f, .012f) }, 14, (t, s) => body.Lerp(bright, t * t));
        Crystal(new(0, .08f, .62f), new(0, -.45f, 1), .16f, .035f, bright, bright, 5);
        foreach (int s in new[] { -1, 1 })
        {
            Loft(new Vector3[] { new(s * .08f, .06f, .12f), new(s * .5f, .2f, .26f), new(s * .95f, .25f, .14f - sweep * .2f), new(s * 1.4f, .2f, -.06f - sweep * .5f) }, new Vector2[] { new(.15f, .05f), new(.13f, .045f), new(.09f, .03f), new(.02f, .01f) }, 8, (t, _) => body.Lerp(feather, t));
            for (int layer = 0; layer < 2; layer++) for (int i = 0; i < 13; i++)
            {
                float k = i / 12f, x = .14f + k * 1.22f, y = .06f + Mathf.Sin(k * 2.1f) * .17f - layer * .02f, z = .12f + Mathf.Sin(k * 2.8f) * .1f - k * (.12f + sweep * .5f), a = Mathf.Lerp(.06f, 1.2f - sweep * .5f, k * k * .5f + k * .5f), len = Mathf.Lerp(.5f, .95f, k) * (layer == 0 ? 1 : .6f), w = .075f * (layer == 0 ? 1 : .85f); var root = new Vector3(s * x, y, z); var dir = new Vector3(s * Mathf.Sin(a), -.04f, -Mathf.Cos(a)); var side = dir.Cross(Vector3.Up).Normalized();
                Sheet(2, 6, (u, v) => root + dir * (len * v) + side * ((u - .5f) * 2 * w * Mathf.Pow(Mathf.Sin(Mathf.Min(1, v * .96f + .1f) * 3f), .6f)) + Vector3.Up * (-.06f * v * v - .02f * Mathf.Abs(u - .5f)), (u, v) => feather.Lerp(bright, v * v * .8f + (i % 2) * .12f));
            }
        }
        for (int i = 0; i < 7; i++) { float a = (i - 3) * .17f; var dir = new Vector3(Mathf.Sin(a), -.02f, -Mathf.Cos(a)); var side = dir.Cross(Vector3.Up).Normalized(); Sheet(2, 5, (u, v) => new Vector3(0, .01f + .008f * i % 2, -.45f) + dir * (.72f * v) + side * ((u - .5f) * .15f * (.5f + v)), (u, v) => feather.Lerp(bright, v)); }
        return this;
    }
}
