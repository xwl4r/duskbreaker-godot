using System;
using Godot;
using P = Duskbreaker.Anim.PoseLibrary;

namespace Duskbreaker.Anim;

/// <summary>One key of a pose sequence. Spin turns are whole body revolutions finished during the key.</summary>
public readonly record struct PoseKey(int Frame, string Pose, float Frames, float SpinY = 0, float SpinX = 0, bool Snap = false);

/// <summary>
/// Blends poses at 60 Hz and solves the skeleton. Part of the simulation: hitboxes are attached to the joints it produces.
/// Keys ease with a quintic snap and overshoot into the follow-through; joints lag behind each other from the hips outward.
/// </summary>
public sealed class PoseAnimator
{
    public readonly RigData Rig;
    public readonly float[] Current = new float[P.Channels];
    public readonly Quaternion[] Local = new Quaternion[RigData.Bones];
    public readonly Transform3D[] World = new Transform3D[RigData.Bones];
    /// <summary>Hip position relative to the fighter origin, after settling the lowest joint on the ground.</summary>
    public Vector3 HipPos;
    public float Lift;

    private readonly float[] _from = new float[P.Channels], _lag = new float[P.Channels], _loco = new float[P.Channels], _view = new float[P.Channels];
    // spring layers on top of the keyed pose: hit recoil, landing dip, acceleration lean, airborne stretch
    private float _kx, _kv, _kl, _kdir, _dx, _dv, _acc, _prevFwd, _hold, _airV, _airW, _fallV, _tailY, _prevYaw;
    private bool _wasGround = true;
    private readonly (float Tempo, float Breath, float Sway, float Bounce) _style;
    private readonly float _scale;
    private PoseKey[]? _seq;
    private int _key = -1;
    private float _keyTime, _ground = 1, _tail0, _tail1, _tail2, _lookX, _lookY;

    private static readonly (int Bone, float Radius)[] GroundPoints = { (11, .09f), (14, .09f), (10, .07f), (13, .07f), (0, .12f), (1, .13f), (2, 0), (5, .06f), (8, .06f) };

    public PoseAnimator(RigData rig, float scale, string pose)
    {
        Rig = rig; _scale = scale; P.Get(pose).CopyTo(Current, 0);
        // idle character: tempo, breath depth, weight shift, spring in the knees
        _style = rig.Id switch { "ghaith" => (.6f, 1.5f, .8f, 0f), "layl" => (.75f, .55f, .4f, 0f), "raad" => (1.5f, 1f, 1.2f, 1f), "jamra" => (1.25f, .9f, 1f, .55f), "reem" => (1.2f, .9f, 1.1f, .6f), "eclipse" => (.65f, .7f, .5f, 0f), _ => (1f, 1f, 1f, .25f) };
        foreach (var (a, b, v) in new[] { (6, 9, .12f), (9, 12, .26f), (12, 15, .2f), (15, 16, .4f), (16, 19, .2f), (19, 20, .4f), (20, 23, .06f), (23, 24, .36f), (24, 25, .4f), (25, 28, .06f), (28, 29, .36f), (29, 30, .4f), (30, 32, .5f) })
            Array.Fill(_lag, v, a, b - a);
    }

    public bool Playing => _seq != null;

    public void Play(params PoseKey[] seq) { _seq = seq; _key = -1; _keyTime = 0; }
    public void Stop() { _seq = null; _key = -1; }

    /// <summary>Jump straight into a reaction pose, so a hit reads on its first frame.</summary>
    public void Jolt(string pose, float amount)
    {
        var t = P.Get(pose); Unwrap(Current, t); _kv = Math.Max(_kv, 7 * amount * .8f);
        for (int i = 0; i < P.Channels; i++) Current[i] = Mathf.Lerp(Current[i], t[i] * 1.12f, amount);
    }

