using System;
using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.View;
using Godot;

namespace Duskbreaker.Vfx;

/// <summary>Draws one projectile or travelling jutsu from its simulated state.</summary>
public partial class ShotView : Node3D
{
    public readonly Projectile Sim = null!;
    private readonly ParticleField _fx = null!;
    private readonly Color _tint;
    private Vector3 _from, _to; private float _time, _drip, _fade = 1;
    private MeshInstance3D _body = null!; private ShaderMaterial _mat = null!; private MeshInstance3D? _extra; private ShaderMaterial? _extraMat; private Vector3 _lastFang; private int _fangs;

    public ShotView() { }
    public ShotView(Projectile sim, ParticleField fx, Color tint) => (Sim, _fx, _tint, _from, _to) = (sim, fx, tint, sim.Pos, sim.Pos);

    private MeshInstance3D Add(Mesh m, Material mat, bool shadow = false) { var i = new MeshInstance3D { Mesh = m, MaterialOverride = mat, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(i); return i; }

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; float big = Sim.Owner.Team.Awakened && Sim.IsJutsu ? 1.35f : 1;
        switch (Sim.Kind)
        {
            case ShotKind.Shuriken or ShotKind.ChakraShuriken: bool c = Sim.Kind == ShotKind.ChakraShuriken; _mat = Res.Mat("Arena/arena_toon", ("detail", 0f), ("rim_color", c ? _tint : Colors.White), ("fill", c ? 1.2f : .5f)); _body = Add(EffectMeshes.Shuriken, _mat, true); _body.Scale = Vector3.One * (c ? 2.1f : 1.25f); break;
            case ShotKind.SandFalcon or ShotKind.VoidFalcon:
                bool v = Sim.Kind == ShotKind.VoidFalcon; _mat = Res.Mat("Ultimates/spirit_form", ("tint", _tint), ("dark", v ? new Color(.06f, .01f, .16f) : new Color(.5f, .24f, .05f)), ("grain", v ? 0f : 1f)); _body = Add(EffectMeshes.Falcon, _mat, true); _body.Scale = Vector3.One * 1.15f * big;
                if (v) { _extraMat = Res.Mat("Ultimates/singularity", ("tint", _tint), ("power", .55f)); _extra = Add(new QuadMesh { Size = Vector2.One * 2.6f }, _extraMat); } break;
            case ShotKind.Fireball: _mat = Res.Mat("Ultimates/flame_ball", ("tint", _tint)); _body = Add(EffectMeshes.FireBody, _mat); _body.Scale = Vector3.One * 1.25f * big; break;
            case ShotKind.Crescent: _mat = Res.Mat("Ultimates/crescent_wave", ("tint", _tint)); _body = Add(EffectMeshes.Crescent, _mat); _body.Scale = Vector3.One * 1.2f * big; _body.RotationDegrees = new(0, 0, (Sim.Id & 1) == 0 ? 38 : -38); break;
            case ShotKind.Cyclone: _mat = Res.Mat("Ultimates/cyclone_ribbon", ("tint", _tint)); _body = Add(EffectMeshes.CycloneRibbons("jutsuCyclone", 9, 3.6f, .35f, 1.5f, 1.6f, .55f), _mat); _body.Scale = Vector3.One * big; break;
            case ShotKind.IceFangs: _mat = Res.Mat("Ultimates/ice_crystal"); _body = new MeshInstance3D(); AddChild(_body); _lastFang = Sim.Pos; break;
            case ShotKind.Lightning: _mat = Res.Mat("Ultimates/lightning_bolt", ("tint", _tint), ("reveal", 0f), ("width", 1.5f * big)); _body = Add(EffectMeshes.Bolt(new(0, 15, 0), default, Sim.Id * 7, 6), _mat); _extraMat = Res.Mat("Ultimates/rune_circle", ("tint", _tint), ("sides", 5f), ("progress", 0f), ("spin", 1.5f)); _extra = Add(new QuadMesh { Size = Vector2.One * 2.8f * big, Orientation = PlaneMesh.OrientationEnum.Y }, _extraMat); _extra.Position = new(0, .04f, 0); break;
        }
        Visible = false;
    }

    public void Capture() { _from = _to; _to = Sim.Pos; if (_from.DistanceTo(_to) > 3) _from = _to; }

