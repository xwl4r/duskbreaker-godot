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

    private readonly float[] _from = new float[P.Channels], _lag = new float[P.Channels], _loco = new float[P.Channels];
    private readonly float _scale;
    private PoseKey[]? _seq;
    private int _key = -1;
    private float _keyTime, _ground = 1, _tail0, _tail1, _tail2, _lookX, _lookY;

    private static readonly (int Bone, float Radius)[] GroundPoints = { (11, .09f), (14, .09f), (10, .07f), (13, .07f), (0, .12f), (1, .13f), (2, 0), (5, .06f), (8, .06f) };

    public PoseAnimator(RigData rig, float scale, string pose)
    {
        Rig = rig; _scale = scale; P.Get(pose).CopyTo(Current, 0);
        foreach (var (a, b, v) in new[] { (6, 9, .12f), (9, 12, .26f), (12, 15, .2f), (15, 16, .4f), (16, 19, .2f), (19, 20, .4f), (20, 23, .06f), (23, 24, .36f), (24, 25, .4f), (25, 28, .06f), (28, 29, .36f), (29, 30, .4f), (30, 32, .5f) })
            Array.Fill(_lag, v, a, b - a);
    }

    public bool Playing => _seq != null;

    public void Play(params PoseKey[] seq) { _seq = seq; _key = -1; _keyTime = 0; }
    public void Stop() { _seq = null; _key = -1; }

    /// <summary>Jump straight into a reaction pose, so a hit reads on its first frame.</summary>
    public void Jolt(string pose, float amount)
    {
        var t = P.Get(pose); Unwrap(Current, t);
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
        var a = _loco; P.Get(pose).CopyTo(a, 0); float b = Mathf.Sin(time * 5.2f + phase); Lift = 0;
        a[P.Spine] += b * .05f; a[P.ArmL] += b * .07f; a[P.ArmR] -= b * .07f; a[P.KneeL] += b * .075f; a[P.KneeR] += b * .075f; a[P.LegL] -= b * .037f; a[P.LegR] -= b * .037f;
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
            a[P.ArmL + 2] = a[P.ArmR + 2] = (sprint ? 17 : 11) * d; a[P.ElbowL] = a[P.ElbowR] = -4 * d; a[P.HandL] = 18 * d; a[P.HandR] = (blade ? 60 : 18) * d;
        }
        if (strafe != 0)
        {
            Array.Copy(P.Get(idle), P.ArmL, a, P.ArmL, 8); a[P.Spine + 1] -= hy * .7f; a[P.Head + 1] -= hy * .3f;
            float k = back ? .3f : .6f; a[P.Spine] *= k; a[P.Head] *= k; a[P.Body] *= back ? .3f : .7f;
        }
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
        var c = Current; _ground += ((grounded ? 1 : 0) - _ground) * .36f;
        _lookX += (lookPitch - _lookX) * .12f; _lookY += (lookYaw - _lookY) * .12f;
        float tail = Mathf.Clamp((forwardSpeed - upSpeed) * .06f, -.3f, .72f) + Mathf.Sin(time * 2.2f) * .06f;
        _tail0 += (tail - .02f - _tail0) * .15f; _tail1 += (tail * .55f - _tail1) * .1f; _tail2 += (tail * .4f + Mathf.Sin(time * 5) * .08f - _tail2) * .085f;

        Local[0] = E(c[3], c[4], c[5]); Local[1] = E(c[6], c[7], c[8]); Local[2] = E(c[9] + _lookX, c[10] + _lookY, c[11]);
        Local[3] = E(c[12], c[13], c[14]); Local[4] = E(c[15], 0, 0); Local[5] = E(c[30], 0, 0);
        Local[6] = E(c[16], -c[17], -c[18]); Local[7] = E(c[19], 0, 0); Local[8] = E(c[31], 0, 0);
        float lf = -(c[3] + c[20] + c[23]), rf = -(c[3] + c[25] + c[28]);
        Local[9] = E(c[20], c[21], c[22]); Local[10] = E(c[23], 0, 0); Local[11] = E(Mathf.Lerp(.5f, Mathf.Clamp(lf, -.7f, .7f), _ground) + c[24], 0, 0);
        Local[12] = E(c[25], -c[26], -c[27]); Local[13] = E(c[28], 0, 0); Local[14] = E(Mathf.Lerp(.5f, Mathf.Clamp(rf, -.7f, .7f), _ground) + c[29], 0, 0);
        Local[15] = E(_tail0, 0, 0); Local[16] = E(_tail1, 0, 0); Local[17] = E(_tail2, 0, 0);

        HipPos = new Vector3(c[0], Rig.HipHeight + c[1], c[2]);
        var root = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * _scale), pos);
        World[0] = root * new Transform3D(new Basis(Local[0]), HipPos);
        for (int i = 1; i < RigData.Bones; i++) World[i] = World[RigData.Parents[i]] * new Transform3D(new Basis(Local[i]), Rig.Offsets[i]);
        float low = 9; foreach (var (b, r) in GroundPoints) low = Math.Min(low, World[b].Origin.Y - pos.Y - r * _scale);
        float dy = -low * _ground + Lift * _scale; HipPos.Y += dy / _scale;
        for (int i = 0; i < RigData.Bones; i++) World[i].Origin.Y += dy;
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
