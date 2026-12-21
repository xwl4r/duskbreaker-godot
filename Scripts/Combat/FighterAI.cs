using System;
using Godot;

namespace Duskbreaker.Combat;

/// <summary>Computer opponent. Reads the same state a player sees and answers with the same commands.</summary>
public sealed class FighterAI
{
    private const float JutsuAt = 30, JutsuRate = .15f;
    private enum Plan { Approach, Circle, Charge, Guard, Retreat, Wait }

    private readonly CombatWorld _w;
    private readonly SimRandom _r;
    private readonly AiStyle _style;
    private readonly bool _dummy;
    private Plan _plan = Plan.Wait;
    private int _planLeft = 30, _comboGoal, _lastCombo, _react, _seenShot, _hurtHits, _guardHold, _subDelay = -1, _openUntil = -1;
    private FighterState _foeWas;
    private float _side = 1;
    private bool _evade;
    // aggression, reaction delay, guard, substitution, parry, dash cancel, jutsu/ultimate use, mashing
    private float _ag, _re, _gu, _su, _pa, _dc, _ju, _mash;

    public FighterAI(CombatWorld world, int level, AiStyle style, bool dummy = false)
    {
        (_w, _r, _style, _dummy) = (world, new SimRandom(world.Random.Next()), style, dummy);
        (_ag, _re, _gu, _su, _pa, _dc, _ju, _mash) = level switch
        {
            0 => (.36f, 34, .12f, .02f, .03f, .06f, .25f, .07f), 1 => (.66f, 20, .32f, .07f, .12f, .25f, .55f, .12f), _ => (.94f, 8, .6f, .075f, .3f, .5f, .85f, .17f),
        };
        switch (style)
        {
            case AiStyle.Rush: _ag *= 1.15f; _gu *= .75f; _dc *= 1.3f; break;
            case AiStyle.Defense: _gu *= 1.4f; _pa *= 1.6f; _ag *= .9f; break;
            case AiStyle.Flank: _re *= .85f; break;
            case AiStyle.Range: _ju *= 1.35f; _ag *= .9f; break;
        }
    }

    public void Enrage() { _re *= .7f; _ag = Math.Min(.97f, _ag * 1.15f); _gu = Math.Min(.85f, _gu * 1.25f); _dc = Math.Min(.9f, _dc * 1.4f); }
    public bool Mashes() => _r.Chance(_mash);

