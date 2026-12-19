using System.Collections.Generic;
using Duskbreaker.Anim;
using Duskbreaker.Core;
using Godot;

namespace Duskbreaker.Vfx;

/// <summary>Smear behind a blade or limb: a strip through its recent positions, curved between samples, cut up by the ribbon shader.</summary>
public partial class RibbonTrail : MeshInstance3D
{
    private struct Sample { public Vector3 Tip, Root; public float Age; public bool Gap; }
    private const float Life = .2f;
    private readonly List<Sample> _s = new(32);
    private readonly ImmediateMesh _mesh = new();
    private ShaderMaterial _mat = null!;
    public Color Tint = Colors.White;
    public float Width = 1;

    public override void _Ready()
    {
        TopLevel = true; GlobalTransform = Transform3D.Identity; Mesh = _mesh; CastShadow = ShadowCastingSetting.Off; ExtraCullMargin = 30; PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        _mat = Res.Mat("Vfx/ribbon_trail", ("tint", Tint)); MaterialOverride = _mat;
    }

    public void Push(Vector3 tip, Vector3 root) => _s.Add(new Sample { Tip = tip, Root = root });
    public void Break() { if (_s.Count > 0 && !_s[^1].Gap) { var l = _s[^1]; l.Gap = true; _s[^1] = l; } }
    public void Clear() => _s.Clear();

    public void Advance(float delta)
    {
        for (int i = 0; i < _s.Count; i++) { var x = _s[i]; x.Age += delta; _s[i] = x; }
        _s.RemoveAll(x => x.Age > Life); _mesh.ClearSurfaces(); Visible = _s.Count > 2; if (!Visible) return;
        _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles); int made = 0;
        for (int i = 0; i + 1 < _s.Count; i++)
        {
            if (_s[i].Gap) continue;
            var a = _s[i]; var b = _s[i + 1]; var p = i > 0 && !_s[i - 1].Gap ? _s[i - 1] : a; var n = i + 2 < _s.Count && !b.Gap ? _s[i + 2] : b; const int sub = 4;
            for (int k = 0; k < sub; k++)
            {
                float t0 = k / (float)sub, t1 = (k + 1) / (float)sub; Vector3 T0 = a.Tip.CubicInterpolate(b.Tip, p.Tip, n.Tip, t0), T1 = a.Tip.CubicInterpolate(b.Tip, p.Tip, n.Tip, t1), R0 = a.Root.CubicInterpolate(b.Root, p.Root, n.Root, t0), R1 = a.Root.CubicInterpolate(b.Root, p.Root, n.Root, t1); float u0 = Mathf.Lerp(a.Age, b.Age, t0) / Life, u1 = Mathf.Lerp(a.Age, b.Age, t1) / Life;
                R0 = T0.Lerp(R0, Width); R1 = T1.Lerp(R1, Width); V(T0, u0, 1); V(R0, u0, 0); V(T1, u1, 1); V(T1, u1, 1); V(R0, u0, 0); V(R1, u1, 0); made++;
            }
        }
        if (made == 0) { V(default, 1, 0); V(default, 1, 0); V(default, 1, 0); }
        _mesh.SurfaceEnd();
        void V(Vector3 v, float u, float w) { _mesh.SurfaceSetUV(new(u, w)); _mesh.SurfaceAddVertex(v); }
    }
}

/// <summary>A fixed pool of fading body copies. Each keeps its own skeleton pose and material.</summary>
public partial class AfterimagePool : Node3D
{
    private sealed class Ghost { public required Skeleton3D Rig; public required ShaderMaterial Mat; public float Left; }
    private readonly List<Ghost> _pool = new();
    private readonly MeshInstance3D _source; private readonly Skeleton3D _rig; private readonly Color _tint; private int _next;

    public AfterimagePool(MeshInstance3D source, Skeleton3D rig, Color tint) => (_source, _rig, _tint) = (source, rig, tint);
    public AfterimagePool() : this(null!, null!, Colors.White) { }

    public void Snap(int limit, Color? tint = null, float life = .26f)
    {
        if (limit <= 0) return;
        if (_pool.Count < limit)
        {
            var rig = new Skeleton3D { TopLevel = true, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; for (int i = 0; i < _rig.GetBoneCount(); i++) { rig.AddBone(_rig.GetBoneName(i)); rig.SetBoneParent(i, _rig.GetBoneParent(i)); rig.SetBoneRest(i, _rig.GetBoneRest(i)); }
            var mat = Res.Mat("Characters/afterimage"); AddChild(rig); var m = new MeshInstance3D { Mesh = _source.Mesh, Skin = _source.Skin, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 1.5f }; rig.AddChild(m); m.Skeleton = m.GetPathTo(rig); _pool.Add(new Ghost { Rig = rig, Mat = mat });
        }
        var g = _pool[_next++ % _pool.Count]; g.Left = life; g.Rig.GlobalTransform = _rig.GlobalTransform; for (int i = 0; i < RigData.Bones; i++) { g.Rig.SetBonePosePosition(i, _rig.GetBonePosePosition(i)); g.Rig.SetBonePoseRotation(i, _rig.GetBonePoseRotation(i)); }
        g.Mat.Param("tint", tint ?? _tint); g.Rig.Visible = true;
    }

    public void Advance(float delta) { foreach (var g in _pool) { if (g.Left <= 0) continue; g.Left -= delta; g.Rig.Visible = g.Left > 0; g.Mat.Param("fade", Mathf.Clamp(g.Left / .26f, 0, 1)); } }
}
