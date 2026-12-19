using System;
using Godot;

namespace Duskbreaker.Combat;

/// <summary>Turns raw sticks and buttons into intentions: chakra chords, guard chords, flicks and combo directions.</summary>
public sealed class CommandParser
{
    private const int PrimeFrames = 32, FlickFrames = 7;
    private int _prime, _primeLeft, _neutralAge = 99, _chakraHeld;
    private bool _flickArmed;

    /// <summary>0 = none, 1 = chakra tapped once, 2 = twice (ultimate ready).</summary>
    public int Prime => _prime;

    public FighterCommand Parse(in InputFrame f)
    {
        var pressed = f.Pressed;
        bool P(Btn b) => (pressed & b) != 0;
        var c = new FighterCommand { Move = f.Move, Route = RouteOf(f.Stick), GuardHeld = (f.Held & Btn.Guard) != 0, AttackPressed = P(Btn.Attack) };
        float m = f.Stick.Length();
        if (m < .3f) { _neutralAge = 0; _flickArmed = true; } else if (_neutralAge < 99) _neutralAge++;
        bool flick = _flickArmed && m > .75f && _neutralAge <= FlickFrames;
        if (_neutralAge > FlickFrames) _flickArmed = false;

        _chakraHeld = (f.Held & Btn.Chakra) != 0 ? _chakraHeld + 1 : 0;
        c.ChargeHeld = _chakraHeld > 9;
        if (P(Btn.Chakra)) { _prime = Math.Min(2, _prime + 1); _primeLeft = PrimeFrames; }
        if (c.ChargeHeld) _prime = 0; else if (_primeLeft > 0 && --_primeLeft == 0) _prime = 0;

        bool guard = c.GuardHeld;
        if (P(Btn.Ultimate)) c.Act = Act.Ultimate;
        else if (P(Btn.Jutsu)) c.Act = Act.Jutsu;
        else if (P(Btn.Dash)) c.Act = Act.Dash;
        else if (P(Btn.Attack)) { c.Act = guard ? Act.Grab : _prime == 2 ? Act.Ultimate : _prime == 1 ? Act.Jutsu : flick ? Act.Tilt : Act.Attack; if (flick) _flickArmed = false; _prime = 0; }
        else if (P(Btn.Throw)) { c.Act = guard ? Act.Counter : _prime > 0 ? Act.ChakraShuriken : Act.Shuriken; _prime = 0; }
        else if (P(Btn.Jump)) { c.Act = _prime > 0 ? Act.Dash : Act.Jump; _prime = 0; }
        else if (P(Btn.Assist)) c.Act = guard ? Act.Switch : Act.Assist;
        else if (P(Btn.Guard)) c.Act = (f.Held & Btn.Assist) != 0 ? Act.Switch : Act.Substitute;
        return c;
    }

    public static ComboRoute RouteOf(Vector2 s) => s.Length() < .5f ? ComboRoute.Neutral : Math.Abs(s.X) > Math.Abs(s.Y) ? ComboRoute.Side : s.Y > 0 ? ComboRoute.Up : ComboRoute.Down;
}