    public FighterCommand Think(Fighter me)
    {
        var c = new FighterCommand(); if (_w.Frozen || _w.Over) { _openUntil = -1; return c; } // Tick runs on across rounds, so the opening is timed from the first live frame
        if (_openUntil < 0) _openUntil = _w.Tick + 180 + _r.Int(120);
        var foe = me.Foe; float d = me.Distance, to = me.AngleToFoe;
        void MoveTo(float angle, float s = 1) => c.Move = new(Mathf.Sin(angle) * s, Mathf.Cos(angle) * s);
        if (_dummy) return Dummy(me, foe, d, to);

        if (me.IsHurt) { Hurt(me, ref c); return c; }
        _hurtHits = 0; _subDelay = -1;
        if (me.IsAttacking) { Continue(me, foe, ref c); return c; }

        // threats: an attack starting in range, a dash coming in, an ultimate rush, a projectile
        bool threat = foe.IsAttacking && d < 3.2f && foe.Frame < foe.Move!.Startup || foe.State == FighterState.ChakraDash && d < 6 || foe.State == FighterState.UltimateRush && d < 9;
        if (threat && _foeWas != foe.State && me.IsFree)
        {
            float g = foe.State == FighterState.UltimateRush ? 1.6f : 1;
            if (_r.Chance(_pa)) _react = Math.Max(1, (foe.Move?.Startup ?? 10) - foe.Frame - 4);
            else if (_r.Chance(_gu * g)) { _plan = Plan.Guard; _planLeft = _guardHold = 24 + _r.Int(22); }
            else if (_r.Chance(_gu * .35f)) { MoveTo(to + _r.Range(1.2f, 1.9f) * _side); c.Act = Act.Jump; }
            else if (_r.Chance(_pa * .5f)) c.Act = Act.Counter;
        }
        if (me.State is FighterState.Jump or FighterState.Fall) { MoveTo(to); if (me.Frame > 12 && d < 3.5f && _r.Chance(.12f)) c.Act = Act.Attack; return c; }
        _foeWas = foe.State; if (c.Act != Act.None) return c;
        if (_react > 0 && --_react == 0) { _plan = Plan.Guard; _planLeft = _guardHold = 16; }
        foreach (var s in _w.Shots)
        {
            if (s.Owner.Team == me.Team || s.Id == _seenShot || s.Delay > 0 || Geo.Flat(s.Pos - me.Pos).Length() > 7) continue;
            _seenShot = s.Id; if (!_r.Chance(_gu + .25f)) continue;
            if (s.IsJutsu && me.Team.Chakra > 40 && _r.Chance(_ju * .6f)) { c.Act = Act.Jutsu; return c; }
            MoveTo(to + 1.5f * _side); c.Act = _r.Chance(.5f) ? Act.Jump : Act.Dash; return c;
        }
        if (me.CounterWindow > 0 && _r.Chance(.3f)) { c.Act = Act.Dash; return c; }
        if (me.CanAwaken && d > 3.5f || me.CanAwaken && me.State == FighterState.Charge) { c.ChargeHeld = true; return c; }
        if (foe.State == FighterState.Guard && d < 2 && _r.Chance(.02f + .03f * _ag)) { c.Act = Act.Grab; return c; }
        if (me.Team.AssistCooldown == 0 && me.Team.Partner != null && d < 9 && _r.Chance(.004f * _ag)) { c.Act = Act.Assist; return c; }
        if (me.Team.SwitchCooldown == 0 && me.Team.Partner != null && _r.Chance(.0009f)) { c.Act = Act.Switch; return c; }
        if (_w.Tick >= _openUntil && d is > 3.8f and < 13 && me.Team.Chakra >= JutsuAt && !(me.Team.Health < .45f && !me.Team.AwakenUsed) && foe.Invuln == 0 && _r.Chance(JutsuRate * _ju * (_style == AiStyle.Range ? 1.5f : 1) * (d > 7 ? 1 : .6f))) { c.Act = Act.Jutsu; return c; }

        if (--_planLeft <= 0) Decide(me, foe, d);
        bool strikeable = foe.Invuln == 0 && foe.State is not (FighterState.Knockdown or FighterState.Getup);
        switch (_plan)
        {
            case Plan.Guard: c.GuardHeld = true; if (--_guardHold <= 0) _planLeft = 0; break;
            case Plan.Charge: c.ChargeHeld = true; if (d < 4.5f || me.Team.Chakra >= 95) _planLeft = 0; break;
            case Plan.Retreat: MoveTo(to + Mathf.Pi + .5f * _side); if (_evade) { _evade = false; c.Act = Act.Dash; break; } if (_r.Chance(.03f)) c.Act = Act.Shuriken; if (d > 10) _planLeft = 0; break;
            case Plan.Circle: MoveTo(to + 1.35f * _side, .58f); if (_r.Chance(.015f)) c.Act = Act.Shuriken; if (_r.Chance(.01f)) { MoveTo(to + 1.5f * _side); c.Act = Act.Jump; } break;
            case Plan.Approach:
                MoveTo(to + (_style == AiStyle.Flank && d > 3 ? .6f * _side : 0)); if (!strikeable) { c.Move *= .3f; break; }
                if (d < 2.4f && _r.Chance(1f / Math.Max(1, _re * .4f))) Open(me, foe, ref c);
                else if (d > 4 && me.Team.Chakra > 20 && _r.Chance(.03f * _ag)) c.Act = Act.Dash;
                else if (d > 5 && _r.Chance(.012f)) c.Act = Act.Shuriken;
                else if (d is > 2.5f and < 5 && _r.Chance(.008f)) { MoveTo(to); c.Act = Act.Jump; }
                break;
        }
        return c;
    }

