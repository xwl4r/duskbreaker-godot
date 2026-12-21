using System;
using Duskbreaker.Anim;
using Duskbreaker.Combat;
using Duskbreaker.Core;
using Duskbreaker.Settings;
using Duskbreaker.Vfx;
using Godot;

namespace Duskbreaker.View;

/// <summary>Colours of one palette. Tint alpha is the strength; the original palette has none.</summary>
public sealed record Palette(string NameKey, Vector4 Tint, Color? Element, int Price = 0, int Level = 0, bool Tournament = false)
{
    public static readonly Palette[] All =
    {
        new("sk0", default, null), new("sk1", new(.5f, .8f, 1.35f, .62f), new Color("7fd0ff"), Price: 120), new("sk2", new(1.3f, .35f, .3f, .7f), new Color("ff5a3c"), Price: 200),
        new("sk3", new(1.4f, 1.05f, .4f, .7f), new Color("ffc94a"), Level: 8), new("shadow", new(.62f, .34f, 1.1f, .86f), new Color("8f55ff"), Tournament: true),
    };
}

/// <summary>Draws one fighter: model, cel and ink materials, trail, afterimages, guard sphere, aura. Poses are interpolated between 60 Hz ticks, so it stays smooth at 120 fps.</summary>
public partial class FighterView : Node3D
{
    public Fighter? Sim;
    public FighterDef Def = null!;
    public Color Element;
    public ShaderMaterial Toon = null!, Ink = null!;
    /// <summary>While set, a cinematic places the fighter and the simulation is ignored.</summary>
    public bool Directed;

    private Skeleton3D _skeleton = null!;
    private MeshInstance3D _face = null!, _body = null!;
    private MeshInstance3D _shield = null!, _aura = null!, _blob = null!;
    private ShaderMaterial _shieldMat = null!, _auraMat = null!;
    private RibbonTrail _trail = null!, _trail2 = null!;
    private AfterimagePool _ghosts = null!;
    private readonly Quaternion[] _from = new Quaternion[RigData.Bones], _to = new Quaternion[RigData.Bones];
    private Vector3 _hipFrom, _hipTo, _posFrom, _posTo;
    private int _flashSeen;
    private float _yawFrom, _yawTo, _flash, _shieldAlpha, _shieldHit, _shieldBurst = 1, _gold, _awaken, _blink = 2, _auraPower;
    private readonly int[] _bone = new int[RigData.Bones]; // the importer orders bones its own way
    private readonly float[] _morph = new float[3];
    private int _ghostTick; private bool _wasPresent = true;
    private PoseAnimator _actor = null!; private int _actorFrame; private float _actorAccum;
    /// <summary>Extra expression for cinematics: 0 calm, 1 hurt, 2 shout.</summary>
    public int Expression;

    public static FighterView Create(FighterDef def, int palette, bool mirror = false)
    {
        var v = new FighterView { Def = def, Name = def.English }; var p = Palette.All[mirror ? (palette == 1 ? 2 : 1) : palette]; v.Element = p.Element ?? def.Element;
        var scene = GD.Load<PackedScene>(def.Model).Instantiate<Node3D>(); v.AddChild(scene); scene.Scale = Vector3.One * def.Scale; v._skeleton = Find<Skeleton3D>(scene)!; v._body = (MeshInstance3D)v._skeleton.FindChild("Body", true, false); v._face = (MeshInstance3D)v._skeleton.FindChild("Face", true, false);
        for (int i = 0; i < RigData.Bones; i++) v._bone[i] = v._skeleton.FindBone(RigData.Names[i]);
        var tex = ((BaseMaterial3D)v._body.Mesh.SurfaceGetMaterial(0)).AlbedoTexture;
        v.Toon = Res.Mat("Characters/anime_toon", ("albedo_tex", tex), ("palette", p.Tint), ("element", v.Element)); v.Ink = Res.Mat("Characters/ink_outline");
        foreach (var m in new[] { v._body, v._face }) { m.MaterialOverride = v.Toon; m.Layers = 3; m.ExtraCullMargin = 1.5f; }
        return v;
    }

