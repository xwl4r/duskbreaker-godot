using Godot;

namespace Duskbreaker.Combat;

public enum ShotKind { Shuriken, ChakraShuriken, SandFalcon, Fireball, IceFangs, Crescent, Lightning, Cyclone, VoidFalcon }

/// <summary>A projectile or travelling jutsu in the simulation. Views draw it from its kind and age.</summary>
public sealed class Projectile
{
    public readonly int Id;
    public readonly ShotKind Kind;
    public readonly Fighter Owner;
    public readonly MoveData Move;
    public Vector3 Pos, Vel;
    public float Yaw, Radius, Homing;
    public int Age, Life, HitsLeft = 1, HitGap = 1, Delay;
    public bool Dead;
    private int _cooldown;

    public bool IsJutsu => Kind >= ShotKind.SandFalcon;

    public Projectile(int id, ShotKind kind, Fighter owner, MoveData move) => (Id, Kind, Owner, Move) = (id, kind, owner, move);

    public void Tick(CombatWorld w)
    {
        if (Delay > 0) { Delay--; return; }
        Age++; if (Age > Life) { Dead = true; return; }
        var foe = Owner.Foe;
        if (Kind == ShotKind.Lightning)
        {
            if (Age < 18) { if (Age < 9 && foe.TrackFreeze == 0 && foe.ProjectileInvuln == 0) Pos = Geo.Flat(foe.Pos); return; }
            if (Age == 18) { w.Emit(new(EvKind.ProjectileEnd, Owner, foe, Pos, Power: 1, Move: Move)); Try(w, foe, 1.15f, 9); }
            return;
        }
        if (Homing > 0 && foe.TrackFreeze == 0 && foe.ProjectileInvuln == 0)
        {
            float want = Geo.Angle(Pos, foe.Pos), sp = Geo.Flat(Vel).Length(); Yaw += Mathf.Clamp(Geo.Delta(Yaw, want), -Homing, Homing); var d = Geo.Forward(Yaw) * sp;
            Vel = new(d.X, Mathf.Lerp(Vel.Y, Mathf.Clamp((foe.Chest.Y - Pos.Y) * 6, -9, 9), .25f), d.Z);
        }
        if (Kind is ShotKind.IceFangs or ShotKind.Cyclone) { Vel.Y = 0; Pos.Y = 0; }
        if (Kind == ShotKind.VoidFalcon && Geo.Flat(foe.Pos - Pos).Length() is < 4.5f and > .5f && foe.Invuln == 0 && foe.ProjectileInvuln == 0) foe.Pos += Geo.Flat(Pos - foe.Pos).Normalized() * .035f; // drags the foe in
        if (Kind == ShotKind.Cyclone && HitsLeft < 6) { Vel *= .8f; if (foe.IsHurt) { foe.Pos = foe.Pos.Lerp(Pos with { Y = foe.Pos.Y }, .2f); foe.Yaw += .5f; } }
        Pos += Vel * Fighter.Dt;
        if (Geo.Flat(Pos).Length() > CombatWorld.Radius + 1.5f) { Dead = true; w.Emit(new(EvKind.ProjectileEnd, Owner, null, Pos, Power: .5f, Move: Move)); return; }
        if (_cooldown > 0) { _cooldown--; return; }
        Try(w, foe, Radius, Kind is ShotKind.IceFangs or ShotKind.Cyclone ? 3 : 1.3f);
    }

    private void Try(CombatWorld w, Fighter foe, float radius, float height)
    {
        if (foe.ProjectileInvuln > 0 || Geo.Flat(foe.Pos - Pos).Length() > radius + .4f) return;
        var (low, high) = foe.Body; if (height < 3 && (Pos.Y < low.Y - height || Pos.Y > high.Y + height)) return;
        bool last = HitsLeft <= 1;
        var m = Kind switch
        {
            ShotKind.Cyclone when last => Move with { Damage = 34, ImpactTier = ImpactTier.Finisher, LaunchType = LaunchType.Blowback, KnockbackVector = new(0, 9, 10) },
            ShotKind.Fireball when w.ShotsLeft(Owner, Kind) <= 1 => Move with { LaunchType = LaunchType.Blowback, KnockbackVector = new(0, 6, 14), ImpactTier = ImpactTier.Heavy },
            _ => Move,
        };
        var r = Owner.Hit(foe, m, Pos with { Y = Mathf.Max(.9f, Pos.Y) }, shot: this);
        if (r == HitResult.Miss) { if (Kind is not (ShotKind.Cyclone or ShotKind.Lightning) && foe.Invuln == 0) Dead = true; return; }
        _cooldown = HitGap; if (--HitsLeft <= 0) { Dead = true; w.Emit(new(EvKind.ProjectileEnd, Owner, foe, Pos, Power: 1, Move: Move)); }
    }
}