    private void Decide(Fighter me, Fighter foe, float d)
    {
        if (_r.Chance(.4f)) _side = -_side;
        float ck = me.Team.Chakra; bool far = d > 7;
        if (far && ck < 60 && _r.Chance(.55f)) { _plan = Plan.Charge; _planLeft = 60 + _r.Int(80); }
        else if (_r.Chance(_ag)) { _plan = Plan.Approach; _planLeft = 50 + _r.Int(70); }
        else if (d < 5 && _r.Chance(_style == AiStyle.Range ? .6f : .25f)) { _evade = me.Team.Chakra > 20; _plan = Plan.Retreat; _planLeft = 40 + _r.Int(40); }
        else if (_r.Chance(_gu * .6f) && d < 4) { _plan = Plan.Guard; _planLeft = _guardHold = 20 + _r.Int(30); }
        else { _plan = Plan.Circle; _planLeft = 30 + _r.Int(50); }
    }

    private void Open(Fighter me, Fighter foe, ref FighterCommand c)
    {
        _comboGoal = 4 + _r.Int((int)(6 + 40 * _dc)); _lastCombo = -1; c.Route = (ComboRoute)_r.Int(4);
        if (me.Team.Chakra >= 78 && _r.Chance(_ju * .35f)) c.Act = Act.Ultimate;
        else if (_r.Chance(.18f)) c.Act = Act.Tilt;
        else if (foe.State == FighterState.Guard && _r.Chance(.35f)) c.Act = Act.Grab;
        else c.Act = Act.Attack;
    }

    private void Continue(Fighter me, Fighter foe, ref FighterCommand c)
    {
        var m = me.Move!; var t = me.Team;
        if (!me.Landed) { if (me.Frame == m.CancelFrame && _r.Chance(.35f)) { c.Act = Act.Attack; } return; }
        if (me.Frame == m.CancelFrame - 2 && t.Combo < _comboGoal || me.Frame == m.CancelFrame && _r.Chance(.5f + _ag * .5f) && !m.Finisher)
        {
            c.Act = Act.Attack; c.Route = _r.Chance(.8f) ? me.Route : (ComboRoute)_r.Int(4);
        }
        if (_lastCombo == t.Combo || me.Frame < m.LastHitFrame + 2) return;
        _lastCombo = t.Combo; // one decision per landed hit
        bool ender = m.Finisher || m.LaunchType is LaunchType.Launch;
        if (ender && t.Chakra > 18 && _r.Chance(_dc)) c.Act = Act.Dash;
        else if (t.Chakra >= 78 && t.Combo > 5 && foe.Grounded && _r.Chance(_ju * .25f)) c.Act = Act.Ultimate;
        else if (m.Finisher && t.Chakra > 55 && _r.Chance(_ju * .3f)) c.Act = Act.Jutsu;
        else if (t.AssistCooldown == 0 && t.Partner != null && t.Combo > 4 && _r.Chance(.12f)) c.Act = Act.Assist;
        else if (t.SwitchCooldown == 0 && t.Partner != null && t.Combo > 7 && _r.Chance(.06f)) c.Act = Act.Switch;
    }

    private void Hurt(Fighter me, ref FighterCommand c)
    {
        int hits = me.Foe.Team.Combo;
        if (hits != _hurtHits) { _hurtHits = hits; if (hits > 1 && _subDelay < 0 && me.Team.Subs > 0 && _r.Chance(_su * (me.Team.Health < .35f ? 1.6f : 1))) _subDelay = 2 + _r.Int(5); }
        if (_subDelay >= 0 && _subDelay-- == 0) c.Act = Act.Substitute;
        if (me.State == FighterState.Blowback && me.Frame == 17 && _r.Chance(_gu + .3f)) c.Act = Act.Jump;
    }

    private FighterCommand Dummy(Fighter me, Fighter foe, float d, float to)
    {
        var c = new FighterCommand();
        switch (_w.Dummy)
        {
            case DummyMode.AutoGuard: c.GuardHeld = !me.IsHurt; break;
            case DummyMode.SubDrill: if (me.IsHurt && foe.Team.Combo >= 4 && _subDelay < 0) _subDelay = 3; if (_subDelay >= 0 && _subDelay-- == 0) c.Act = Act.Substitute; break;
            case DummyMode.Attack:
                if (me.IsAttacking) { if (me.Frame == me.Move!.CancelFrame) c.Act = Act.Attack; }
                else if (me.IsFree) { if (d > 2) c.Move = new(Mathf.Sin(to) * .6f, Mathf.Cos(to) * .6f); else if (_w.Tick % 70 == 0) c.Act = Act.Attack; }
                break;
        }
        return c;
    }
}
