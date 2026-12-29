using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ClashHorizon.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace ClashHorizon.Game
{
    // controls.cpp readDevice with the bindings of Paramètres > Commandes: each port plays with the device the select screen gave it
    // (Bind); without one, port 0 plays on keyboard 1 or the first pad, port 1 on keyboard 2 (numpad too) or the second pad.
    // Keys are physical US positions like the old game's, so AZERTY gets ZQSD.
    // Each port remembers the device it played with last (the pause's keys and the move list's prompts show it).
    // shortcut: no trigger hysteresis and no L3, R3 or d-pad binding; add them if players ask.
    public static class Controls
    {
        public const int kKeyboard1 = 0, kKeyboard2 = 1, kPad1 = 2, kDeviceCount = 6;
        public enum Action { Left, Right, Up, Down, Jump, Attack, Special, Shield, Grab, Smash, Ultimate, Weapon }  // Settings.keys' order
        public enum PadButton { None, A, B, X, Y, LB, RB, LT, RT, Back, Start }
        public enum PadFamily { Xbox, PlayStation, Nintendo }
        // prev: K, / or pavé 2, X on a pad (a step back on the select screen); device: the one that confirmed or started,
        // -1 none (the readers set it; a hand-made MenuNav says keyboard 1)
        public struct MenuNav { public bool up, down, left, right, confirm, back, start, prev; public int device; }

        // keyboard 2's numpad, for Jump to Weapon
        static readonly Key[] numpad = { Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad5, Key.Numpad4, Key.Numpad6, Key.Numpad7 };
        static readonly int[] lastDevice = { kKeyboard1, kKeyboard2, kPad1 + 2, kPad1 + 3 };  // the device each port played with last
        static bool padMode;
        static PadFamily promptFamily;
        static int padCount;
        static readonly float[] stickLen = new float[8];
        static readonly int[] menuHeld = new int[4];
        static readonly bool[] navDir = new bool[4];
        static readonly bool[,] menuStick = new bool[8, 4];
        static readonly bool[] forDir = new bool[4];
        static readonly int[,] deviceHeld = new int[kDeviceCount, 4];
        // The pads' places: a pad keeps its own while the game runs, unplugged and plugged back too (Gamepad.all closes its gaps);
        // a new pad takes the first place without a pad.
        const int kPlaces = 8;
        static readonly Gamepad[] places = new Gamepad[kPlaces];
        static readonly bool[] padUsed = new bool[kPlaces];  // pressed or moved this frame
        public static Gamepad PadAt(int i) => i >= 0 && i < kPlaces && places[i] is Gamepad g && g.added ? g : null;
        static readonly int[] bound = { -1, -1, -1, -1 };  // the device each port plays with, -1: its keyboard or pad

        public static Vec2 Deadzone(float x, float y, float inner, float outer = 0.92f)
        {
            float m = MathF.Sqrt((float)((float)(x * x) + (float)(y * y)));
            if (m <= inner) return new Vec2(0.0f, 0.0f);
            float k = (float)(MathF.Min(1.0f, (float)((float)(m - inner) / (float)(outer - inner))) / m);
            return new Vec2((float)(x * k), (float)(y * k));
        }

        // app.cpp startMatch's devices: port plays with device only (-1: its own keyboard or pad)
        public static void Bind(int port, int device)
        {
            bound[port & 3] = device;
            if (device >= 0) lastDevice[port & 3] = device;
        }

        public static InputState Read(int port)
        {
            int d = bound[port & 3];
            if (d >= 0)
            {
                if (d < kPad1) return ReadKeys(d, port);
                return PadAt(d - kPad1) is Gamepad g ? ReadPad(g, port) : new InputState();  // unplugged: still
            }
            InputState s = ReadKeys(port, port);
            if (Any(s))
            {
                lastDevice[port & 3] = port == 1 ? kKeyboard2 : kKeyboard1;
                return s;
            }
            if (!(PadAt(port) is Gamepad pad)) return s;
            s = ReadPad(pad, port);
            if (Any(s)) lastDevice[port & 3] = kPad1 + port;
            return s;
        }

        // Online, the only player of this machine: keyboard 1 or the first pad, whatever their port in the fight.
        public static InputState ReadOnline(int port)
        {
            var s = Read(0);
            lastDevice[port & 3] = lastDevice[0];
            return s;
        }

        static bool Any(InputState s) => s.stick.x != 0 || s.stick.y != 0 || s.cstick.x != 0 || s.cstick.y != 0 || s.jump || s.attack
            || s.special || s.shield || s.grab || s.smash || s.ultimate || s.weapon;

        public static int PortDevice(int port) => lastDevice[port & 3];
        public static string DeviceName(int d) => d switch
        {
            0 => "CLAVIER", 1 => "CLAVIER 2", _ => "MANETTE",  // no number: the player's tag says whose
        };
        public static bool DeviceAvailable(int d) => d >= 0 && (d < kPad1 || PadAt(d - kPad1) != null);

        static ButtonControl PadControl(Gamepad g, PadButton b) => b switch
        {
            PadButton.A => g.buttonSouth, PadButton.B => g.buttonEast, PadButton.X => g.buttonWest, PadButton.Y => g.buttonNorth,
            PadButton.LB => g.leftShoulder, PadButton.RB => g.rightShoulder, PadButton.LT => g.leftTrigger, PadButton.RT => g.rightTrigger,
            PadButton.Back => g.selectButton, PadButton.Start => g.startButton, _ => null,
        };
        public static bool PadPressed(int pad, PadButton b) => PadAt(pad) is Gamepad g && PadControl(g, b) is ButtonControl c
            && (c.wasPressedThisFrame || WindowsTrigger(pad, b) > 0.5f && xBefore[pad, b - PadButton.LT] <= 0.5f);

        // Is someone taking this device this frame? A pad: any button or the stick. Keyboard 1: its keys, Entrée, and the arrows
        // when nobody plays on keyboard 2. Keyboard 2 only joins (pavé 1 or its attack key, on the select screen).
        public static bool Used(int d, bool arrows)
        {
            if (d >= kPad1) return d - kPad1 < kPlaces && padUsed[d - kPad1];
            var kb = Keyboard.current;
            if (kb == null || d != kKeyboard1) return false;
            bool on = kb.enterKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame
                || kb.dKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame || kb.kKey.wasPressedThisFrame
                || arrows && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame);
            foreach (Key k in Settings.Current.PresetOf(0).keys[0]) on |= kb[k].wasPressedThisFrame;
            return on;
        }
        // controls.cpp readMenuNavFor(device).confirm: that device's own confirm key or A (the results screen's ready chips)
        public static bool DeviceConfirm(int device)
        {
            var kb = Keyboard.current;
            if (device == kKeyboard1) return kb != null && (kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame);
            if (device == kKeyboard2) return kb != null && (kb.periodKey.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame);
            return PadPressed(device - kPad1, PadButton.A);
        }
        public static bool PadAnyPressed(PadButton b)
        {
            for (int i = 0; i < kPlaces; ++i)
                if (PadPressed(i, b)) return true;
            return false;
        }
        // controls.cpp devicePausePressed: Esc or P on either keyboard, Start on a pad
        public static bool PortPausePressed(int port)
        {
            var kb = Keyboard.current;
            bool keys = kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame);
            int d = bound[port & 3];
            if (d >= 0) return d < kPad1 ? keys : PadPressed(d - kPad1, PadButton.Start);
            return (port <= 1 && keys) || PadPressed(port, PadButton.Start);
        }
        public static bool AnyPausePressed()
        {
            var kb = Keyboard.current;
            return (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)) || PadAnyPressed(PadButton.Start);
        }

        // ui.cpp readMenuNav: arrows or WASD, any pad's stick or d-pad; a held direction repeats after 18 frames, every 6. Call it once a frame.
        // typing: the letters and digits are text, only the arrows, Entrée and Échap move.
        public static MenuNav ReadMenuNav(bool typing = false)
        {
            var nav = new MenuNav { device = -1 };
            var kb = Keyboard.current;
            if (kb != null)
            {
                bool keys = !typing;
                navDir[0] = kb.upArrowKey.isPressed || keys && kb.wKey.isPressed;
                navDir[1] = kb.downArrowKey.isPressed || keys && kb.sKey.isPressed;
                navDir[2] = kb.leftArrowKey.isPressed || keys && kb.aKey.isPressed;
                navDir[3] = kb.rightArrowKey.isPressed || keys && kb.dKey.isPressed;
                bool kb1 = kb.enterKey.wasPressedThisFrame || keys && (kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame);
                bool kb2 = kb.numpadEnterKey.wasPressedThisFrame || keys && (kb.numpad1Key.wasPressedThisFrame || kb.periodKey.wasPressedThisFrame);
                nav.confirm = kb1 || kb2;
                nav.back = kb.escapeKey.wasPressedThisFrame || keys && (kb.backspaceKey.wasPressedThisFrame || kb.kKey.wasPressedThisFrame
                    || kb.numpad2Key.wasPressedThisFrame || kb.slashKey.wasPressedThisFrame);
                nav.start = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                nav.prev = kb.kKey.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame || kb.slashKey.wasPressedThisFrame;
                if (nav.confirm) nav.device = kb1 ? kKeyboard1 : kKeyboard2;
            }
            else Array.Clear(navDir, 0, 4);
            for (int i = 0; i < kPlaces; ++i)
                if (PadAt(i) is Gamepad g) PadNav(g, i, navDir, ref nav);
            bool Step(int k)
            {
                menuHeld[k] = navDir[k] ? menuHeld[k] + 1 : 0;
                return menuHeld[k] == 1 || (menuHeld[k] > 18 && menuHeld[k] % 6 == 0);
            }
            nav.up = Step(0);
            nav.down = Step(1);
            nav.left = Step(2);
            nav.right = Step(3);
            return nav;
        }

        // The signs of the keys pressed this frame. Not onTextInput: it never comes in the Linux game (seen in v16.8).
        public static string TakeTyped()
        {
            string t = "";
            if (Keyboard.current != null)
                foreach (var k in Keyboard.current.allKeys)
                    if (k != null && k.wasPressedThisFrame) t += SignOf(k.keyCode);
            return t;
        }

        // a digit's key gives its digit without Shift too (French keyboards); the others give the layout's own letter
        public static string SignOf(Key k)
        {
            if (k >= Key.Digit1 && k <= Key.Digit0) return ((k - Key.Digit1 + 1) % 10).ToString();
            if (k >= Key.Numpad0 && k <= Key.Numpad9) return (k - Key.Numpad0).ToString();
            string n = KeyName(k);
            return n.Length == 1 ? n : "";
        }

        // pad i's stick (with some hysteresis) or d-pad into dir, A / B / Start into nav
        static void PadNav(Gamepad g, int i, bool[] dir, ref MenuNav nav)
        {
            bool ring = Ui.RingOn(i);  // the stick moves pad i's cursor ring and A clicks at it (Ui.NewFrame)
            Vector2 l = ring ? Vector2.zero : g.leftStick.ReadUnprocessedValue();
            Vec2 st = Deadzone(l.x, -l.y, 0.22f);
            bool horizontal = MathF.Abs(st.x) > MathF.Abs(st.y);
            for (int k = 0; k < 4; ++k)
            {
                float v = k == 0 ? -st.y : k == 1 ? st.y : k == 2 ? -st.x : st.x;
                ButtonControl d = k == 0 ? g.dpad.up : k == 1 ? g.dpad.down : k == 2 ? g.dpad.left : g.dpad.right;
                menuStick[i, k] = (k >= 2) == horizontal && v > (menuStick[i, k] ? 0.35f : 0.55f);
                dir[k] |= menuStick[i, k] || d.isPressed;
            }
            bool a = !ring && g.buttonSouth.wasPressedThisFrame, start = g.startButton.wasPressedThisFrame;
            nav.confirm |= a;
            nav.back |= g.buttonEast.wasPressedThisFrame;
            nav.start |= start;
            nav.prev |= g.buttonWest.wasPressedThisFrame;
            if ((a || start) && nav.device < 0) nav.device = kPad1 + i;
        }

        // controls.cpp readMenuNavFor: one device's own keys or pad, each player's cursor on the select screen (no back). Keyboard 1:
        // WASD, Espace / J, K, Entrée; keyboard 2: the arrows, . / pavé 1, / or pavé 2, pavé Entrée; a pad: its stick or d-pad, A,
        // X, Start. Call it once a frame per device, after ReadMenuNav (it keeps the pads' stick hysteresis).
        public static MenuNav ReadMenuNavFor(int d)
        {
            var nav = new MenuNav { device = -1 };
            if (d < 0 || d >= kDeviceCount) return nav;
            Array.Clear(forDir, 0, 4);
            if (d < kPad1)
            {
                if (Keyboard.current is Keyboard kb)
                {
                    bool one = d == kKeyboard1;
                    forDir[0] = one ? kb.wKey.isPressed : kb.upArrowKey.isPressed;
                    forDir[1] = one ? kb.sKey.isPressed : kb.downArrowKey.isPressed;
                    forDir[2] = one ? kb.aKey.isPressed : kb.leftArrowKey.isPressed;
                    forDir[3] = one ? kb.dKey.isPressed : kb.rightArrowKey.isPressed;
                    nav.confirm = one ? kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame
                                      : kb.periodKey.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame;
                    nav.prev = one ? kb.kKey.wasPressedThisFrame : kb.slashKey.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame;
                    nav.start = one ? kb.enterKey.wasPressedThisFrame : kb.numpadEnterKey.wasPressedThisFrame;
                }
            }
            else if (PadAt(d - kPad1) is Gamepad g)
            {
                int i = d - kPad1;
                for (int k = 0; k < 4; ++k)
                    forDir[k] = menuStick[i, k] || (k == 0 ? g.dpad.up : k == 1 ? g.dpad.down : k == 2 ? g.dpad.left : g.dpad.right).isPressed;
                nav.confirm = !Ui.RingOn(i) && g.buttonSouth.wasPressedThisFrame;  // A clicks at pad i's ring when it shows
                nav.prev = g.buttonWest.wasPressedThisFrame;
                nav.start = g.startButton.wasPressedThisFrame;
            }
            bool Step(int k)
            {
                deviceHeld[d, k] = forDir[k] ? deviceHeld[d, k] + 1 : 0;
                return deviceHeld[d, k] == 1 || (deviceHeld[d, k] > 18 && deviceHeld[d, k] % 6 == 0);
            }
            (nav.up, nav.down, nav.left, nav.right) = (Step(0), Step(1), Step(2), Step(3));
            if (nav.confirm || nav.start) nav.device = d;
            return nav;
        }

        // the player on that device: their preset gives its prompts
        static int PlayerOn(int dev)
        {
            int p = Array.IndexOf(bound, dev);
            return p >= 0 ? p : Math.Max(0, Array.IndexOf(lastDevice, dev));
        }
        public static Key KeyFor(int dev, Action a) => Settings.Current.PresetOf(PlayerOn(dev)).keys[dev == kKeyboard2 ? 1 : 0][(int)a];

        // controls.cpp keyName: French names for the special keys, the layout's own letter for the others
        public static string KeyName(Key k)
        {
            if (k >= Key.Numpad0 && k <= Key.Numpad9) return "PAVÉ " + (k - Key.Numpad0);
            if (k >= Key.F1 && k <= Key.F12) return "F" + (k - Key.F1 + 1);
            switch (k)
            {
                case Key.Space: return "ESPACE";
                case Key.Enter: return "ENTRÉE";
                case Key.Tab: return "TAB";
                case Key.Backspace: return "RET. ARR.";
                case Key.Escape: return "ÉCHAP";
                case Key.LeftArrow: return "FLÈCHE G";
                case Key.RightArrow: return "FLÈCHE D";
                case Key.UpArrow: return "FLÈCHE H";
                case Key.DownArrow: return "FLÈCHE B";
                case Key.LeftShift: return "MAJ G";
                case Key.RightShift: return "MAJ D";
                case Key.LeftCtrl: return "CTRL G";
                case Key.RightCtrl: return "CTRL D";
                case Key.LeftAlt: return "ALT";
                case Key.RightAlt: return "ALT GR";
                case Key.CapsLock: return "VERR MAJ";
                case Key.Insert: return "INSER";
                case Key.Delete: return "SUPPR";
                case Key.Home: return "DÉBUT";
                case Key.End: return "FIN";
                case Key.PageUp: return "PG HAUT";
                case Key.PageDown: return "PG BAS";
                case Key.NumpadPeriod: return "PAVÉ .";
                case Key.NumpadDivide: return "PAVÉ /";
                case Key.NumpadMultiply: return "PAVÉ *";
                case Key.NumpadMinus: return "PAVÉ -";
                case Key.NumpadPlus: return "PAVÉ +";
                case Key.NumpadEnter: return "PAVÉ ENTRÉE";
            }
            string s = XKeyName(k) ?? Keyboard.current?[k].displayName;
            return (string.IsNullOrEmpty(s) ? k.ToString() : s).ToUpperInvariant();
        }

        // Linux: the Input System names a key by its US place (A for AZERTY's Q); X11 gives the layout's own letter, like the old game.
        // shortcut: reads the first layout once, a layout switched while the game runs shows after a restart.
        [DllImport("libX11.so.6")] static extern IntPtr XOpenDisplay(IntPtr name);
        [DllImport("libX11.so.6")] static extern ulong XkbKeycodeToKeysym(IntPtr dpy, byte keycode, int group, int level);
        static IntPtr xDpy;
        static bool xTried;
        static readonly Dictionary<Key, string> xNames = new Dictionary<Key, string>();

        static string XKeyName(Key k)
        {
            if (Application.platform != RuntimePlatform.LinuxPlayer) return null;
            if (xNames.TryGetValue(k, out string n)) return n;
            int sc = EvdevCode(k);
            if (!xTried)
            {
                xTried = true;
                try { xDpy = XOpenDisplay(IntPtr.Zero); } catch (Exception) { }  // no libX11: the Input System's name
            }
            if (sc > 0 && xDpy != IntPtr.Zero)
            {
                ulong ks = XkbKeycodeToKeysym(xDpy, (byte)(sc + 8), 0, 0);
                int cp = ks >= 0x21 && ks <= 0xff ? (int)ks : (ks & 0xff000000) == 0x01000000 ? (int)(ks & 0xffffff) : 0;  // Latin-1, or Unicode
                if (cp > 0) n = char.ConvertFromUtf32(cp);
            }
            xNames[k] = n;
            return n;
        }

        // the Linux key code of a printing key's US place
        static int EvdevCode(Key k)
        {
            if (k >= Key.A && k <= Key.Z)
            {
                char c = (char)('A' + (k - Key.A));
                int i;
                if ((i = "QWERTYUIOP".IndexOf(c)) >= 0) return 16 + i;
                if ((i = "ASDFGHJKL".IndexOf(c)) >= 0) return 30 + i;
                return 44 + "ZXCVBNM".IndexOf(c);
            }
            if (k >= Key.Digit1 && k <= Key.Digit0) return 2 + (k - Key.Digit1);
            switch (k)
            {
                case Key.Backquote: return 41;
                case Key.Minus: return 12;
                case Key.Equals: return 13;
                case Key.LeftBracket: return 26;
                case Key.RightBracket: return 27;
                case Key.Backslash: return 43;
                case Key.Semicolon: return 39;
                case Key.Quote: return 40;
                case Key.Comma: return 51;
                case Key.Period: return 52;
                case Key.Slash: return 53;
                default: return 0;
            }
        }

        // the action's first button for the player on that pad (its prompt)
        public static PadButton PadButtonFor(int dev, Action a) => Settings.Current.PresetOf(PlayerOn(dev)).pad[(int)a, 0];
        public static int LastPadDevice { get; private set; } = kPad1;  // the pad used last

        // controls.cpp pollPads: the prompts follow the last device used, a key back to the keyboard's, a pad's press or new pad to its own.
        // Call it once a frame.
        public static void UpdatePads()
        {
            Array.Clear(padUsed, 0, kPlaces);
            var pads = Gamepad.all;
            foreach (var p in pads)
            {
                if (Array.IndexOf(places, p) >= 0) continue;
                int at = 0;
                while (at < kPlaces && PadAt(at) != null) ++at;
                if (at < kPlaces) places[at] = p;
            }
            ReadWindowsTriggers();
            if (forced) return;
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) padMode = false;
            if (pads.Count > padCount)  // shortcut: no « MANETTE n connectée » notice until P4
            {
                padMode = true;
                promptFamily = FamilyOf(pads[pads.Count - 1]);
                for (int i = padCount; i < pads.Count; ++i) Debug.Log($"pad {i + 1}: {pads[i].layout}, {pads[i].description}");
            }
            padCount = pads.Count;
            for (int i = 0; i < kPlaces; ++i)
            {
                if (!(PadAt(i) is Gamepad g)) continue;
                Vector2 l = g.leftStick.ReadUnprocessedValue();
                float len = Deadzone(l.x, -l.y, 0.22f).Len();
                bool used = len > 0.5f && stickLen[i] <= 0.5f;
                stickLen[i] = len;
                used |= g.dpad.up.wasPressedThisFrame || g.dpad.down.wasPressedThisFrame || g.dpad.left.wasPressedThisFrame || g.dpad.right.wasPressedThisFrame;
                for (var b = PadButton.A; b <= PadButton.Start && !used; ++b) used = PadPressed(i, b);
                if (padUsed[i] = used)
                {
                    padMode = true;
                    promptFamily = FamilyOf(g);
                    LastPadDevice = kPad1 + i;
                }
            }
        }

        // shortcut: names only, no USB vendor id
        static PadFamily FamilyOf(Gamepad g)
        {
            string n = (g.layout + " " + g.description.product + " " + g.description.manufacturer).ToLowerInvariant();
            bool Has(params string[] w) { foreach (var s in w) if (n.Contains(s)) return true; return false; }
            if (Has("xbox", "x-box", "xinput")) return PadFamily.Xbox;
            if (Has("sony", "playstation", "ps3", "ps4", "ps5", "dualshock", "dualsense", "wireless controller")) return PadFamily.PlayStation;
            if (Has("nintendo", "switch", "pro controller", "joy-con", "joycon")) return PadFamily.Nintendo;
            return PadFamily.Xbox;
        }

        // controls.cpp padModel: the pad's model under its name on the select screen's player rows ("" when unplugged).
        // shortcut: names only, no USB product id
        public static string PadModel(int pad)
        {
            if (!(PadAt(pad) is Gamepad g)) return "";
            string product = (g.description.product ?? "").Trim(), n = (g.layout + " " + product).ToLowerInvariant();
            bool Has(params string[] w) { foreach (var s in w) if (n.Contains(s)) return true; return false; }
            PadFamily f = FamilyOf(g);
            if (Has("dualsense edge")) return "DualSense Edge";
            if (Has("dualsense", "ps5")) return "DualSense";
            if (Has("dualshock 4", "dualshock4", "ps4")) return "DualShock 4";
            if (Has("dualshock 3", "ps3", "playstation(r)3")) return "DualShock 3";
            if (Has("360")) return "Manette Xbox 360";
            if (Has("xbox one")) return "Manette Xbox One";
            if (Has("xbox series")) return "Manette Xbox Series";
            if (Has("joy-con", "joycon")) return "Joy-Con";
            if (Has("pro controller", "switchprocontroller")) return "Manette Pro Switch";
            if (Has("8bitdo")) return "Manette 8BitDo";
            if (f == PadFamily.PlayStation && Has("wireless controller")) return "DualShock 4";
            if (Has("xbox", "xinput")) return "Manette Xbox";
            if (product.Length > 0 && product.Length <= 24) return product;
            return f == PadFamily.PlayStation ? "Manette PlayStation" : f == PadFamily.Nintendo ? "Manette Nintendo" : "Manette";
        }

        public static bool PadPrompts() => padMode;
        static bool forced;
        public static void ForcePrompts(PadFamily f) => (forced, padMode, promptFamily) = (true, true, f);  // --pad-glyphs (no gamepad needed)
        // Paramètres > Commandes can force the buttons shown (a pad seen through Steam Input looks like an Xbox one).
        static PadFamily Forced(PadFamily f) => forced ? promptFamily : Settings.Current.padStyle == 0 ? f : Settings.Current.padStyle == 1 ? PadFamily.Xbox : PadFamily.PlayStation;
        public static PadFamily PromptFamily() => Forced(promptFamily);
        public static PadFamily DeviceFamily(int dev) => Forced(PadAt(dev - kPad1) is Gamepad g ? FamilyOf(g) : promptFamily);

        static InputState ReadKeys(int board, int player)
        {
            var s = new InputState { tapJump = Settings.Current.tapJump, digital = true };  // the Up key jumps too (Paramètres > Jeu)
            var kb = Keyboard.current;
            if (kb == null || board > 1) return s;
            Key[] k = Settings.Current.PresetOf(player).keys[board];
            bool Down(int action) => kb[k[action]].isPressed || (board == 1 && action >= 4 && kb[numpad[action - 4]].isPressed);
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

        // Windows' own reading of the triggers: a player's Xbox pad (29/12) had every button in the game but LT and RT.
        [StructLayout(LayoutKind.Sequential)]
        struct XState { public uint packet; public ushort buttons; public byte lt, rt; public short lx, ly, rx, ry; }
        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint slot, out XState state);
        static readonly float[] xRetry = new float[4];  // an empty slot is slow to ask: every 2 s only
        static readonly PadSlots slots = new PadSlots(kPlaces, 4);
        static readonly float[,] xTrigger = new float[kPlaces, 2], xBefore = new float[kPlaces, 2];
        static bool xOff, xLogged;

        static void ReadWindowsTriggers()
        {
            if (xOff || Application.platform != RuntimePlatform.WindowsPlayer) return;
            Array.Copy(xTrigger, xBefore, xTrigger.Length);
            Array.Clear(xTrigger, 0, xTrigger.Length);
            if (!Application.isFocused) return;
            try
            {
                for (uint k = 0; k < 4; ++k)
                {
                    slots.slots[k] = default;
                    if (Time.unscaledTime < xRetry[k]) continue;
                    if (XInputGetState(k, out var x) != 0) { xRetry[k] = Time.unscaledTime + 2.0f; continue; }
                    slots.slots[k] = new PadSlots.Pad { on = true, buttons = x.buttons & 0xF3FF, x = x.lx / 32767.0f, y = x.ly / 32767.0f, lt = x.lt / 255.0f, rt = x.rt / 255.0f };
                }
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { xOff = true; return; }
            for (int i = 0; i < kPlaces; ++i) slots.pads[i] = PadAt(i) is Gamepad g ? Seen(g) : default;
            slots.Step();
            for (int i = 0; i < kPlaces; ++i)
            {
                if (slots.SlotOf(i) < 0) continue;
                var w = slots.slots[slots.SlotOf(i)];
                (xTrigger[i, 0], xTrigger[i, 1]) = (w.lt, w.rt);
                if (xLogged || MathF.Max(w.lt - slots.pads[i].lt, w.rt - slots.pads[i].rt) < 0.5f) continue;
                xLogged = true;
                Debug.Log($"pad {i + 1}: LT {w.lt:F2} RT {w.rt:F2} for Windows, LT {slots.pads[i].lt:F2} RT {slots.pads[i].rt:F2} for Unity");
            }
        }

        // the pad as Unity sees it, its buttons in XInput's bits
        static PadSlots.Pad Seen(Gamepad g)
        {
            int n = 0;
            void Bit(ButtonControl c, int bit) { if (c.isPressed) n |= bit; }
            Bit(g.dpad.up, 0x1); Bit(g.dpad.down, 0x2); Bit(g.dpad.left, 0x4); Bit(g.dpad.right, 0x8);
            Bit(g.startButton, 0x10); Bit(g.selectButton, 0x20); Bit(g.leftStickButton, 0x40); Bit(g.rightStickButton, 0x80);
            Bit(g.leftShoulder, 0x100); Bit(g.rightShoulder, 0x200);
            Bit(g.buttonSouth, 0x1000); Bit(g.buttonEast, 0x2000); Bit(g.buttonWest, 0x4000); Bit(g.buttonNorth, 0x8000);
            Vector2 l = g.leftStick.ReadUnprocessedValue();
            return new PadSlots.Pad { on = true, buttons = n, x = l.x, y = l.y, lt = g.leftTrigger.ReadValue(), rt = g.rightTrigger.ReadValue() };
        }

        static float WindowsTrigger(int pad, PadButton b) => pad >= 0 && (b == PadButton.LT || b == PadButton.RT) ? xTrigger[pad, b - PadButton.LT] : 0.0f;
        // A trigger as the game reads it, 0 to 1 (the live line of Paramètres > Commandes).
        public static float Trigger(int pad, PadButton b) => PadAt(pad) is Gamepad g ? Mathf.Max(PadControl(g, b)?.ReadValue() ?? 0.0f, WindowsTrigger(pad, b)) : 0.0f;

        // An action is held when either of its two buttons is (a trigger past 0.12, XInput's own threshold); the right stick smashes too.
        // Raw stick values: the old deadzone replaces the Input System's.
        static InputState ReadPad(Gamepad g, int player)
        {
            Vector2 l = g.leftStick.ReadUnprocessedValue(), r = g.rightStick.ReadUnprocessedValue();
            var p = Settings.Current.PresetOf(player).pad;
            int at = Array.IndexOf(places, g);
            bool Down(PadButton b) => PadControl(g, b)?.ReadValue() > 0.12f || WindowsTrigger(at, b) > 0.12f;
            bool Held(Action a) => Down(p[(int)a, 0]) || Down(p[(int)a, 1]);
            var s = new InputState
            {
                stick = Deadzone(l.x, -l.y, 0.22f),  // the game's +y is down
                cstick = Deadzone(r.x, -r.y, 0.3f),
                jump = Held(Action.Jump),
                attack = Held(Action.Attack),
                special = Held(Action.Special),
                shield = Held(Action.Shield),
                grab = Held(Action.Grab),
                smash = Held(Action.Smash),
                ultimate = Held(Action.Ultimate),
                weapon = Held(Action.Weapon),
                tapJump = Settings.Current.tapJump && !g.dpad.up.isPressed,  // the stick jumps, the d-pad does not
            };
            if (g.dpad.left.isPressed) s.stick.x = -1.0f;
            if (g.dpad.right.isPressed) s.stick.x = 1.0f;
            if (g.dpad.up.isPressed) s.stick.y = -1.0f;
            if (g.dpad.down.isPressed) s.stick.y = 1.0f;
            return s;
        }
    }
}