    private static T? Find<T>(Node n) where T : class { if (n is T t) return t; foreach (var c in n.GetChildren()) if (Find<T>(c) is { } r) return r; return null; }

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; _actor = new PoseAnimator(new RigData(Def.Id), Def.Scale, Def.IdlePose); for (int i = 0; i < _to.Length; i++) _from[i] = _to[i] = Quaternion.Identity;
        _shieldMat = Res.Mat("Characters/guard_shield"); _shield = Add(new SphereMesh { Radius = 1.12f, Height = 2.24f, RadialSegments = 40, Rings = 20 }, _shieldMat, new(0, .98f * Def.Scale, 0));
        _auraMat = Res.Mat("Characters/aura", ("tint", Element)); var shell = new MeshForge(); shell.Sheet(40, 14, (u, w) => { float r = Mathf.Lerp(.62f, .34f, w) * (1 + .2f * Mathf.Sin(w * 3)); return new(Mathf.Sin(u * Mathf.Tau) * r, w * 2.5f, Mathf.Cos(u * Mathf.Tau) * r); }, (_, _) => Colors.White); _aura = Add(shell.Build(), _auraMat, default); _aura.Scale = Vector3.One * Def.Scale;
        _blob = Add(new QuadMesh { Size = Vector2.One * 1.25f, Orientation = PlaneMesh.OrientationEnum.Y }, new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new(0, 0, 0, .42f), AlbedoTexture = new GradientTexture2D { Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(.5f, .5f), FillTo = new(.5f, 0), Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0) }, Offsets = new[] { .1f, 1f } } } }, new(0, .02f, 0)); _blob.TopLevel = true;
        _trail = new RibbonTrail { Tint = Element }; AddChild(_trail); _trail2 = new RibbonTrail { Tint = Element }; AddChild(_trail2); _ghosts = new AfterimagePool(_body, _skeleton, Element); AddChild(_ghosts);
        GraphicsSettings.Changed += ApplyGraphics; ApplyGraphics(); if (Sim != null) { Capture(); Capture(); }
    }

    public override void _ExitTree() => GraphicsSettings.Changed -= ApplyGraphics;

    private MeshInstance3D Add(Mesh mesh, Material mat, Vector3 at) { var m = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false }; AddChild(m); return m; }

    private void ApplyGraphics()
    {
        Toon.NextPass = GraphicsSettings.Outlines ? Ink : null; Toon.Param("rim_strength", GraphicsSettings.Outlines ? 1f : 0f); bool soft = GraphicsSettings.Shadows == 0; _blob.Visible = soft;
        foreach (var m in new[] { _body, _face }) m.CastShadow = soft ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
    }

    public void SetMood(Arenas.ArenaMood mood) { Toon.Param("shade_tint", mood.Shade.Lerp(new Color(.72f, .62f, .74f), .45f)); Toon.Param("rim_color", mood.Rim); Ink.Param("ink", mood.Ink); }

    public Vector3 Chest => _skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(_bone[RigData.Chest]).Origin + new Vector3(0, .1f, 0);
    public Transform3D Bone(int b) => _skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(_bone[b]);
    public Vector3 WeaponTip => Bone(RigData.HandR) * new Vector3(0, .14f, .94f);
    public AfterimagePool Ghosts => _ghosts;
    public MeshInstance3D[] Meshes => new[] { _body, _face };
    /// <summary>Set to walk in place through the run cycle during a cinematic.</summary>
    public float? WalkPhase;

    /// <summary>Stores the pose of a finished tick; rendering blends from the previous one.</summary>
    public void Capture()
    {
        if (Sim is not { } s || Directed) return;
        _to.CopyTo(_from, 0); s.Anim.Local.CopyTo(_to, 0); _hipFrom = _hipTo; _hipTo = s.Anim.HipPos; _posFrom = _posTo; _posTo = s.Pos; _yawFrom = _yawTo; _yawTo = s.Yaw;
        if (_posFrom.DistanceTo(_posTo) > 1.6f || s.Present && !_wasPresent) { _posFrom = _posTo; _yawFrom = _yawTo; _trail.Clear(); _trail2.Clear(); }
        _wasPresent = s.Present;
        float v = s.Vel.Length(); bool ghost = s.Present && s.Hitstop == 0 && (s.State is FighterState.ChakraDash or FighterState.BackDash or FighterState.NinjaMove || s.State == FighterState.UltimateRush && s.Frame > 20 || s.IsAttacking && v > 12 || s.Team.Awakened && v > 6 || s.State == FighterState.Sprint);
        if (ghost && ++_ghostTick % (s.State == FighterState.Sprint ? 5 : 2) == 0) _ghosts.Snap(GraphicsSettings.Ghosts, s.State is FighterState.ChakraDash ? new Color(.45f, .75f, 1) : Element);
    }

    /// <summary>Plays poses outside the simulation: menus, portraits and ultimates.</summary>
    public PoseAnimator Actor => _actor;
    public void Act(params PoseKey[] keys) { _actor.Play(keys); _actorFrame = 0; _actorAccum = 0; }

    public void Place(Vector3 pos, float yaw) { _posFrom = _posTo = pos; _yawFrom = _yawTo = yaw; }
    public Vector3 Where => _posTo;
    public float Yaw => _yawTo;

    /// <summary>Advances the actor pose at 60 Hz whatever the frame rate is.</summary>
    public void Perform(float delta, float time, bool grounded = true, float wind = 0)
    {
        _actorAccum += delta * 60; int steps = 0;
        while (_actorAccum >= 1 && steps++ < 8)
        {
            _actorAccum -= 1; _actorFrame++; if (WalkPhase is { } p) _actor.Toward(_actor.Run(Def.IdlePose, p, 0, 0, true, false, Def.Blade), 9); else if (_actor.Playing) _actor.Sequence(_actorFrame, 1); else _actor.Toward(_actor.Idle(Def.IdlePose, time, 0), 10);
            _actor.Solve(default, 0, grounded, wind, 0, time, 0, 0); _to.CopyTo(_from, 0); _actor.Local.CopyTo(_to, 0); _hipFrom = _hipTo; _hipTo = _actor.HipPos;
        }
        Show(Math.Min(1, _actorAccum), delta);
    }

    /// <summary>Draws the blend between the last two ticks.</summary>
    public void Show(float alpha, float delta)
    {
        var s = Directed ? null : Sim; Visible = s?.Present ?? true; _blob.GlobalPosition = new(_posTo.X, .02f, _posTo.Z); if (!Visible) return;
        Position = _posFrom.Lerp(_posTo, alpha); Rotation = new(0, Mathf.LerpAngle(_yawFrom, _yawTo, alpha), 0);
        if (s is { Hitstop: > 0, Flash: > 0 }) Position += new Vector3(Mathf.Sin(s.Frame * 9 + s.Hitstop * 2.4f), 0, Mathf.Cos(s.Hitstop * 2.4f)) * .045f * GraphicsSettings.Motion;
        for (int i = 0; i < RigData.Bones; i++) _skeleton.SetBonePoseRotation(_bone[i], _from[i].Slerp(_to[i], alpha)); _skeleton.SetBonePosePosition(_bone[0], _hipFrom.Lerp(_hipTo, alpha));
        int fl = s?.Flash ?? 0; if (fl > _flashSeen) _flash = 1; _flashSeen = fl; _flash = Mathf.MoveToward(_flash, 0, delta * 14); Toon.Param("flash", _flash * (GraphicsSettings.Calm ? .12f : .32f)); // a pop on each new hit, then a quick fade
        _awaken = Mathf.MoveToward(_awaken, s?.Team.Awakened == true ? 1 : 0, delta * 2); Toon.Param("awaken", _awaken); Ink.Param("glow", Element.Rgb() * _awaken * .5f);
        Faces(s, delta); Shields(s, delta);
        if (s != null) Trails(s);
        _trail.Advance(delta); _trail2.Advance(delta); _ghosts.Advance(delta);
    }

    private void Faces(Fighter? s, float delta)
    {
        int want = Expression; if (s != null) want = s.IsHurt || s.State is FighterState.Knockdown or FighterState.KO ? 1 : s.Move is { ImpactTier: >= ImpactTier.Heavy } || s.State is FighterState.Charge or FighterState.UltimateRush or FighterState.AwakenCut or FighterState.JutsuCast or FighterState.Clash ? 2 : 0;
        _blink -= delta; if (_blink < -.12f) _blink = 1.5f + GD.Randf() * 3.5f;
        for (int i = 0; i < 3; i++) { float t = i == 2 ? (want == 0 && _blink < 0 ? 1 : 0) : want == i + 1 ? 1 : 0; _morph[i] = Mathf.MoveToward(_morph[i], t, delta * 16); _face.SetBlendShapeValue(i, _morph[i]); }
    }

    public void ShieldHit(bool perfect) { _shieldHit = 1; _shieldAlpha = 1; if (perfect) _gold = 1; }
    public void ShieldBreak() { _shieldBurst = 0; _shieldAlpha = 1; }

    private void Shields(Fighter? s, float delta)
    {
        bool up = s?.State is FighterState.Guard; _shieldAlpha = Mathf.MoveToward(_shieldAlpha, up ? 1 : 0, delta * (up ? 12 : 5)); _shieldHit = Mathf.MoveToward(_shieldHit, 0, delta * 5); _gold = Mathf.MoveToward(_gold, 0, delta * 2.2f); _shieldBurst = Mathf.MoveToward(_shieldBurst, 1, delta * 1.7f);
        bool burst = _shieldBurst < 1; _shield.Visible = _shieldAlpha > .01f || burst || _gold > 0;
        if (_shield.Visible) { _shieldMat.Param("health", burst ? 0f : (s?.Guard ?? 100) / 100f); _shieldMat.Param("hit", _shieldHit); _shieldMat.Param("burst", burst ? _shieldBurst : 0f); _shieldMat.Param("gold", _gold); _shieldMat.Param("alpha", burst ? 1 : Math.Max(_shieldAlpha * .85f, _gold)); _shield.Scale = Vector3.One * (1 + _shieldHit * .04f + _gold * .12f); }
        float aura = s == null ? AuraPower : s.State is FighterState.Charge or FighterState.AwakenCut ? 1 : s.State == FighterState.UltimateRush ? .9f : s.Team.Awakened ? .42f : s.State == FighterState.ChakraDash ? .6f : 0; _auraPower = Mathf.Lerp(_auraPower, aura, Math.Min(1, delta * 9)); _aura.Visible = _auraPower > .02f; _auraMat.Param("power", _auraPower);
    }

    /// <summary>Aura level while a cinematic directs the fighter.</summary>
    public float AuraPower;

    public (Vector3 Tip, Vector3 Root) Limb(HitboxSocket s) => s switch
    {
        HitboxSocket.RightHand => (Bone(8) * new Vector3(0, -.2f, 0), Bone(7) * new Vector3(0, -.05f, 0)), HitboxSocket.LeftHand => (Bone(5) * new Vector3(0, -.2f, 0), Bone(4) * new Vector3(0, -.05f, 0)),
        HitboxSocket.RightFoot => (Bone(14) * new Vector3(0, -.08f, .2f), Bone(13) * new Vector3(0, -.15f, 0)), HitboxSocket.LeftFoot => (Bone(11) * new Vector3(0, -.08f, .2f), Bone(10) * new Vector3(0, -.15f, 0)), _ => (WeaponTip, Bone(8) * new Vector3(0, -.02f, .25f)),
    };

    private void Trails(Fighter s)
    {
        bool on = s.IsAttacking && s.Hitstop == 0 && s.Frame >= s.Move!.Startup - 4 && s.Frame <= s.Move.LastHitFrame + 5;
        if (on) { var m = s.Move!; var (t, r) = Limb(m.HitboxSocket); _trail.Width = m.ImpactTier >= ImpactTier.Heavy ? 1 : .75f; _trail.Push(t, r); if (Def.Id == "reem" && m.HitboxSocket is HitboxSocket.RightHand or HitboxSocket.LeftHand) { var (a, b) = Limb(m.HitboxSocket == HitboxSocket.RightHand ? HitboxSocket.LeftHand : HitboxSocket.RightHand); _trail2.Push(a, b); } }
        else { _trail.Break(); _trail2.Break(); }
    }

    /// <summary>Trail control for cinematics.</summary>
    public void SmearNow(HitboxSocket s, bool on) { if (on) { var (t, r) = Limb(s); _trail.Push(t, r); } else _trail.Break(); }
}
