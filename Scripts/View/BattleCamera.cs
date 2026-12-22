using System;
using Duskbreaker.Combat;
using Duskbreaker.Settings;
using Godot;

namespace Duskbreaker.View;

/// <summary>
/// Arena camera: over the player's shoulder at range, turning side-on as the fighters close in. It swings slowly so stick directions stay
/// readable, snaps wider on launches, kicks the field of view on dashes and whips round on substitutions.
/// </summary>
public partial class BattleCamera : Camera3D
{
    private readonly RandomNumberGenerator _rng = new();
    private float _yaw, _side = 1, _dist = 7, _height = 2, _kick, _shake, _roll, _whip, _time, _settle, _zoom, _combo;
    private Vector3 _off, _vel; // spring offset from hits: pushed along the blow, then settles
    private Vector3 _focus = new(0, 1.2f, 0);
    private const float BaseFov = 50;
    /// <summary>Camera axis on the ground, for turning stick input into world movement.</summary>
    public Vector3 FlatRight => new(Mathf.Cos(_yaw), 0, -Mathf.Sin(_yaw));
    public Vector3 FlatForward => new(-Mathf.Sin(_yaw), 0, -Mathf.Cos(_yaw));

    public override void _Ready() { PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; Near = .08f; Far = 320; Fov = BaseFov; }

    public void Kick(float degrees) { if (Math.Abs(degrees) > Math.Abs(_kick)) _kick = degrees; }
    /// <summary>A hit lands: the camera recoils along the blow (m/s), snaps in by a few degrees and tightens the framing for the length of the combo.</summary>
    public void Punch(Vector3 dir, float push, float zoomDegrees)
    {
        float m = GraphicsSettings.Motion; _vel += Geo.Flat(dir).Normalized() * push * m; _zoom = Math.Max(_zoom, zoomDegrees * m); _combo = Math.Min(1, _combo + .3f);
    }
    public void Shake(float amount) => _shake = Math.Min(1, Math.Max(_shake, amount * GraphicsSettings.Motion));
    public void Roll(float radians) => _roll = radians * GraphicsSettings.Motion;
    public void Whip() => _whip = .28f;
    public void Snap() => _settle = 1;

    /// <param name="closeness">0 normal, 1 for the finishing blow: pulls in on the pair.</param>
    public void Track(Vector3 me, Vector3 foe, float delta, float closeness = 0)
    {
        _time += delta; var d = Geo.Flat(foe - me); float sep = d.Length(); float toFoe = sep > .3f ? Mathf.Atan2(-d.X, -d.Z) : _yaw; // camera yaw that looks straight at the foe
        float near = 1 - Mathf.Clamp((sep - 2) / 9, 0, 1), off = Mathf.DegToRad(Mathf.Lerp(20, 66, near)); float rel = Mathf.AngleDifference(toFoe, _yaw);
        if (Math.Abs(rel) > .12f && Math.Sign(rel) != _side && Math.Abs(rel) < 2.6f) _side = Math.Sign(rel);
        float want = toFoe + _side * off, gap = Mathf.AngleDifference(_yaw, want); bool snap = _settle > 0; _settle = 0; _whip = Math.Max(0, _whip - delta);
        // dead zone: small drifts do not turn the view
        float slack = Mathf.DegToRad(Mathf.Lerp(6, 20, near)), push = Math.Abs(gap) <= slack ? 0 : gap - Math.Sign(gap) * slack; _yaw += snap ? gap : push * (1 - Mathf.Exp(-delta * (_whip > 0 ? 13 : 3.2f)));
        float top = Math.Max(me.Y, foe.Y), loose = 3.2f + sep * .55f + top * .5f, fit = Math.Max(3.2f, (sep * .5f + 1.6f) / .72f) + top * .3f; // fit keeps both fighters in frame with a margin
        float zoom = Math.Min(Mathf.Lerp(loose, 3.4f, closeness * .8f), Mathf.Lerp(loose, fit, _combo * .8f)), tall = Mathf.Lerp(1.5f + sep * .1f + top * .3f, 1.1f, closeness);
        var mid = me.Lerp(foe, Mathf.Lerp(.42f, .55f, closeness)); mid.Y = 1.02f + (me.Y + foe.Y) * .5f; float k(float r) => snap ? 1 : 1 - Mathf.Exp(-delta * r);
        _focus = _focus.Lerp(mid, k(_whip > 0 ? 12 : 8)); _dist = Mathf.Lerp(_dist, zoom, k(zoom > _dist ? 7 : 2.6f)); _height = Mathf.Lerp(_height, tall, k(4));
        _kick = Mathf.MoveToward(_kick, 0, delta * 26); _zoom = Mathf.MoveToward(_zoom, 0, delta * 30); _combo = Mathf.MoveToward(_combo, 0, delta * .7f);
        for (float left = Math.Min(delta, .05f); left > 0; left -= .01f) { float h = Math.Min(left, .01f); _vel += (-_off * 900 - _vel * 40) * h; _off += _vel * h; } _shake = Mathf.MoveToward(_shake, 0, delta * 2.6f); _roll = Mathf.Lerp(_roll, 0, 1 - Mathf.Exp(-delta * 7));
        float s = _shake * _shake * .38f; var jit = new Vector3(Mathf.Sin(_time * 71) + Mathf.Sin(_time * 43 + 1), Mathf.Sin(_time * 63 + 2) + Mathf.Sin(_time * 37), 0) * s * .5f;
        var back = -FlatForward; var pos = _focus + back * _dist; pos.Y = Math.Max(.35f, _height); float r = Geo.Flat(pos).Length(), max = CombatWorld.Radius + 1.4f; if (r > max) { pos.X *= max / r; pos.Z *= max / r; pos.Y += (r - max) * .28f; }
        Fov = Mathf.Lerp(Fov, BaseFov + _kick * Mathf.Lerp(.5f, 1, GraphicsSettings.Motion) - closeness * 8 - _zoom, snap ? 1 : 1 - Mathf.Exp(-delta * 16));
        LookAtFromPosition(pos, _focus + new Vector3(0, .12f, 0)); if (_roll != 0) RotateObjectLocal(Vector3.Back, _roll); Position += Basis * jit + _off;
    }
}