    /// <summary>Advances a key sequence. <paramref name="frame"/> is the state's frame counter.</summary>
    public void Sequence(int frame, float speed)
    {
        if (_seq == null) return;
        int k = 0; for (int i = 0; i < _seq.Length; i++) if (frame >= _seq[i].Frame) k = i;
        ref readonly var q = ref _seq[k]; var t = P.Get(q.Pose);
        if (k != _key)
        {
            _key = k; _keyTime = 0; Current.CopyTo(_from, 0); Unwrap(_from, t);
            float kick = Reaction(q.Pose, out float dir); if (kick > 0) { _kv = Math.Max(_kv, 7 * kick); _kdir = dir; }
            _from[P.Body] -= q.SpinX * Mathf.Tau; _from[P.Body + 1] -= q.SpinY * Mathf.Tau;
        }
        _keyTime += speed;
        float u = _keyTime / q.Frames, w = q.Frames < 5 ? .7f : .35f; bool spin = q.SpinX != 0 || q.SpinY != 0;
        float over = spin ? 0 : .11f * (1 - Mathf.Exp(-Math.Max(0, _keyTime - q.Frames * 1.3f) * .23f));
        for (int j = 0; j < P.Channels; j++)
        {
            float x = Mathf.Clamp(u - _lag[j] * w, 0, 1), r = 1 - x, e = spin && j < 6 ? 1 - r * r : 1 - r * r * r * r * r;
            Current[j] = _from[j] + (t[j] - _from[j]) * (e + (j < 3 ? 0 : over));
        }
    }

    /// <summary>Eases toward a looping pose (idle, run, guard...).</summary>
    public void Toward(float[] target, float rate)
    {
        Stop(); float k = 1 - Mathf.Exp(-rate / 60f); Unwrap(Current, target);
        for (int i = 0; i < P.Channels; i++) Current[i] += (target[i] - Current[i]) * k;
    }

    public float[] Idle(string pose, float time, float phase)
    {
        var a = _loco; P.Get(pose).CopyTo(a, 0); Lift = 0;
        var (tempo, amp, sway, bounce) = _style; float t = time * tempo + phase;
        float br = Mathf.Sin(t * 2.4f), brLag = Mathf.Sin(t * 2.4f - .8f), w = Mathf.Sin(t * .8f), w2 = Mathf.Sin(t * 1.9f + 1), turn = Mathf.Sin(t * .55f), bn = bounce * (.5f + .5f * Mathf.Sin(t * 4.8f));
        a[P.Hip] += w * .03f * sway; a[P.Body] += br * .015f * amp + bn * .05f; a[P.Body + 1] += turn * .08f * sway; a[P.Body + 2] += w * .05f * sway;
        a[P.Spine] += br * .07f * amp; a[P.Spine + 1] -= Mathf.Sin(t * .55f - .5f) * .07f * sway; a[P.Spine + 2] -= w * .03f * sway;
        a[P.Head] -= brLag * .05f * amp; a[P.Head + 1] += Mathf.Sin(t * .55f - 1.1f) * .09f * sway; a[P.Head + 2] += w * .02f * sway;
        a[P.ArmL + 2] += brLag * .09f * amp + w2 * .03f * sway; a[P.ArmR + 2] += brLag * .09f * amp - w2 * .03f * sway; a[P.ArmL] += w2 * .05f * sway; a[P.ArmR] -= w2 * .05f * sway;
        a[P.ElbowL] += w2 * .08f * sway - brLag * .03f; a[P.ElbowR] -= w2 * .08f * sway + brLag * .03f;
        a[P.KneeL] += w * .1f * sway + bn * .2f + br * .02f; a[P.KneeR] += -w * .1f * sway + bn * .2f + br * .02f; a[P.LegL] -= bn * .1f + w * .03f * sway; a[P.LegR] -= bn * .1f - w * .03f * sway;
        return a;
    }