    /// <summary>Returns false once it has finished fading.</summary>
    public bool Show(float alpha, float delta)
    {
        if (Sim.Delay > 0 && !Sim.Dead) return true;
        Visible = true; _time += delta; Position = _from.Lerp(_to, alpha); Rotation = new(0, Sim.Yaw, 0); _drip += delta * 60; bool drip = _drip >= 2; if (drip) _drip = 0;
        if (Sim.Dead) { _fade -= delta * (Sim.Kind is ShotKind.IceFangs or ShotKind.Lightning ? 2.2f : 7); if (_fade <= 0) return false; }
        switch (Sim.Kind)
        {
            case ShotKind.Shuriken or ShotKind.ChakraShuriken: _body.Visible = !Sim.Dead; _body.Rotation = new(.25f, _time * 34, .12f); if (drip && Sim.Kind == ShotKind.ChakraShuriken) _fx.Glow(Position, .22f, _tint, .16f, -.8f); break;
            case ShotKind.SandFalcon or ShotKind.VoidFalcon:
                _mat.Param("dissolve", 1 - _fade); float flap = Mathf.Sin(_time * 13); _body.Rotation = new(-.06f, 0, flap * .16f); _body.Position = new(0, flap * .07f, 0); _body.Scale = new Vector3(1, 1 + flap * .5f, 1) * (Sim.Owner.Team.Awakened ? 1.5f : 1.15f);
                if (_extra != null && GetViewport().GetCamera3D() is { } cam) { _extra.GlobalBasis = cam.GlobalBasis; _extraMat!.Param("power", .5f * _fade); }
                if (drip) { if (Sim.Kind == ShotKind.SandFalcon) _fx.Smoke(Position, 1, new(_tint.R * .8f, _tint.G * .62f, _tint.B * .5f, .5f), .6f, .28f, .4f, 0, .5f); else _fx.Inhale(Position, 2, _tint, 1.6f, .25f, .03f); } break;
            case ShotKind.Fireball: _mat.Param("power", _fade); if (drip) _fx.Sparks(Position, 1, _tint, 2, -Geo.Forward(Sim.Yaw) * 2, .4f, .04f, -3); break;
            case ShotKind.Crescent: _mat.Param("power", _fade); if (drip) _fx.Sparks(Position + _fx.Dir() * .9f, 1, _tint, 1.5f, default, .3f, .035f, 0); break;
            case ShotKind.Cyclone: _mat.Param("power", _fade); _body.Rotation = new(0, _time * 9, 0); if (drip) { _fx.Smoke(Position, 1, new(.7f, .85f, .78f, .28f), 2.4f, .4f, .5f, .4f, .8f); _fx.Shards(Position + Vector3.Up, 1, _tint, 4, Vector3.Up, .07f, .6f, Sprite.Leaf); } break;
            case ShotKind.IceFangs:
                _mat.Param("grow", 1.2f); while (!Sim.Dead && _lastFang.DistanceTo(Sim.Pos) > .85f) { var step = (Sim.Pos - _lastFang).Normalized() * .85f; _lastFang += step; Fang(_lastFang); }
                foreach (var n in _body.GetChildren()) if (n is MeshInstance3D m) { float age = (float)m.GetMeta("age") + delta; m.SetMeta("age", age); float g = Mathf.Clamp(age * 9, 0, 1) * Mathf.Clamp((.85f - age) * 5, 0, 1); ((ShaderMaterial)m.MaterialOverride).Param("grow", g * 1.1f); if (age > .9f) m.QueueFree(); }
                if (Sim.Dead) { _fade = Math.Max(_fade, .05f); if (_body.GetChildCount() == 0) return false; } break;
            case ShotKind.Lightning: int age2 = Sim.Dead ? 60 : Sim.Age; _extraMat!.Param("progress", Mathf.Clamp(age2 / 14f, 0, 1)); _extraMat!.Param("fade", Mathf.Clamp((44 - age2) / 16f, 0, 1)); _mat.Param("reveal", age2 >= 17 ? 1f : 0f); _mat.Param("fade", Mathf.Clamp(1 - (age2 - 18) / 14f, 0, 1)); break;
        }
        return true;
    }

    private void Fang(Vector3 at)
    {
        int k = _fangs++; var m = new MeshInstance3D { Mesh = EffectMeshes.IceCluster(k % 4, 5, .42f, 1.5f, .35f), MaterialOverride = Res.Mat("Ultimates/ice_crystal", ("grow", 0f)), TopLevel = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; m.SetMeta("age", 0f);
        _body.AddChild(m); m.GlobalPosition = at with { Y = 0 }; m.Rotation = new(.35f, Sim.Yaw, 0); m.Scale = Vector3.One * (.8f + k % 3 * .18f); _fx.Shards(at, 2, new(.7f, .93f, 1), 4, Vector3.Up, .07f, .5f); _fx.Smoke(at, 1, new(.85f, .95f, 1, .4f), 1, .35f, .5f);
    }
}
