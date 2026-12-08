using System;
using System.Globalization;
using System.IO;
using System.Text;
using ClashHorizon.Core;
using UnityEngine;

namespace ClashHorizon.Game
{
    // settings.cpp: the player's settings, key=value lines in clash_horizon.cfg as the old game's, in Unity's persistent
    // data folder. Fullscreen and the window's size are Unity's own: it remembers them, F11 included.
    // shortcut: no key or pad bindings in the file yet; they join it with the Commandes tab.
    public sealed class Settings
    {
        public int masterVolume = 80, musicVolume = 60, sfxVolume = 90;
        public bool vsync = true, showFps, showHitboxes, playerTags = true;
        public int screenShake = 2;  // 0 none, 1 light, 2 normal
        public int stocks = 3, cpuLevel = 5;
        public bool items = true, weapons = true, tapJump = true;
        public int menuBg;    // the featured arena behind the quiet screens, the next one at each main menu
        public int padStyle;  // the pad buttons shown: 0 the pad's own, 1 Xbox, 2 PS4, 3 PS5 (Steam Input may hide a pad's kind)

        public static Settings Current = new Settings();
        public static string FilePath => Path.Combine(Application.persistentDataPath, "clash_horizon.cfg");
        public float ShakeScale => screenShake * 0.5f;  // 0, 0.5, 1

        static int B(bool b) => b ? 1 : 0;
        static readonly (string key, int lo, int hi, Func<Settings, int> get, Action<Settings, int> set)[] kFields =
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
            ("tap_jump", 0, 1, s => B(s.tapJump), (s, v) => s.tapJump = v != 0),
            ("cpu_level", 1, Fighter.kMaxCpuLevel, s => s.cpuLevel, (s, v) => s.cpuLevel = v),
            ("menu_bg", 0, 2, s => s.menuBg, (s, v) => s.menuBg = v),
            ("pad_style", 0, 3, s => s.padStyle, (s, v) => s.padStyle = v),
        };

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
                foreach (var f in kFields)
                    if (f.key == key) f.set(s, Math.Clamp(v, f.lo, f.hi));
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
