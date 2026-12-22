using System;
using Duskbreaker.Core;
using Duskbreaker.Settings;
using Godot;

namespace Duskbreaker.Vfx;

/// <summary>Sprite shapes drawn by Shaders/Vfx/particle.gdshader.</summary>
public enum Sprite { Glow, Spark, Smoke, Shard, Ring, Star, Leaf, Stroke }

public struct Particle
{
    public Vector3 Pos, Vel; public Color Color; public float Size, Grow, Rot, Spin, Age, Life, Gravity, Drag, Stretch; public Sprite Shape; public bool Flat;
}

/// <summary>Every combat particle in one fixed pool and one draw call. Sparks stretch along their motion; sprites fade as they near the camera.</summary>
public partial class ParticleField : MultiMeshInstance3D
{
    private const int Capacity = 900, Stride = 20;
    private readonly Particle[] _p = new Particle[Capacity];
    private readonly float[] _buffer = new float[Capacity * Stride];
    private readonly Random _r = new(3);
    private int _count;

    public override void _Ready()
    {
        TopLevel = true; CastShadow = ShadowCastingSetting.Off; PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; CustomAabb = new(new(-60, -10, -60), new(120, 60, 120));
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One * 2 }, InstanceCount = Capacity, VisibleInstanceCount = 0 }; MaterialOverride = Res.Mat("Vfx/particle");
    }

    public float R(float a, float b) => a + (b - a) * (float)_r.NextDouble();
    public Vector3 Dir(float minY = -1) { var v = new Vector3(R(-1, 1), R(minY, 1), R(-1, 1)); return v.LengthSquared() > .01f ? v.Normalized() : Vector3.Up; }
    public int Scaled(int n) => Math.Max(1, (int)(n * GraphicsSettings.Density));

    public void Add(in Particle p) { if (_count < Capacity) _p[_count++] = p; else _p[_r.Next(Capacity)] = p; }

    public void Glow(Vector3 at, float size, Color c, float life = .12f, float grow = 2) => Add(new() { Pos = at, Size = size, Color = c, Life = life, Grow = grow, Shape = Sprite.Glow });
    public void Ring(Vector3 at, float size, Color c, float life = .3f, bool flat = false) => Add(new() { Pos = at, Size = size * .25f, Grow = size * .9f / life, Color = c, Life = life, Shape = Sprite.Ring, Flat = flat });
    public void Star(Vector3 at, float size, Color c, float life = .14f) => Add(new() { Pos = at, Size = size * .62f, Color = c, Life = life, Grow = size * 2, Shape = Sprite.Star, Rot = R(0, 6) });

    public void Sparks(Vector3 at, int n, Color c, float speed, Vector3 bias = default, float life = .35f, float size = .05f, float gravity = 14)
    {
        n = Scaled(n); for (int i = 0; i < n; i++) Add(new() { Pos = at, Vel = (Dir() + bias * R(.5f, 1.6f)) * speed * R(.35f, 1), Color = c, Size = size * R(.6f, 1.3f), Life = life * R(.6f, 1.2f), Gravity = gravity, Drag = 2.5f, Stretch = .055f, Shape = Sprite.Spark });
    }

    /// <summary>Hit streaks: short, sharp, thrown along a direction in a narrow cone (some back toward the attacker).</summary>
    public void Streaks(Vector3 at, int n, Vector3 dir, Color c, float speed, float spread = .3f, float life = .08f, float size = .045f)
    {
        n = Scaled(n); for (int i = 0; i < n; i++) { bool back = i % 4 == 3; var d = ((back ? -dir * .5f : dir) + Dir() * spread).Normalized(); Add(new() { Pos = at, Vel = d * speed * R(.55f, 1.15f) * (back ? .6f : 1), Color = c, Size = size * R(.7f, 1.2f), Life = life * R(.7f, 1.2f), Drag = 3, Stretch = .035f, Shape = Sprite.Spark }); }
    }

    /// <summary>Screen-plane angle of a world direction, for sprites that rotate (strokes).</summary>
    public float ScreenAngle(Vector3 d) { if (GetViewport()?.GetCamera3D() is not { } cam) return R(0, 6); var b = cam.GlobalBasis; return Mathf.Atan2(d.Dot(b.Y), d.Dot(b.X)); }

    public void Smoke(Vector3 at, int n, Color c, float speed = 1.5f, float size = .4f, float life = .6f, float up = .6f, float spread = .3f)
    {
        n = Scaled(n); for (int i = 0; i < n; i++) { var d = Dir(); Add(new() { Pos = at + d * spread, Vel = d * speed * R(.4f, 1) * new Vector3(1, .35f, 1) + Vector3.Up * up * R(.5f, 1), Color = c with { A = c.A * R(.6f, 1) }, Size = size * R(.6f, 1.2f), Grow = size * 1.5f, Life = life * R(.7f, 1.2f), Drag = 3, Rot = R(0, 6), Spin = R(-1, 1), Shape = Sprite.Smoke }); } // Draw keeps puffs above the floor
    }

    public void Shards(Vector3 at, int n, Color c, float speed, Vector3 bias = default, float size = .1f, float life = .7f, Sprite shape = Sprite.Shard)
    {
        n = Scaled(n); for (int i = 0; i < n; i++) Add(new() { Pos = at, Vel = (Dir(-.2f) + bias) * speed * R(.4f, 1), Color = c, Size = size * R(.5f, 1.4f), Life = life * R(.7f, 1.2f), Gravity = shape == Sprite.Leaf ? 3 : 18, Drag = shape == Sprite.Leaf ? 2.5f : .6f, Rot = R(0, 6), Spin = R(-12, 12), Shape = shape });
    }

    public void Motes(Vector3 at, int n, Color c, float radius, float rise, float size = .05f, float life = .8f)
    {
        n = Scaled(n); for (int i = 0; i < n; i++) { float a = R(0, 6.28f); Add(new() { Pos = at + new Vector3(Mathf.Sin(a) * radius, R(0, .4f), Mathf.Cos(a) * radius), Vel = new(0, rise * R(.5f, 1.3f), 0), Color = c, Size = size * R(.5f, 1.4f), Life = life * R(.6f, 1.2f), Gravity = -2, Stretch = .03f, Shape = Sprite.Spark }); }
    }

    /// <summary>Particles rushing into a point.</summary>
    public void Inhale(Vector3 to, int n, Color c, float radius, float life = .4f, float size = .05f)
    {
        n = Scaled(n); for (int i = 0; i < n; i++) { var d = Dir(-.3f); Add(new() { Pos = to + d * radius, Vel = -d * radius / life * .95f, Color = c, Size = size, Life = life, Stretch = .05f, Shape = Sprite.Spark }); }
    }

    public void Clear() => _count = 0;

    public void Advance(float dt)
    {
        if (GetViewport()?.GetCamera3D() is not { } cam) return;
        var cb = cam.GlobalBasis; var fwd = cb.Z; int n = 0;
        for (int i = 0; i < _count;)
        {
            ref var p = ref _p[i]; p.Age += dt; if (p.Age >= p.Life) { p = _p[--_count]; continue; }
            p.Vel.Y -= p.Gravity * dt; p.Vel *= Mathf.Exp(-p.Drag * dt); p.Pos += p.Vel * dt; p.Size += p.Grow * dt; p.Rot += p.Spin * dt;
            if (p.Gravity > 0 && p.Pos.Y < .03f) { p.Pos.Y = .03f; p.Vel = new(p.Vel.X * .5f, -p.Vel.Y * .35f, p.Vel.Z * .5f); p.Spin *= .4f; }
            float t = p.Age / p.Life; Vector3 x, y;
            if (p.Flat) { x = Vector3.Right * p.Size; y = Vector3.Forward * p.Size; }
            else if (p.Stretch > 0 && p.Vel.LengthSquared() > .01f)
            {
                var v = p.Vel - fwd * p.Vel.Dot(fwd); float l = v.Length(); x = (l > .01f ? v / l : cb.X) * (p.Size + p.Vel.Length() * p.Stretch) * (1 - t * .5f); y = fwd.Cross(x).Normalized() * p.Size * (1 - t * .6f);
            }
            else { float c = Mathf.Cos(p.Rot) * p.Size, s = Mathf.Sin(p.Rot) * p.Size; if (p.Shape is Sprite.Shard or Sprite.Leaf) { float k = Mathf.Cos(p.Rot * 1.7f + i); x = cb.X * c + cb.Y * s; y = (cb.Y * c - cb.X * s) * (.3f + .7f * Math.Abs(k)); } else { x = cb.X * c + cb.Y * s; y = cb.Y * c - cb.X * s; } }
            int o = n++ * Stride; if (p.Shape == Sprite.Smoke) p.Pos.Y = Math.Max(p.Pos.Y, p.Size * .75f); float fade = p.Shape is Sprite.Smoke ? (1 - t) : 1 - t * t * t;
            _buffer[o] = x.X; _buffer[o + 1] = y.X; _buffer[o + 2] = fwd.X * .01f; _buffer[o + 3] = p.Pos.X; _buffer[o + 4] = x.Y; _buffer[o + 5] = y.Y; _buffer[o + 6] = fwd.Y * .01f; _buffer[o + 7] = p.Pos.Y; _buffer[o + 8] = x.Z; _buffer[o + 9] = y.Z; _buffer[o + 10] = fwd.Z * .01f; _buffer[o + 11] = p.Pos.Z;
            _buffer[o + 12] = p.Color.R; _buffer[o + 13] = p.Color.G; _buffer[o + 14] = p.Color.B; _buffer[o + 15] = p.Color.A * fade; _buffer[o + 16] = t; _buffer[o + 17] = (float)p.Shape; _buffer[o + 18] = i * .137f % 1; i++;
        }
        Multimesh.VisibleInstanceCount = n; if (n > 0) RenderingServer.MultimeshSetBuffer(Multimesh.GetRid(), _buffer);
    }
}