    /// <summary>Run cycle: arms swept back, deeper lean when sprinting, side-steps when strafing around the foe.</summary>
    public float[] Run(string idle, float p, float bank, float strafe, bool heavy, bool sprint, bool blade)
    {
        var a = _loco; Array.Clear(a); const float d = Mathf.Pi / 180;
        float stride = sprint ? 70 : 60, lean = sprint ? 24 : heavy ? 8 : 13;
        bool back = Math.Abs(strafe) > 2.3f; float hy = back ? (strafe - Math.Sign(strafe) * Mathf.Pi) * .5f : Mathf.Clamp(strafe, -1.2f, 1.2f), q = back ? -p : p;
        a[P.Body] = lean * d; a[P.Body + 1] = -9 * Mathf.Sin(p) * d + hy; a[P.Body + 2] = bank;
        a[P.Spine] = (heavy ? 18 : sprint ? 42 : 36) * d; a[P.Head] = -(lean + (heavy ? 12 : 32)) * d; a[P.Spine + 1] = (heavy ? -14 : 13) * Mathf.Sin(p) * d;
        Leg(a, q, P.LegL, P.KneeL, stride); Leg(a, q + Mathf.Pi, P.LegR, P.KneeR, stride);
        if (heavy && !sprint) { a[P.ArmL] = 44 * Mathf.Sin(p) * d; a[P.ArmR] = -44 * Mathf.Sin(p) * d; a[P.ArmL + 2] = a[P.ArmR + 2] = 16 * d; a[P.ElbowL] = a[P.ElbowR] = -88 * d; }
        else
        {
            float sweep = sprint ? 62 : 40; a[P.ArmL] = (sweep + 5 * Mathf.Sin(p * 2)) * d; a[P.ArmR] = (sweep - 5 * Mathf.Sin(p * 2)) * d;
            a[P.ArmL + 2] = a[P.ArmR + 2] = (sprint ? 17 : 11) * d; a[P.ElbowL] = a[P.ElbowR] = -(sprint ? 62 : 34) * d; a[P.HandL] = 18 * d; a[P.HandR] = (blade ? 60 : 18) * d;
        }
        if (strafe != 0)
        {
            Array.Copy(P.Get(idle), P.ArmL, a, P.ArmL, 8); a[P.Spine + 1] -= hy * .7f; a[P.Head + 1] -= hy * .3f;
            float k = back ? .3f : .6f; a[P.Spine] *= k; a[P.Head] *= k; a[P.Body] *= back ? .3f : .7f;
        }
        a[P.Hip] = .03f * Mathf.Sin(p); a[P.Body + 2] += .05f * Mathf.Sin(p) * (heavy ? 1.6f : 1); a[P.Head + 2] = -.05f * Mathf.Sin(p);
        Lift = (sprint ? .14f : .11f) * Math.Abs(Mathf.Cos(p));
        return a;

        static void Leg(float[] a, float q, int leg, int knee, float stride)
        {
            float s = Mathf.Sin(q), c = Mathf.Cos(q); a[leg] = (-32 - stride * s) * d; a[leg + 2] = 3 * d;
            a[knee] = (14 + 98 * Math.Max(0, c) + 16 * Math.Max(0, -s) * Math.Max(0, -c)) * d; a[knee + 1] = (s < 0 ? 22 * -s : -8 * s) * d;
        }
    }

    private static void Unwrap(float[] from, float[] to)
    {
        for (int j = 3; j < P.Channels; j++) from[j] = to[j] + Mathf.Wrap(from[j] - to[j], -Mathf.Pi, Mathf.Pi);
    }

