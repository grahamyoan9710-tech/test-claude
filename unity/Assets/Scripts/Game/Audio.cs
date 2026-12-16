using System;
using System.Collections.Generic;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // audio.hpp Sfx, in the old order (the files: Resources/Audio/sfx_<kSfxNames>).
    public enum Sfx { HitLight, HitMedium, HitHeavy, HitFire, HitElectric, HitSlash, Swing, Jump, AirJump, Land, ShieldHit, ShieldBreak, KO, Crowd,
        Projectile, Grab, Counter, Ledge, MenuMove, MenuSelect, MenuBack, Beep, Go, GameSet, UltReady, UltUnleash, WindGust, IceCrack,
        PetalSwish, HitHoly, HitGloom, BeamHum, BeamBlast, Explosion, ImpactBoom, CutIn, DomainDrone, WeaponPickup, WeaponBreak, Reflect, Count }

    // audio.cpp: the recorded sounds and lines, and the chiptune made on the fly.
    // shortcut: no recorded music (none exists) nor synthesized stand-ins for missing sounds (all 40 are recorded); voiceKey comes with the results (H3).
    public static class Audio
    {
        public static readonly string[] kSfxNames = { "hit_light", "hit_medium", "hit_heavy", "hit_fire", "hit_electric", "hit_slash",
            "swing", "jump", "air_jump", "land", "shield_hit", "shield_break", "ko", "crowd", "projectile", "grab", "counter", "ledge",
            "menu_move", "menu_select", "menu_back", "beep", "go", "game_set", "ult_ready", "ult_unleash", "wind_gust", "ice_crack",
            "petal_swish", "hit_holy", "hit_gloom", "beam_hum", "beam_blast", "explosion", "impact_boom", "cut_in", "domain_drone",
            "weapon_pickup", "weapon_break", "reflect" };
        const int kVoices = 4, kRate = 22050;  // each sound can overlap itself 4 times
        const float kTau = 6.2831853f;
        static bool ready, muted;
        static float sfxGain = 0.9f;
        static volatile float musicGain = 0.6f;  // read by the audio thread
        static volatile int musicMode;
        static volatile bool musicMuted;
        static readonly AudioSource[,] voices = new AudioSource[(int)Sfx.Count, kVoices];
        static readonly int[] next = new int[(int)Sfx.Count];
        static readonly Dictionary<string, AudioClip> lines = new Dictionary<string, AudioClip>();
        static AudioSource line;

        public static void Init(GameObject host)
        {
            if (ready) return;
            if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null) host.AddComponent<AudioListener>();  // the scene has none
            for (int i = 0; i < (int)Sfx.Count; ++i)
            {
                var c = Resources.Load<AudioClip>("Audio/sfx_" + kSfxNames[i]);
                if (c != null) c.LoadAudioData();  // imported without preloading
                for (int v = 0; v < kVoices; ++v)
                {
                    var s = host.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.clip = c;
                    voices[i, v] = s;
                }
            }
            foreach (var c in Resources.LoadAll<AudioClip>("Audio"))
                if (c.name.StartsWith("voice_", StringComparison.Ordinal))
                {
                    c.LoadAudioData();
                    lines[c.name.Substring(6)] = c;
                }
            line = host.AddComponent<AudioSource>();
            line.playOnAwake = false;
            var music = host.AddComponent<AudioSource>();
            music.clip = AudioClip.Create("music", kRate * 60, 1, kRate, true, OnMusic);
            music.loop = true;
            music.Play();
            ready = true;
        }

        public static void Play(Sfx s, float volume = 1.0f, float pitch = 1.0f)
        {
            if (!ready || muted) return;
            int i = (int)s;
            var src = voices[i, next[i]];
            next[i] = (next[i] + 1) % kVoices;
            src.volume = 0.75f * Math.Min(1.0f, volume * sfxGain);  // the old game scaled its recorded sounds to 3/4 at load
            src.pitch = pitch;
            src.Play();
        }

        public static void Voice(string key, float volume = 1.0f)  // the announcer: a new line cuts the last one
        {
            if (!ready || muted || key == null || !lines.TryGetValue(key, out var c)) return;
            line.Stop();
            line.clip = c;
            line.volume = Math.Min(1.0f, volume * Math.Max(sfxGain, 0.25f));
            line.Play();
        }

        public static void SetMusic(int mode) => musicMode = mode;  // 0 silence, 1 menus, 2 battle

        public static void SetVolumes(int master, int music, int sfx)
        {
            if (ready) AudioListener.volume = master / 100.0f;
            musicGain = music / 100.0f;
            sfxGain = sfx / 100.0f;
        }

        public static void ToggleMute()
        {
            muted = !muted;
            musicMuted = muted;
        }

        // musicCallback: A minor, Am F C G in battle (150 bpm), Am F Dm E in the menus (104 bpm); mode 0 fades to silence.
        static readonly int[,,] kProg = { { { 57, 60, 64 }, { 53, 57, 60 }, { 48, 52, 55 }, { 55, 59, 62 } },
                                          { { 57, 60, 64 }, { 53, 57, 60 }, { 50, 53, 57 }, { 52, 56, 59 } } };
        static readonly int[] kLead = { 76, -1, 74, 76, -1, 72, -1, 69, 72, -1, 74, -1, 76, -1, 79, -1,
                                        77, -1, 76, 74, -1, 72, -1, 74, 71, -1, 72, -1, 74, -1, -1, -1 };
        static readonly bool[] kBassHit = { true, false, false, true, false, false, true, false, true, false, false, true, false, false, true, false };
        static double mt;
        static float mvol;
        static uint noise = 22222u;

        static float Nz()
        {
            noise = noise * 1664525u + 1013904223u;
            return (float)((noise >> 9) & 0x7FFF) / 16384.0f - 1.0f;
        }

        static float NoteFreq(int midi) => 440.0f * MathF.Pow(2.0f, (midi - 69) / 12.0f);

        public static void OnMusic(float[] data)
        {
            int mode = musicMode, pr = mode == 2 ? 0 : 1;
            float bpm = mode == 2 ? 150.0f : 104.0f;
            double step = 60.0 / bpm / 4.0;  // a 16th note
            for (int i = 0; i < data.Length; ++i)
            {
                float target = mode == 0 || musicMuted ? 0.0f : 1.0f;
                mvol += (target - mvol) * 0.0005f;
                long s16 = (long)(mt / step);
                double inStep = mt - s16 * step;
                int bar = (int)(s16 / 16 % 4), st = (int)(s16 % 16);
                float v = 0.0f;
                if (mvol > 0.001f)
                {
                    int lastHit = st;  // the bass
                    while (!kBassHit[lastHit]) --lastHit;
                    double since = inStep + (st - lastHit) * step;
                    float bf = NoteFreq(kProg[pr, bar, 0] - 24);
                    float tri = 2.0f * MathF.Abs(2.0f * (float)(mt * bf % 1.0) - 1.0f) - 1.0f;
                    v += 0.32f * tri * (float)Math.Exp(-since * 5.0);
                    float af = NoteFreq(kProg[pr, bar, st % 4 == 3 ? 1 : st % 3] + 12);  // the arpeggio
                    float duty = (float)(mt * af % 1.0) < 0.25f ? 1.0f : -1.0f;
                    v += (mode == 2 ? 0.08f : 0.06f) * duty * (float)Math.Exp(-inStep * 18.0);
                    if (mode == 2)
                    {
                        int li = (int)(s16 / 2 % 64);  // the lead, on the loop's second half
                        if (li >= 32)
                        {
                            int k = li - 32, n = kLead[k];
                            while (n < 0 && k > 0) n = kLead[--k];
                            double since2 = mt - (double)(s16 / 2 * 2 - (li - 32 - k) * 2) * step;
                            if (n > 0)
                            {
                                float sq = (float)(mt * NoteFreq(n) % 1.0) < 0.5f ? 1.0f : -1.0f;
                                v += 0.07f * sq * (float)Math.Exp(-since2 * 2.5);
                            }
                        }
                        // the drums
                        if (st % 8 == 0) v += 0.45f * (float)Math.Sin(kTau * 55.0 * inStep * (1.0 + 2.0 * Math.Exp(-inStep * 30.0))) * (float)Math.Exp(-inStep * 14.0);
                        if (st % 8 == 4) v += 0.22f * Nz() * (float)Math.Exp(-inStep * 20.0);
                        if (st % 2 == 0) v += 0.05f * Nz() * (float)Math.Exp(-inStep * 80.0);
                    }
                }
                data[i] = Clampf((float)(v * mvol * 1.3f * musicGain), -1.0f, 1.0f) * (30000.0f / 32768.0f);  // the old 16-bit output's level
                mt += 1.0 / kRate;
            }
        }
    }
}
