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

        // Left, Right, Up, Down, Jump, Attack, Special, Shield, Grab, Smash, Ultimate, Weapon (above Current: it uses them)
        public static readonly Key[][] kDefaultKeys =
        {
            new[] { Key.A, Key.D, Key.W, Key.S, Key.Space, Key.J, Key.K, Key.L, Key.I, Key.O, Key.U, Key.E },
            new[] { Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.DownArrow, Key.Comma, Key.Period, Key.Slash, Key.RightShift,
                    Key.RightCtrl, Key.Semicolon, Key.Quote, Key.M },
        };
        // two buttons an action (Xbox names): X jumps, B attacks, A specials, a trigger shields, a bumper grabs, Back the ultimate, Y the weapon
        static readonly Controls.PadButton[,] kDefaultPad =
        {
            { 0, 0 }, { 0, 0 }, { 0, 0 }, { 0, 0 }, { Controls.PadButton.X, 0 }, { Controls.PadButton.B, 0 }, { Controls.PadButton.A, 0 },
            { Controls.PadButton.LT, Controls.PadButton.RT }, { Controls.PadButton.LB, Controls.PadButton.RB }, { 0, 0 },
            { Controls.PadButton.Back, 0 }, { Controls.PadButton.Y, 0 },
        };
        public Key[][] keys = { (Key[])kDefaultKeys[0].Clone(), (Key[])kDefaultKeys[1].Clone() };
        public const int kPads = 4;
        public readonly Controls.PadButton[][,] pads = Enumerable.Range(0, kPads).Select(_ => (Controls.PadButton[,])kDefaultPad.Clone()).ToArray();  // each player's own, whatever their pad
        public void ResetKeys(int kb) => keys[kb] = (Key[])kDefaultKeys[kb].Clone();
        public void ResetPad(int p) => pads[p] = (Controls.PadButton[,])kDefaultPad.Clone();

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
        }.Concat(Bindings()).ToArray();

        // kb1.left=15 ... kb2.weapon, then pad1.jump=3 and pad1.jump.2=0 ... pad4.weapon.2; a key Unity does not know is skipped
        static IEnumerable<(string key, int lo, int hi, Func<Settings, int> get, Action<Settings, int> set)> Bindings()
        {
            string[] ids = { "left", "right", "up", "down", "jump", "attack", "special", "shield", "grab", "smash", "ultimate", "weapon" };
            for (int kb = 0; kb < 2; ++kb)
                for (int a = 0; a < ids.Length; ++a)
                {
                    int k = kb, i = a;
                    yield return ($"kb{kb + 1}.{ids[a]}", 0, int.MaxValue, s => (int)s.keys[k][i],
                                  (s, v) => { if (v != 0 && Enum.IsDefined(typeof(Key), v)) s.keys[k][i] = (Key)v; });
                }
            for (int pad = 0; pad < kPads; ++pad)
                for (int a = 4; a < ids.Length; ++a)
                    for (int slot = 0; slot < 2; ++slot)
                    {
                        int p = pad, i = a, sl = slot;
                        yield return ($"pad{pad + 1}.{ids[a]}" + (slot == 1 ? ".2" : ""), 0, (int)Controls.PadButton.Back, s => (int)s.pads[p][i, sl],
                                      (s, v) => s.pads[p][i, sl] = (Controls.PadButton)v);
                    }
        }

        public string ToText()
        {
            var sb = new StringBuilder("# Clash Horizon - parametres\n");
            foreach (var f in kFields) sb.Append(f.key).Append('=').Append(f.get(this)).Append('\n');
            return sb.ToString();
        }

        // Unknown keys and bad lines are skipped and values clamped: an old or hand-edited file never breaks the game.
        public static Settings FromText(string text)
        {
            var s = new Settings();
            foreach (string line in text.Split('\n'))
            {
                int eq = line.IndexOf('=');
                if (eq < 0 || !int.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) continue;
                string key = line.Substring(0, eq).Trim();
                // up to 16.9 the players shared one set (pad.jump=3): each starts from it
                string[] keys = key.StartsWith("pad.", StringComparison.Ordinal) ? Enumerable.Range(1, kPads).Select(p => $"pad{p}{key.Substring(3)}").ToArray() : new[] { key };
                foreach (var f in kFields)
                    if (keys.Contains(f.key)) f.set(s, Math.Clamp(v, f.lo, f.hi));
            }
            return s;
        }

        public static void Load()
        {
            try { if (File.Exists(FilePath)) Current = FromText(File.ReadAllText(FilePath)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }  // unreadable: the defaults
        }

        public static void Save()
        {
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
}
