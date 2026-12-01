using System;
using ClashHorizon.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClashHorizon.Game
{
    // controls.cpp readDevice with the default bindings (settings.cpp): port 0 plays on keyboard 1 or the first pad,
    // port 1 on keyboard 2 (numpad too) or the second pad. Keys are physical US positions like the old game's, so AZERTY gets ZQSD.
    // shortcut: no rebinding, no device pick (the keyboard wins when both are used) and no trigger hysteresis; the menus bring them (P4).
    public static class Controls
    {
        // Left, Right, Up, Down, Jump, Attack, Special, Shield, Grab, Smash, Ultimate, Weapon
        static readonly Key[][] keys =
        {
            new[] { Key.A, Key.D, Key.W, Key.S, Key.Space, Key.J, Key.K, Key.L, Key.I, Key.O, Key.U, Key.E },
            new[] { Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.DownArrow, Key.Comma, Key.Period, Key.Slash, Key.RightShift,
                    Key.RightCtrl, Key.Semicolon, Key.Quote, Key.M },
        };
        // keyboard 2's numpad, for Jump to Weapon
        static readonly Key[] numpad = { Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad5, Key.Numpad4, Key.Numpad6, Key.Numpad7 };

        public static Vec2 Deadzone(float x, float y, float inner, float outer = 0.92f)
        {
            float m = MathF.Sqrt((float)((float)(x * x) + (float)(y * y)));
            if (m <= inner) return new Vec2(0.0f, 0.0f);
            float k = (float)(MathF.Min(1.0f, (float)((float)(m - inner) / (float)(outer - inner))) / m);
            return new Vec2((float)(x * k), (float)(y * k));
        }

        public static InputState Read(int port)
        {
            InputState s = ReadKeys(port);
            bool used = s.stick.x != 0 || s.stick.y != 0 || s.jump || s.attack || s.special || s.shield || s.grab || s.smash || s.ultimate || s.weapon;
            var pads = Gamepad.all;
            return used || port >= pads.Count ? s : ReadPad(pads[port]);
        }

        static InputState ReadKeys(int port)
        {
            var s = new InputState { tapJump = true, digital = true };  // tapJump: the settings' default, the Up key jumps too
            var kb = Keyboard.current;
            if (kb == null || port > 1) return s;
            Key[] k = keys[port];
            bool Down(int action) => kb[k[action]].isPressed || (port == 1 && action >= 4 && kb[numpad[action - 4]].isPressed);
            s.stick = new Vec2((Down(1) ? 1.0f : 0.0f) - (Down(0) ? 1.0f : 0.0f), (Down(3) ? 1.0f : 0.0f) - (Down(2) ? 1.0f : 0.0f));
            s.jump = Down(4);
            s.attack = Down(5);
            s.special = Down(6);
            s.shield = Down(7);
            s.grab = Down(8);
            s.smash = Down(9);
            s.ultimate = Down(10);
            s.weapon = Down(11);
            return s;
        }

        // Xbox names: X jumps, B attacks, A specials, a trigger shields, a bumper grabs, Back fires the ultimate, Y the weapon;
        // the right stick smashes. Raw stick values: the old deadzone replaces the Input System's.
        static InputState ReadPad(Gamepad g)
        {
            Vector2 l = g.leftStick.ReadUnprocessedValue(), r = g.rightStick.ReadUnprocessedValue();
            var s = new InputState
            {
                stick = Deadzone(l.x, -l.y, 0.22f),  // the game's +y is down
                cstick = Deadzone(r.x, -r.y, 0.3f),
                jump = g.buttonWest.isPressed,
                attack = g.buttonEast.isPressed,
                special = g.buttonSouth.isPressed,
                shield = g.leftTrigger.ReadValue() > 0.35f || g.rightTrigger.ReadValue() > 0.35f,
                grab = g.leftShoulder.isPressed || g.rightShoulder.isPressed,
                ultimate = g.selectButton.isPressed,
                weapon = g.buttonNorth.isPressed,
                tapJump = !g.dpad.up.isPressed,  // the stick jumps, the d-pad does not
            };
            if (g.dpad.left.isPressed) s.stick.x = -1.0f;
            if (g.dpad.right.isPressed) s.stick.x = 1.0f;
            if (g.dpad.up.isPressed) s.stick.y = -1.0f;
            if (g.dpad.down.isPressed) s.stick.y = 1.0f;
            return s;
        }
    }
}
