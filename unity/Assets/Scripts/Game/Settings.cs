using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ClashHorizon.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClashHorizon.Game
{
    // settings.cpp: the player's settings, key=value lines in clash_horizon.cfg as the old game's, in Unity's persistent
    // data folder. Fullscreen and the window's size are Unity's own: it remembers them, F11 included.
    // The key bindings are Unity's Key numbers (physical US positions), the pad's are PadButton numbers.
    public sealed class Settings
    {
        public int masterVolume = 80, musicVolume = 60, sfxVolume = 90;
        public bool vsync = true, showFps, showHitboxes, playerTags = true;
        public int screenShake = 2;  // 0 none, 1 light, 2 normal
        public int stocks = 3, cpuLevel = 5;
        public bool items = true, weapons = true, tapJump = true;
        public bool teams;  // team battle (2 v 2): red against blue
        public int menuBg;    // the featured arena behind the quiet screens, the next one at each main menu
        // Graphismes (settings.hpp): the effects' halo and light; AMD FSR 1 (0 native, 1 quality, 2 balanced, 3 performance);
        // 0 no anti-aliasing, 1 FXAA, 2 SSAA × 2; RCAS sharpness 0..100
        public bool highQuality = true;
        public int upscale, antiAlias = 1, sharpness = 50;
        public static readonly float[] kUpscale = { 1.0f, 1.0f / 1.5f, 1.0f / 1.7f, 0.5f };
        public float WorldScale => kUpscale[Math.Clamp(upscale, 0, 3)] * (antiAlias == 2 ? 2.0f : 1.0f);  // the fight's size, the frame's × this
        public int padStyle;  // the pad buttons shown: 0 the pad's own, 1 Xbox, 2 PS4, 3 PS5 (Steam Input may hide a pad's kind)

        // The button presets: three ready-made ones nobody can change, then those people make and name, tied to no player and no
        // pad. Each player picks one (choice: an index in both lists, one after the other).
        // shortcut: two players on one keyboard with two different presets may share a key, warn on the select screen if it happens
        public const int kMaxMine = 8, kPlayers = 4;
        public static readonly KeyPreset[] kReady =
        {
            // Left, Right, Up, Down, Jump, Attack, Special, Shield, Grab, Smash, Ultimate, Weapon; the pad: Jump to Weapon, up to two buttons each (Xbox names)
            new KeyPreset("CLASSIQUE",
                new[] { Key.A, Key.D, Key.W, Key.S, Key.Space, Key.J, Key.K, Key.L, Key.I, Key.O, Key.U, Key.E },
                new[] { Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.DownArrow, Key.Comma, Key.Period, Key.Slash, Key.RightShift,
                        Key.RightCtrl, Key.Semicolon, Key.Quote, Key.M },
                "X", "B", "A", "LT RT", "LB RB", "", "Back", "Y"),
            new KeyPreset("ACTION",  // jump under the thumb, the smash beside the attack
                new[] { Key.A, Key.D, Key.W, Key.S, Key.Space, Key.J, Key.L, Key.I, Key.U, Key.K, Key.E, Key.O },
                new[] { Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.DownArrow, Key.Comma, Key.Period, Key.RightShift, Key.Semicolon,
                        Key.RightCtrl, Key.Slash, Key.Quote, Key.M },
                "A", "X", "B", "LT RT", "LB", "Y", "Back", "RB"),
            new KeyPreset("GÂCHETTES",  // smash and shield on the triggers; on keyboard 1, shield, grab and weapon under the left hand
                new[] { Key.A, Key.D, Key.W, Key.S, Key.Space, Key.J, Key.K, Key.Q, Key.E, Key.L, Key.I, Key.R },
                new[] { Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.DownArrow, Key.Comma, Key.Period, Key.Slash, Key.M,
                        Key.Semicolon, Key.RightShift, Key.RightCtrl, Key.Quote },
                "A", "X", "B", "LT", "LB", "RT", "Y", "RB"),
        };
        public readonly List<KeyPreset> mine = new List<KeyPreset>();
        public readonly int[] choice = new int[kPlayers];
        public int PresetCount => kReady.Length + mine.Count;
        public KeyPreset PresetAt(int i) => i < 0 || i >= PresetCount ? kReady[0] : i < kReady.Length ? kReady[i] : mine[i - kReady.Length];
        public KeyPreset PresetOf(int player) => PresetAt(choice[player & 3]);
        public int AddPreset(string name, KeyPreset from)  // its index
        {
            mine.Add(from.Copy(name));
            return PresetCount - 1;
        }
        public void RemovePreset(int i)  // its players go back to the first one
        {
            mine.RemoveAt(i - kReady.Length);
            for (int p = 0; p < kPlayers; ++p) choice[p] = choice[p] == i ? 0 : choice[p] > i ? choice[p] - 1 : choice[p];
        }

        public static Settings Current = new Settings();
        public static string FilePath => Path.Combine(Application.persistentDataPath, "clash_horizon.cfg");
        public float ShakeScale => screenShake * 0.5f;  // 0, 0.5, 1

        static int B(bool b) => b ? 1 : 0;
        static readonly (string key, int lo, int hi, Func<Settings, int> get, Action<Settings, int> set)[] kFields =
        new (string key, int lo, int hi, Func<Settings, int> get, Action<Settings, int> set)[]
        {
            ("master_volume", 0, 100, s => s.masterVolume, (s, v) => s.masterVolume = v),
            ("music_volume", 0, 100, s => s.musicVolume, (s, v) => s.musicVolume = v),
            ("sfx_volume", 0, 100, s => s.sfxVolume, (s, v) => s.sfxVolume = v),
            ("vsync", 0, 1, s => B(s.vsync), (s, v) => s.vsync = v != 0),
            ("screen_shake", 0, 2, s => s.screenShake, (s, v) => s.screenShake = v),
            ("show_fps", 0, 1, s => B(s.showFps), (s, v) => s.showFps = v != 0),
            ("show_hitboxes", 0, 1, s => B(s.showHitboxes), (s, v) => s.showHitboxes = v != 0),
            ("player_tags", 0, 1, s => B(s.playerTags), (s, v) => s.playerTags = v != 0),
            ("stocks", 1, 5, s => s.stocks, (s, v) => s.stocks = v),
            ("items", 0, 1, s => B(s.items), (s, v) => s.items = v != 0),
            ("weapons", 0, 1, s => B(s.weapons), (s, v) => s.weapons = v != 0),
            ("teams", 0, 1, s => B(s.teams), (s, v) => s.teams = v != 0),
            ("tap_jump", 0, 1, s => B(s.tapJump), (s, v) => s.tapJump = v != 0),
            ("cpu_level", 1, Fighter.kMaxCpuLevel, s => s.cpuLevel, (s, v) => s.cpuLevel = v),
            ("menu_bg", 0, 2, s => s.menuBg, (s, v) => s.menuBg = v),
            ("pad_style", 0, 3, s => s.padStyle, (s, v) => s.padStyle = v),
            ("high_quality", 0, 1, s => B(s.highQuality), (s, v) => s.highQuality = v != 0),
            ("upscale", 0, 3, s => s.upscale, (s, v) => s.upscale = v),
            ("anti_alias", 0, 2, s => s.antiAlias, (s, v) => s.antiAlias = v),
            ("sharpness", 0, 100, s => s.sharpness, (s, v) => s.sharpness = v),
        }.Concat(Enumerable.Range(0, kPlayers).Select(p => ($"player{p + 1}.preset", 0, kReady.Length + kMaxMine - 1,
            (Func<Settings, int>)(s => s.choice[p]), (Action<Settings, int>)((s, v) => s.choice[p] = v)))).ToArray();

        // One preset's lines: kb1.left=15 ... kb2.weapon, then pad.jump=3 and pad.jump.2=0 ... pad.weapon.2
        static readonly string[] kIds = { "left", "right", "up", "down", "jump", "attack", "special", "shield", "grab", "smash", "ultimate", "weapon" };
        static readonly (string key, Func<KeyPreset, int> get, Action<KeyPreset, int> set)[] kBindings = Bindings().ToArray();
        static IEnumerable<(string key, Func<KeyPreset, int> get, Action<KeyPreset, int> set)> Bindings()
        {
            for (int kb = 0; kb < 2; ++kb)
                for (int a = 0; a < kIds.Length; ++a)
                {
                    int k = kb, i = a;
                    yield return ($"kb{kb + 1}.{kIds[a]}", s => (int)s.keys[k][i],
                                  (s, v) => { if (v != 0 && Enum.IsDefined(typeof(Key), v)) s.keys[k][i] = (Key)v; });  // a key Unity does not know is skipped
                }
            for (int a = 4; a < kIds.Length; ++a)
                for (int slot = 0; slot < 2; ++slot)
                {
                    int i = a, sl = slot;
                    yield return ($"pad.{kIds[a]}" + (slot == 1 ? ".2" : ""), s => (int)s.pad[i, sl],
                                  (s, v) => s.pad[i, sl] = (Controls.PadButton)Math.Clamp(v, 0, (int)Controls.PadButton.Back));
                }
        }

        public string ToText()
        {
            var sb = new StringBuilder("# Clash Horizon - parametres\n");
            foreach (var f in kFields) sb.Append(f.key).Append('=').Append(f.get(this)).Append('\n');
            for (int i = 0; i < mine.Count; ++i)
            {
                sb.Append($"preset{i + 1}.name=").Append(mine[i].name).Append('\n');
                foreach (var b in kBindings) sb.Append($"preset{i + 1}.").Append(b.key).Append('=').Append(b.get(mine[i])).Append('\n');
            }
            return sb.ToString();
        }

        // Unknown keys and bad lines are skipped and values clamped: an old or hand-edited file never breaks the game.
        public static Settings FromText(string text)
        {
            var s = new Settings();
            var old = kReady[0].Copy("PERSO");  // up to 16.9: one set for everyone, outside any preset
            foreach (string line in text.Split('\n'))
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                var to = old;
                int dot = key.IndexOf('.');
                if (dot > 0 && key.StartsWith("preset", StringComparison.Ordinal))
                {
                    if (!int.TryParse(key.Substring(6, dot - 6), NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < 1 || n > kMaxMine) continue;
                    while (s.mine.Count < n) s.AddPreset("PERSO " + (s.mine.Count + 1), kReady[0]);
                    to = s.mine[n - 1];
                    key = key.Substring(dot + 1);
                    if (key == "name")
                    {
                        if (KeyPreset.Clean(value) is { Length: > 0 } name) to.name = name;
                        continue;
                    }
                }
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) continue;
                foreach (var b in kBindings) if (b.key == key) b.set(to, v);
                if (to != old) continue;
                foreach (var f in kFields)
                    if (f.key == key) f.set(s, Math.Clamp(v, f.lo, f.hi));
            }
            if (s.mine.Count < kMaxMine && !old.SameAs(kReady[0]))  // the old set becomes a preset: player 1's, and player 2's if keyboard 2 changed
            {
                int i = s.AddPreset(old.name, old);
                s.choice[0] = i;
                if (!old.keys[1].SequenceEqual(kReady[0].keys[1])) s.choice[1] = i;
            }
            for (int p = 0; p < kPlayers; ++p) if (s.choice[p] >= s.PresetCount) s.choice[p] = 0;
            return s;
        }

        public static void Load()
        {
            try { if (File.Exists(FilePath)) Current = FromText(File.ReadAllText(FilePath)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }  // unreadable: the defaults
        }

        public static void Save()
        {
            if (!Application.isPlaying) return;  // the EditMode tests must not write the player's own file
            try { File.WriteAllText(FilePath, Current.ToText()); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("settings not saved: " + e.Message); }
        }

        // The volumes and the frame pacing. V-Sync only on a 60 Hz screen: the game counts its time in 60ths of a second.
        public void Apply()
        {
            Audio.SetVolumes(masterVolume, musicVolume, sfxVolume);
            QualitySettings.vSyncCount = vsync && Math.Abs((float)Screen.currentResolution.refreshRateRatio.value - 60.0f) < 1.5f ? 1 : 0;
            Application.targetFrameRate = 60;
        }
    }

    // One set of buttons: both sides of the keyboard and the pad.
    public sealed class KeyPreset
    {
        public const int kMaxName = 10;
        public string name;
        public readonly Key[][] keys;                 // [keyboard][Controls.Action]
        public readonly Controls.PadButton[,] pad;    // [Controls.Action, first or second button]

        KeyPreset(string name, Key[][] keys, Controls.PadButton[,] pad) => (this.name, this.keys, this.pad) = (name, keys, pad);
        public KeyPreset(string name, Key[] kb1, Key[] kb2, params string[] buttons) : this(name, new[] { kb1, kb2 }, new Controls.PadButton[kb1.Length, 2])
        {
            for (int a = 0; a < buttons.Length; ++a)
            {
                string[] b = buttons[a].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                for (int sl = 0; sl < b.Length; ++sl) pad[a + 4, sl] = (Controls.PadButton)Enum.Parse(typeof(Controls.PadButton), b[sl]);
            }
        }
        public KeyPreset Copy(string name) => new KeyPreset(name, new[] { (Key[])keys[0].Clone(), (Key[])keys[1].Clone() }, (Controls.PadButton[,])pad.Clone());
        public bool SameAs(KeyPreset o) => keys[0].SequenceEqual(o.keys[0]) && keys[1].SequenceEqual(o.keys[1]) && pad.Cast<Controls.PadButton>().SequenceEqual(o.pad.Cast<Controls.PadButton>());

        // What a name may hold: capitals, digits, a few signs, 10 at most
        public static string Clean(string s)
        {
            s = new string(s.ToUpperInvariant().Where(c => c <= 0xff && char.IsLetterOrDigit(c) || " -_.!".IndexOf(c) >= 0).ToArray()).TrimStart();
            return s.Length > kMaxName ? s.Substring(0, kMaxName) : s;
        }
    }
}