    /// <summary>Solves the skeleton at a world placement. <paramref name="lookYaw"/>/<paramref name="lookPitch"/> steer the head.</summary>
    public void Solve(Vector3 pos, float yaw, bool grounded, float forwardSpeed, float upSpeed, float time, float lookYaw, float lookPitch)
    {
        var c = Layers(grounded, forwardSpeed, upSpeed, time); _ground += ((grounded ? 1 : 0) - _ground) * .36f;
        _lookX += (lookPitch - _lookX) * .12f; _lookY += (lookYaw - _lookY) * .12f;
        float tail = Mathf.Clamp((forwardSpeed - upSpeed) * .06f, -.3f, .72f) + Mathf.Sin(time * 2.2f) * .06f;
        _tailY += (Mathf.Clamp(-Mathf.Wrap(yaw - _prevYaw, -Mathf.Pi, Mathf.Pi) * 6, -.6f, .6f) - _tailY) * .12f; _prevYaw = yaw;
        _tail0 += (tail - .02f - _tail0) * .15f; _tail1 += (tail * .55f - _tail1) * .1f; _tail2 += (tail * .4f + Mathf.Sin(time * 5) * .08f - _tail2) * .085f;

        Local[0] = E(c[3], c[4], c[5]); Local[1] = E(c[6], c[7], c[8]); Local[2] = E(c[9] + _lookX, c[10] + _lookY, c[11]);
        Local[3] = E(c[12], c[13], c[14]); Local[4] = E(c[15], 0, 0); Local[5] = E(c[30], 0, 0);
        Local[6] = E(c[16], -c[17], -c[18]); Local[7] = E(c[19], 0, 0); Local[8] = E(c[31], 0, 0);
        float lf = -(c[3] + c[20] + c[23]), rf = -(c[3] + c[25] + c[28]);
        Local[9] = E(c[20], c[21], c[22]); Local[10] = E(c[23], 0, 0); Local[11] = E(Mathf.Lerp(.5f, Mathf.Clamp(lf, -.7f, .7f), _ground) + c[24], 0, 0);
        Local[12] = E(c[25], -c[26], -c[27]); Local[13] = E(c[28], 0, 0); Local[14] = E(Mathf.Lerp(.5f, Mathf.Clamp(rf, -.7f, .7f), _ground) + c[29], 0, 0);
        Local[15] = E(_tail0, _tailY, 0); Local[16] = E(_tail1, _tailY * .7f, 0); Local[17] = E(_tail2, _tailY * .5f, 0);

        HipPos = new Vector3(c[0], Rig.HipHeight + c[1], c[2]);
        var root = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * _scale), pos);
        World[0] = root * new Transform3D(new Basis(Local[0]), HipPos);
        for (int i = 1; i < RigData.Bones; i++) World[i] = World[RigData.Parents[i]] * new Transform3D(new Basis(Local[i]), Rig.Offsets[i]);
        float low = 9; foreach (var (b, r) in GroundPoints) low = Math.Min(low, World[b].Origin.Y - pos.Y - r * _scale);
        float dy = -low * _ground + Lift * _scale; HipPos.Y += dy / _scale;
        for (int i = 0; i < RigData.Bones; i++) World[i].Origin.Y += dy;
    }

    /// <summary>Hit strength and side of a reaction pose, 0 for the others.</summary>
    private static float Reaction(string pose, out float dir)
    {
        dir = 0;
        switch (pose)
        {
            case "hitA": case "hitC": case "hitF": case "faceA": dir = 1; return pose == "hitC" ? .7f : .55f;
            case "hitB": case "hitD": case "hitG": case "faceB": dir = -1; return pose == "hitD" ? .7f : .55f;
            case "jug": return .5f;
            case "trip": return .6f;
            case "gbrk": return .9f;
            case "blown": return 1;
            default: return 0;
        }
    }

    /// <summary>The keyed pose plus the spring layers; the keyed pose itself stays untouched.</summary>
    private float[] Layers(bool grounded, float fwd, float up, float time)
    {
        const float dt = 1f / 60; var v = _view; Current.CopyTo(v, 0);
        // hit recoil: underdamped spring, the head trails the chest
        _kv += (-380 * _kx - 13 * _kv) * dt; _kx += _kv * dt; _kl += (_kx - _kl) * .25f;
        if (_kx != 0 || _kv != 0)
        {
            float x = _kx, ax = Math.Abs(x), dir = _kdir;
            v[P.Hip + 2] -= x * .07f; v[P.Body] -= x * .25f; v[P.Body + 1] += dir * x * .5f; v[P.Body + 2] += dir * x * .15f; v[P.Spine] -= x * .5f; v[P.Spine + 2] += dir * x * .3f; v[P.Head] -= _kl * .9f;
            v[P.ArmL + 2] += ax * .5f; v[P.ArmR + 2] += ax * .5f; v[P.ElbowL] -= ax * .3f; v[P.ElbowR] -= ax * .3f; v[P.KneeL] += ax * .3f; v[P.KneeR] += ax * .3f;
            if (ax < 1e-4f && Math.Abs(_kv) < 1e-3f) _kx = _kv = _kl = 0;
        }
        // landing: knees give, then rise past rest
        if (!grounded) _fallV = Math.Min(_fallV, up); else if (!_wasGround) { _dv = Mathf.Clamp(-_fallV / 12, .15f, 1) * (_seq == null ? 7 : 3.5f); _fallV = 0; }
        _wasGround = grounded; _dv += (-290 * _dx - 11 * _dv) * dt; _dx += _dv * dt;
        if (_dx != 0 || _dv != 0)
        {
            float x = _dx; v[P.KneeL] += x * 1.6f; v[P.KneeR] += x * 1.6f; v[P.LegL] -= x * .7f; v[P.LegR] -= x * .7f; v[P.Spine] += x * .5f; v[P.Body] += x * .4f; v[P.Head] -= x * .3f; v[P.ArmL + 2] += x * .3f; v[P.ArmR + 2] += x * .3f;
            if (Math.Abs(x) < 1e-4f && Math.Abs(_dv) < 1e-3f) _dx = _dv = 0;
        }
        // a pose held at the end of a sequence (menus, victory, lying down) keeps breathing and shifting its weight
        _hold += ((_seq != null && _key == _seq.Length - 1 && _keyTime > 18 ? 1 : 0) - _hold) * .05f;
        if (_hold > .01f)
        {
            var (tempo, amp, sway, bounce) = _style; float bn = bounce * (.5f + .5f * Mathf.Sin(time * tempo * 4.8f)), t = time * tempo, br = Mathf.Sin(t * 2.4f), brLag = Mathf.Sin(t * 2.4f - .8f), w = Mathf.Sin(t * .8f) * sway;
            v[P.Spine] += br * .09f * amp * _hold; v[P.Head] -= brLag * .04f * amp * _hold; v[P.ArmL + 2] += brLag * .08f * amp * _hold; v[P.ArmR + 2] += brLag * .08f * amp * _hold; v[P.Body + 2] += w * .05f * _hold; v[P.Body + 1] += Mathf.Sin(t * .55f) * .06f * sway * _hold; v[P.KneeL] += (w * .14f + bn * .2f) * _hold; v[P.KneeR] += (-w * .14f + bn * .2f) * _hold; v[P.Hip] += w * .03f * _hold; v[P.Spine + 1] -= Mathf.Sin(t * .55f - .5f) * .08f * sway * _hold; v[P.Head + 1] += Mathf.Sin(t * .55f - 1.1f) * .1f * sway * _hold; v[P.ArmL] += w * .06f * _hold; v[P.ArmR] -= w * .06f * _hold;
        }
        bool free = _seq == null;
        // leaning into acceleration and braking, only while moving freely
        _acc += ((free && grounded ? Mathf.Clamp((fwd - _prevFwd) * 1.5f, -.3f, .3f) : 0) - _acc) * .15f; _prevFwd = fwd;
        if (Math.Abs(_acc) > 1e-3f) { v[P.Body] += _acc * .9f; v[P.Spine] += _acc * .5f; v[P.Head] -= _acc * .6f; v[P.KneeL] += Math.Abs(_acc) * .5f; v[P.KneeR] += Math.Abs(_acc) * .5f; }
        // airborne stretch: tucked going up, reaching and extending coming down
        _airW += ((free && !grounded ? 1 : 0) - _airW) * .2f; _airV += (Mathf.Clamp(up / 9, -1, 1) - _airV) * .2f;
        if (_airW > .01f)
        {
            float r = Math.Max(0, _airV) * _airW, f = Math.Max(0, -_airV) * _airW;
            v[P.KneeL] += .35f * r - .2f * f; v[P.KneeR] += .25f * r - .15f * f; v[P.LegL] -= .2f * r; v[P.LegR] -= .1f * r; v[P.Spine] += .1f * r - .08f * f; v[P.ArmL + 2] += .2f * f; v[P.ArmR + 2] += .2f * f; v[P.ArmL] -= .5f * f; v[P.ArmR] -= .5f * f; v[P.Head] -= .1f * f;
        }
        return v;
    }

    private static Quaternion E(float x, float y, float z) => Quaternion.FromEuler(new Vector3(x, y, z));

    /// <summary>Tip and base of a limb, in world space.</summary>
    public (Vector3 Tip, Vector3 Base) Socket(Combat.HitboxSocket s) => s switch
    {
        Combat.HitboxSocket.RightHand => (World[8] * new Vector3(0, -.14f, 0), World[7] * new Vector3(0, -.02f, 0)),
        Combat.HitboxSocket.LeftHand => (World[5] * new Vector3(0, -.14f, 0), World[4] * new Vector3(0, -.02f, 0)),
        Combat.HitboxSocket.RightFoot => (World[14] * new Vector3(0, -.08f, .14f), World[13] * new Vector3(0, -.12f, 0)),
        Combat.HitboxSocket.LeftFoot => (World[11] * new Vector3(0, -.08f, .14f), World[10] * new Vector3(0, -.12f, 0)),
        _ => (World[8] * new Vector3(0, .14f, .94f), World[8] * new Vector3(0, -.05f, .2f)),
    };
}
