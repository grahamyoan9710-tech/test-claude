using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using Rect = UnityEngine.Rect;
using static ClashHorizon.Game.Common;

namespace ClashHorizon.Game
{
    // screen_settings.cpp « Prestige »: the settings, from the main menu and from the pause. The tabs on the left as on the main
    // menu, the drawer of rows on the night raised on the right; each change is applied and saved at once.
    // shortcut: no GRAPHISMES tab (the Unity render has none of the old lighting, FSR or anti-aliasing); COMMANDES shows the pad's
    // eight buttons on a grid, not wired to a drawing of the pad, and rebinds only an action's first button. Add them if players ask.
    public sealed class SettingsScreen
    {
        enum Kind { Slider, Toggle, Select, Number, Button }
        static readonly Color32 kRim = new Color32(214, 226, 255, 255), kWhite = new Color32(255, 255, 255, 255);
        const float kX = 548, kR = 1240, kRowsY = 118, kRowH = 48;  // the drawer's column; a row is 47 and its hairline (9 fit above the help)
        const FontKind B = FontKind.Body;

        static readonly string[] kTabs = { "AUDIO", "AFFICHAGE", "GRAPHISMES", "JEU", "COMMANDES" };
        static readonly string[] kTabSub =
        {
            "Le volume de tout le jeu, de la musique et des effets.",
            "L'écran, la résolution et ce qui s'affiche pendant les combats.",
            "La qualité de l'image : les effets, la mise à l'échelle, l'anticrénelage.",
            "Les règles par défaut des prochains combats.",
            "Choisis le périphérique : seules ses touches s'affichent.",
        };
        static readonly string[] kYesNo = { "OUI", "NON" };
        // A row's key is tab * 10 + row.
        static readonly (string title, string sub, Kind kind, string help, string[] opts)[][] kRows =
        {
            new[]
            {
                ("Volume général", "Tout le jeu", Kind.Slider, "Volume de tout le jeu.", (string[])null),
                ("Musique", "Menus et combats", Kind.Slider, "Volume des musiques des menus et des combats.", null),
                ("Effets sonores", "Coups, sauts, K.O., la foule", Kind.Slider, "Coups, sauts, K.O., cris de la foule...", null),
                ("Tester le son", "Un coup puissant et la foule", Kind.Button, "Joue un coup puissant et les cris de la foule.", new[] { "ÉCOUTER" }),
            },
            new[]
            {
                ("Mode d'affichage", "Touche F11", Kind.Toggle,
                 "Plein écran : le jeu couvre tout l'écran, sans changer la résolution de l'écran (aucune bande noire). Fenêtré : " +
                 "une fenêtre de la taille choisie.", new[] { "PLEIN ÉCRAN", "FENÊTRÉ" }),
                ("Résolution", "Celles de ton écran", Kind.Select,
                 "La taille de l'image envoyée à l'écran, ou de la fenêtre. La qualité de l'image se règle dans Graphismes.", null),
                ("Synchronisation verticale", "V-Sync", Kind.Toggle,
                 "Les images sont calées sur l'écran, sans déchirure. Sans, la latence baisse un peu mais l'image peut se déchirer.",
                 kYesNo),
                ("Secousses de l'écran", "Gros coups et K.O.", Kind.Toggle, "Tremblements de la caméra lors des gros coups et des K.O.",
                 new[] { "NON", "LÉGÈRES", "NORMALES" }),
                ("Noms au-dessus des joueurs", "J1, J2... ou CPU", Kind.Toggle, "Affiche J1, J2... ou CPU au-dessus de chaque combattant.",
                 kYesNo),
                ("Compteur d'images", "FPS, en haut à gauche", Kind.Toggle, "Affiche le nombre d'images par seconde en haut à gauche.", kYesNo),
                ("Zones de coup", "Hitboxes · touche F1", Kind.Toggle, "Montre les zones d'attaque pendant les combats.", kYesNo),
            },
            new[]
            {
                ("Préréglage", "Règle les trois suivants", Kind.Select,
                 "Règle la qualité, la mise à l'échelle et l'anticrénelage d'un coup. Performance : le plus de FPS. Ultra : tout au " +
                 "maximum. Perso : tes propres choix.", new[] { "PERFORMANCE", "ÉQUILIBRÉ", "QUALITÉ", "ULTRA", "PERSO" }),
                ("Qualité graphique", "Halos et lumière des effets", Kind.Toggle,
                 "Haute : le halo des effets, leur lumière sur le ciel et les plateformes, les ombres des combattants. Moyenne : " +
                 "rendu simple, plus léger.", new[] { "HAUTE", "MOYENNE" }),
                ("Mise à l'échelle", "AMD FSR 1", Kind.Select,
                 "AMD FSR 1, le vrai (EASU agrandit l'image en gardant les bords nets, RCAS la rend nette). Le combat est calculé " +
                 "plus petit puis agrandi : plus de FPS. Les menus et les textes ne sont jamais réduits.",
                 new[] { "NATIVE", "FSR 1 · QUALITÉ", "FSR 1 · ÉQUILIBRÉ", "FSR 1 · PERFORMANCE" }),
                ("Anticrénelage", "Bords en escalier", Kind.Toggle,
                 "FXAA : léger, presque gratuit. SSAA ×2 : l'image est calculée deux fois plus grande puis réduite, le plus beau et " +
                 "le plus lourd.", new[] { "NON", "FXAA", "SSAA ×2" }),
                ("Netteté", "RCAS de FSR 1", Kind.Slider, "La netteté de FSR 1 (RCAS) : 100 = la plus forte, 0 = la plus douce.", null),
                ("Reflets du sol", "Arènes au sol brillant", Kind.Toggle,
                 "Les sols brillants reflètent le ciel et les combattants. Sans, la carte graphique copie deux images de moins à chaque image.",
                 kYesNo),
            },
            new[]
            {
                ("Vies par défaut", "Par combattant", Kind.Number, "Nombre de vies de chaque combattant au début d'un match.", null),
                ("Clash Orb", "La briser remplit l'ultime", Kind.Toggle,
                 "L'orbe qui traverse l'arène. La casser donne l'ultime : c'est la seule façon de l'obtenir.", kYesNo),
                ("Armes", "Elles tombent sur l'arène", Kind.Toggle,
                 "Les deux armes de chaque combattant tombent sur l'arène : il prend la sienne en restant dessus, touche Arme " +
                 "maintenue 1 s.", kYesNo),
                ("Niveau des ordinateurs", "Le 10 frappe deux fois plus fort", Kind.Number,
                 "Niveau par défaut des combattants contrôlés par l'ordinateur.", null),
                ("Saut avec Haut", "Stick ou touche", Kind.Toggle,
                 "Haut fait sauter. Haut + attaque ou spéciale ensemble reste un coup vers le haut.", kYesNo),
                ("Tout réinitialiser", "Paramètres", Kind.Button, "Remet tous les paramètres par défaut.", new[] { "RÉINITIALISER" }),
            },
            Array.Empty<(string, string, Kind, string, string[])>(),  // COMMANDES has its own rows
        };
        static readonly string[] kActions = { "Gauche", "Droite", "Haut", "Bas", "Saut", "Attaque", "Spéciale", "Bouclier", "Saisie", "Attaque smash", "Ultime", "Arme" };
        static readonly string[] kDevices = { "CLAVIER 1", "CLAVIER 2", "MANETTE" }, kStyles = { "AUTO", "XBOX", "PS4", "PS5" },
            kForced = { "Manette Xbox", "DualShock 4 · PS4", "DualSense · PS5" };
        const string kReset = "RÉINITIALISER CE PÉRIPHÉRIQUE";

        int tab, tabFrom, tabAt, row, col, frames, dragSlider = -1, soundTestAt = -1000;
        int device = -1, listen = -1;  // Commandes: the device shown (-1: the one the prompts follow), the action waiting for its key

        public SettingsScreen(int tab = 0) { this.tab = tabFrom = Math.Clamp(tab, 0, kTabs.Length - 1); }

        // ---- The values ----
        static int ChoiceOf(int key)
        {
            var s = Settings.Current;
            return key switch
            {
                10 => Screen.fullScreen ? 0 : 1,
                12 => s.vsync ? 0 : 1,
                13 => s.screenShake,
                14 => s.playerTags ? 0 : 1,
                15 => s.showFps ? 0 : 1,
                16 => s.showHitboxes ? 0 : 1,
                21 => s.highQuality ? 0 : 1,
                23 => s.antiAlias,
                25 => s.reflections ? 0 : 1,
                31 => s.items ? 0 : 1,
                32 => s.weapons ? 0 : 1,
                34 => s.tapJump ? 0 : 1,
                _ => 0,
            };
        }
        static void SetChoice(int key, int k)
        {
            var s = Settings.Current;
            switch (key)
            {
                case 10: GameMain.SetFullscreen(k == 0); break;
                case 12: s.vsync = k == 0; break;
                case 13: s.screenShake = k; break;
                case 14: s.playerTags = k == 0; break;
                case 15: s.showFps = k == 0; break;
                case 16: s.showHitboxes = k == 0; break;
                case 21: s.highQuality = k == 0; break;
                case 23: s.antiAlias = k; break;
                case 25: s.reflections = k == 0; break;
                case 31: s.items = k == 0; break;
                case 32: s.weapons = k == 0; break;
                case 34: s.tapJump = k == 0; break;
            }
        }
        static int SliderOf(int key)
        {
            var s = Settings.Current;
            return key switch { 0 => s.masterVolume, 1 => s.musicVolume, 2 => s.sfxVolume, _ => s.sharpness };
        }
        static void SetSlider(int key, int v)
        {
            var s = Settings.Current;
            switch (key)
            {
                case 0: s.masterVolume = v; break;
                case 1: s.musicVolume = v; break;
                case 2: s.sfxVolume = v; break;
                default: s.sharpness = v; break;
            }
        }

        // The graphics presets (Qualité, Mise à l'échelle, Anticrénelage); anything else is « Perso ».
        // shortcut: no « Lancer de rayons » in them, add it when the old game's traced light is ported.
        static readonly (bool high, int upscale, int aa)[] kPresets = { (false, 3, 1), (true, 1, 1), (true, 0, 1), (true, 0, 2) };
        static int PresetOf(Settings s)
        {
            int i = Array.IndexOf(kPresets, (s.highQuality, s.upscale, s.antiAlias));
            return i < 0 ? 4 : i;
        }
        // What a « < value > » row shows: the resolution, the preset or the upscaling
        static string SelText(int key, string[] opts) =>
            key == 20 ? opts[PresetOf(Settings.Current)] : key == 22 ? opts[Settings.Current.upscale] : ResolutionText;

        // The screen's own sizes, smallest first; the window's if the screen gives none.
        static List<(int w, int h)> Resolutions()
        {
            var list = new List<(int w, int h)>();
            foreach (var r in Screen.resolutions)
                if (!list.Contains((r.width, r.height))) list.Add((r.width, r.height));
            if (list.Count == 0) list.Add((Screen.width, Screen.height));
            list.Sort();
            return list;
        }
        static string ResolutionText => $"{Screen.width} × {Screen.height}";

        static int Wrap(int v, int n) => (v % n + n) % n;

        void Change(int r, int delta)
        {
            var d = kRows[tab][r];
            int key = tab * 10 + r;
            var s = Settings.Current;
            switch (d.kind)
            {
                case Kind.Slider: SetSlider(key, Math.Clamp(SliderOf(key) + delta * 5, 0, 100)); break;
                case Kind.Toggle: SetChoice(key, Wrap(ChoiceOf(key) + delta, d.opts.Length)); break;
                case Kind.Select when key == 20:  // a preset sets the rows under it; from « Perso », the first or the last
                {
                    int p = PresetOf(s), q = p == 4 ? (delta > 0 ? 0 : 3) : Wrap(p + delta, 4);
                    (s.highQuality, s.upscale, s.antiAlias) = kPresets[q];
                    break;
                }
                case Kind.Select when key == 22: s.upscale = Wrap(s.upscale + delta, 4); break;
                case Kind.Select:
                {
                    var list = Resolutions();
                    var (w, h) = list[Wrap(Math.Max(0, list.IndexOf((Screen.width, Screen.height))) + delta, list.Count)];
                    Screen.SetResolution(w, h, Screen.fullScreenMode);
                    break;
                }
                case Kind.Number:
                    if (key == 30) s.stocks = 1 + Wrap(s.stocks - 1 + delta, 5);
                    else s.cpuLevel = 1 + Wrap(s.cpuLevel - 1 + delta, Fighter.kMaxCpuLevel);
                    break;
                case Kind.Button:
                    if (key == 3)
                    {
                        Audio.Play(Sfx.HitHeavy);
                        Audio.Play(Sfx.Crowd, 0.8f);
                        soundTestAt = frames;
                    }
                    else Settings.Current = new Settings();  // shortcut: no « Paramètres par défaut rétablis » toast, there is no toast yet
                    break;
            }
            Settings.Current.Apply();
            Settings.Save();
            if (key != 3) Audio.Play(Sfx.MenuMove, 0.8f);
        }

        // ---- Where things are ----
        (float top, float h, float nameX) TabBox(int i)
        {
            float em = i == tab ? 76.0f : 46.0f;
            return (150.0f + i * 62.0f + (i > tab ? 34.0f : 0.0f), 0.84f * em, 56.0f);  // yoyo: no number beside a menu choice
        }
        Rect TabRect(int i)
        {
            var b = TabBox(i);
            return new Rect(56, b.top, b.nameX + Ui.BigWidth(kTabs[i], i == tab ? 76 : 46, Ui.Face.Cond) - 56, b.h);
        }
        static readonly Rect kClose = new Rect(1200, 40, 40, 40);
        static Rect RowRect(int r) => new Rect(kX, kRowsY + r * kRowH, kR - kX, kRowH);
        static float RowCy(int r) => kRowsY + r * kRowH + 24.0f;

        static float SegWidth(string s) => MathF.Max(64.0f, Ui.CapsWidth(s, 10, 0.1f) + 1.0f + 24.0f);
        static float TogWidth(string[] opts)
        {
            float w = 2.0f;
            foreach (string o in opts) w += SegWidth(o);
            return w;
        }
        static Rect TogSeg(string[] opts, float cy, int k)
        {
            float x = kR - TogWidth(opts) + 1.0f;
            for (int i = 0; i < k; ++i) x += SegWidth(opts[i]);
            return new Rect(x, cy - 16, SegWidth(opts[k]), 32);
        }
        static Rect SelBox(string text, float cy)
        {
            float w = 32.0f + MathF.Max(196.0f, Ui.CapsWidth(text, 10, 0.12f) + 1.2f) + 32.0f + 2.0f;
            return new Rect(kR - w, cy - 17, w, 34);
        }
        static Rect SelPrev(string text, float cy) => new Rect(SelBox(text, cy).x + 1, cy - 16, 32, 32);
        static Rect SelNext(string text, float cy) => new Rect(SelBox(text, cy).xMax - 33, cy - 16, 32, 32);
        static Rect NumPrev(float cy) => new Rect(kR - 120, cy - 16, 32, 32);
        static Rect NumNext(float cy) => new Rect(kR - 32, cy - 16, 32, 32);
        static Rect SliderPrev(float cy) => new Rect(kR - 362, cy - 16, 32, 32);
        static Rect SliderTrack(float cy) => new Rect(kR - 316, cy - 1.5f, 220, 3);
        static Rect SliderNext(float cy) => new Rect(kR - 82, cy - 16, 32, 32);
        static Rect BtnRect(string label, float y)
        {
            float w = Ui.CapsWidth(label, 10, 0.12f) + 1.2f + 34.0f;
            return new Rect(kR - w, y, w, 34);
        }

        // true: back where it was opened (saved)
        public bool Update(Controls.MenuNav nav)
        {
            ++frames;
            if (listen >= 0)  // waiting for a key or a button: nothing else moves
            {
                Listen();
                return false;
            }
            int before = (((tab * 4 + device + 1) * 10) + row) * 2 + col;
            void Open(int t)
            {
                if (t == tab) return;
                (tabFrom, tab, tabAt, row) = (tab, t, frames, 0);
            }
            var kb = Keyboard.current;  // Q and E where they lie (A and E on AZERTY: the keys around Up)
            if ((kb != null && kb.qKey.wasPressedThisFrame) || Controls.PadAnyPressed(Controls.PadButton.LB)) Open((tab + kTabs.Length - 1) % kTabs.Length);
            if ((kb != null && kb.eKey.wasPressedThisFrame) || Controls.PadAnyPressed(Controls.PadButton.RB)) Open((tab + 1) % kTabs.Length);
            for (int i = 0; i < kTabs.Length; ++i)
                if (Ui.Clicked(TabRect(i))) Open(i);

            if (tab == 4) UpdateControls(nav);
            else UpdateRows(nav);
            if ((((tab * 4 + device + 1) * 10) + row) * 2 + col != before) Audio.Play(Sfx.MenuMove, 0.6f);

            if (nav.back || Ui.Clicked(kClose))  // shortcut: no « Paramètres enregistrés » toast, there is no toast yet
            {
                Settings.Save();
                Audio.Play(Sfx.MenuBack);
                return true;
            }
            return false;
        }

        void UpdateRows(Controls.MenuNav nav)
        {
            var rows = kRows[tab];
            if (nav.up) row = (row + rows.Length - 1) % rows.Length;
            if (nav.down) row = (row + 1) % rows.Length;
            if (nav.left || nav.right) Change(row, nav.left ? -1 : 1);
            if (nav.confirm) Change(row, 1);

            // The mouse: the row under it is chosen; its widget clicked or dragged
            bool down = Mouse.current is { } m && m.leftButton.isPressed;
            if (!down && dragSlider >= 0)
            {
                dragSlider = -1;
                Settings.Save();
            }
            for (int r = 0; r < rows.Length; ++r)
            {
                var d = rows[r];
                int key = tab * 10 + r;
                float cy = RowCy(r);
                if (Ui.Hovered(RowRect(r)) && Ui.MouseMoved && dragSlider < 0) row = r;
                switch (d.kind)
                {
                    case Kind.Slider:
                    {
                        var tr = SliderTrack(cy);
                        if (Ui.MousePressed && Ui.Hovered(new Rect(tr.x - 6, cy - 12, tr.width + 12, 24))) dragSlider = r;
                        if (dragSlider == r)
                        {
                            int v = (int)MathF.Round(Math.Clamp((Ui.MousePos.x - tr.x) / tr.width, 0.0f, 1.0f) * 100.0f);
                            if (v != SliderOf(key))
                            {
                                SetSlider(key, v);
                                Settings.Current.Apply();
                            }
                            row = r;
                        }
                        else if (Ui.Clicked(SliderPrev(cy)) || Ui.Clicked(SliderNext(cy)))
                        {
                            row = r;
                            Change(r, Ui.Clicked(SliderPrev(cy)) ? -1 : 1);
                        }
                        break;
                    }
                    case Kind.Toggle:
                        for (int k = 0; k < d.opts.Length; ++k)
                            if (Ui.Clicked(TogSeg(d.opts, cy, k)))
                            {
                                row = r;
                                if (k != ChoiceOf(key)) Change(r, k - ChoiceOf(key));
                            }
                        break;
                    case Kind.Select:
                    {
                        string v = SelText(key, d.opts);
                        if (Ui.Clicked(SelPrev(v, cy)) || Ui.Clicked(SelNext(v, cy)))
                        {
                            row = r;
                            Change(r, Ui.Clicked(SelPrev(v, cy)) ? -1 : 1);
                        }
                        break;
                    }
                    case Kind.Number:
                        if (Ui.Clicked(NumPrev(cy)) || Ui.Clicked(NumNext(cy)))
                        {
                            row = r;
                            Change(r, Ui.Clicked(NumPrev(cy)) ? -1 : 1);
                        }
                        break;
                    case Kind.Button:
                        if (Ui.Clicked(BtnRect(d.opts[0], cy - 17)))
                        {
                            row = r;
                            Change(r, 1);
                        }
                        break;
                }
            }
        }

        // ---- Commandes: row 0 the devices; a keyboard's 12 actions on rows 1-6, a pad's 8 (Saut to Arme) on rows 2-5 under its
        // style; the reset last ----
        int Dev => device < 0 ? (Controls.PadPrompts() ? 2 : 0) : device;
        int Rows => Dev < 2 ? 8 : 7;
        int First => Dev < 2 ? 1 : 2;
        int ActionAt(int r, int c) => (Dev < 2 ? 0 : 4) + (r - First) * 2 + c;
        Rect Cell(int r, int c) => new Rect(kX + c * 364, (Dev < 2 ? 196 : 240) + (r - First) * 44, 328, 44);
        static Rect DevChip(int i) => new Rect(kX + i * (676.0f / 3.0f + 8.0f), 118, 676.0f / 3.0f, 46);

        void UpdateControls(Controls.MenuNav nav)
        {
            var s = Settings.Current;
            int n = Rows;
            row = Math.Min(row, n - 1);
            if (nav.up) row = (row + n - 1) % n;
            if (nav.down) row = (row + 1) % n;
            bool grid = row >= First && row < n - 1;
            int step = nav.left ? -1 : nav.right || nav.confirm ? 1 : 0;
            if (step != 0)
            {
                if (row == 0) device = Wrap(Dev + step, 3);
                else if (row == 1 && Dev == 2) SetStyle(Wrap(s.padStyle + step, kStyles.Length));
                else if (grid) { if (nav.confirm) listen = ActionAt(row, col); else col ^= 1; }
                else if (nav.confirm) Reset();
            }
            for (int i = 0; i < 3; ++i)
                if (Ui.Clicked(DevChip(i))) (device, row) = (i, 0);
            n = Rows;
            for (int r = First; r < n - 1; ++r)
                for (int c = 0; c < 2; ++c)
                {
                    if (Ui.Hovered(Cell(r, c)) && Ui.MouseMoved) (row, col) = (r, c);
                    if (Ui.Clicked(Cell(r, c))) (row, col, listen) = (r, c, ActionAt(r, c));
                }
            if (Dev == 2)
                for (int k = 0; k < kStyles.Length; ++k)
                    if (Ui.Clicked(TogSeg(kStyles, 197, k)))
                    {
                        row = 1;
                        SetStyle(k);
                    }
            if (Ui.Clicked(BtnRect(kReset, 600)))
            {
                row = n - 1;
                Reset();
            }
        }
        void SetStyle(int k)
        {
            Settings.Current.padStyle = k;
            Settings.Save();
            Audio.Play(Sfx.MenuMove, 0.8f);
        }
        void Reset()
        {
            if (Dev < 2) Settings.Current.ResetKeys(Dev);
            else Settings.Current.ResetPad();
            Settings.Save();
            Audio.Play(Sfx.MenuSelect);
        }

        // The key or button pressed goes to the waiting action; one already taken (on either keyboard, or on the pad) gets the old one.
        void Listen()
        {
            var s = Settings.Current;
            var kb = Keyboard.current;
            int dev = Dev;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (dev == 2 && Controls.PadAnyPressed(Controls.PadButton.Start)))
            {
                listen = -1;
                Audio.Play(Sfx.MenuBack);
                return;
            }
            if (dev < 2)
            {
                if (kb == null) return;
                foreach (var k in kb.allKeys)
                {
                    if (!k.wasPressedThisFrame || k.keyCode is Key.F1 or Key.F11 or Key.Enter or Key.NumpadEnter) continue;  // they keep their own use
                    Key old = s.keys[dev][listen];
                    for (int d = 0; d < 2; ++d)
                        for (int a = 0; a < s.keys[d].Length; ++a)
                            if (s.keys[d][a] == k.keyCode) s.keys[d][a] = old;
                    s.keys[dev][listen] = k.keyCode;
                    Bound();
                    return;
                }
            }
            else
                for (var b = Controls.PadButton.A; b <= Controls.PadButton.Back; ++b)
                {
                    if (!Controls.PadAnyPressed(b)) continue;
                    var old = s.pad[listen, 0];
                    for (int a = 0; a < s.pad.GetLength(0); ++a)
                        for (int sl = 0; sl < 2; ++sl)
                            if (s.pad[a, sl] == b) s.pad[a, sl] = old;
                    s.pad[listen, 0] = b;
                    Bound();
                    return;
                }
        }
        void Bound()
        {
            listen = -1;
            Settings.Save();
            Audio.Play(Sfx.MenuSelect);
        }

        // ---- Drawing ----
        static void Hair(Rect r, float a) => Rl.DrawRectangleLinesEx(r.x, r.y, r.width, r.height, 1.0f, Rl.WithAlpha(kRim, 0.2f * a));
        static void Skewed(Rect r, Color32 c)  // leaning like the blade (CSS skewX(-12deg) around its centre)
        {
            float k = r.height * 0.5f * Ui.kLean;
            Rl.Quad(new Vector2(r.x + k, r.y), new Vector2(r.xMax + k, r.y), new Vector2(r.xMax - k, r.yMax), new Vector2(r.x - k, r.yMax), c);
        }
        static void Chevron(Rect r, int dir, float size, float a) =>
            Ui.DrawIcon(dir < 0 ? Icon.ChevronL : Icon.ChevronR, r.center, size, Rl.WithAlpha(Ui.Hovered(r) ? Ui.kSilver : Ui.kMist, a), 2.0f);
        static void Toggle(string[] opts, int chosen, float cy, float a)
        {
            float w = TogWidth(opts);
            Hair(new Rect(kR - w, cy - 17, w, 34), a);
            for (int k = 0; k < opts.Length; ++k)
            {
                var g = TogSeg(opts, cy, k);
                bool on = k == chosen;
                if (on) Rl.DrawRectangleRec(g.x, g.y, g.width, g.height, Rl.WithAlpha(Ui.kSilver, a));
                Color32 ink = on ? Ui.kNight : Ui.Hovered(g) ? Ui.kSilver : Ui.kMist;
                Ui.Caps(opts[k], g.x + (g.width - Ui.CapsWidth(opts[k], 10, 0.1f) - 1.0f) * 0.5f, cy, 10, 0.1f, Rl.WithAlpha(ink, a));
            }
        }
        static void Ring(Rect r) => Rl.DrawRectangleLinesEx(r.x - 3, r.y - 3, r.width + 6, r.height + 6, 2.0f, Ui.kBlue);  // the focus, as on « Règles »
        static void Button(Rect b, string label, float a)
        {
            if (Ui.Hovered(b)) Rl.DrawRectangleRec(b.x, b.y, b.width, b.height, Rl.WithAlpha(Ui.kSilver, 0.08f * a));
            Hair(b, a);
            Ui.Caps(label, b.x + 17, b.y + b.height * 0.5f, 10, 0.12f, Rl.WithAlpha(Ui.kSilver, a));
        }

        public void Draw()
        {
            var s = Settings.Current;
            float sec = frames / 60.0f, ct = (frames - tabAt) / 60.0f;  // the tab's own time: its rows come in again when it changes
            float InL(float delay) => Ui.Seg(sec, delay, delay + 0.34f);  // .ps-left
            float InR(float delay) => Ui.Seg(ct, delay, delay + 0.34f);   // .ps-in
            Rl.DrawRectangleRec(0, 0, Rl.kScreenW, Rl.kScreenH, Ui.kNight);

            // The drawer: the night raised, cut at the 12° blade, sliding in
            float ddx = 620.0f * (1.0f - Ui.Seg(sec, 0.0f, 0.45f));
            Ui.Lean(500 + ddx, 1500 + ddx, Ui.kNightUp);
            Ui.Lean(496 + ddx, 500 + ddx, Ui.kSilver);

            // Left: the brand and the tabs, as on the main menu
            float a = InL(0.0f);
            Ui.Caps("CLASH HORIZON", 58 - 48.0f * (1.0f - a), 45.9f, 11, 0.3f, Rl.WithAlpha(Ui.kMist, a));
            a = InL(0.05f);
            Ui.Caps("PARAMÈTRES", 58 - 48.0f * (1.0f - a), 65.9f, 11, 0.3f, Rl.WithAlpha(Ui.kBlue, a));
            float mk = Ui.Seg(ct, 0.0f, 0.25f);  // the cyan mark slides to the chosen tab
            Skewed(new Rect(24, 154.0f + 62.0f * (tabFrom + (tab - tabFrom) * mk), 9, 66), Rl.WithAlpha(Ui.kBlue, InL(0.04f * tab)));
            for (int i = 0; i < kTabs.Length; ++i)
            {
                a = InL(0.04f * i);
                float dx = -48.0f * (1.0f - a);
                var b = TabBox(i);
                bool on = i == tab;
                if (on)  // it lands a little big, then settles
                {
                    float u = MathF.Min(ct, sec) / 0.45f, k = u < 0.35f ? Ui.Seg(u, 0.0f, 0.35f) : 1.0f;
                    string name = kTabs[i];
                    Ui.Scaled(1.1f - 0.1f * k, b.nameX + dx, b.top + 0.8f * b.h,
                              () => Ui.Big(name, b.nameX + dx, b.top, 76, Ui.Face.Cond, Rl.WithAlpha(kWhite, k * a), 0.84f, 0, 0, default));
                }
                else
                    Ui.BigHollow(kTabs[i], b.nameX + dx, b.top, 46, Ui.Face.Cond, 1.3f, Rl.WithAlpha(Ui.Hovered(TabRect(i)) ? Ui.kSilver : Ui.kMist, a));
            }
            {  // the keys of this screen, two by two: Onglet | Choisir, Changer | Retour
                a = InL(0.3f);
                float dx = -48.0f * (1.0f - a);
                var kb = Keyboard.current;
                string q = kb != null ? kb.qKey.displayName.ToUpperInvariant() : "Q", e = kb != null ? kb.eKey.displayName.ToUpperInvariant() : "E";
                // shortcut: the arrows show their keys even with a pad, PadButton has no d-pad glyph yet
                var cells = new (string k1, string k2, Controls.PadButton b1, Controls.PadButton b2, string label)[]
                {
                    (q, e, Controls.PadButton.LB, Controls.PadButton.RB, "Onglet"), ("↑ ↓", null, Controls.PadButton.None, Controls.PadButton.None, "Choisir"),
                    ("← →", null, Controls.PadButton.None, Controls.PadButton.None, "Changer"), ("ÉCHAP", null, Controls.PadButton.B, Controls.PadButton.None, "Retour"),
                };
                float CellW(int i)
                {
                    var c = cells[i];
                    return Ui.PKeyWidth(c.k1, c.b1, 24) + (c.k2 != null ? 8.0f + Ui.PKeyWidth(c.k2, c.b2, 24) : 0.0f) + 8.0f + TextWidth(c.label, 12, B);
                }
                float col2 = 58 + MathF.Max(CellW(0), CellW(2)) + 22.0f;
                for (int i = 0; i < 4; ++i)
                {
                    var c = cells[i];
                    float x = (i % 2 == 1 ? col2 : 58.0f) + dx, cy = 622 + 12 + i / 2 * 34.0f;
                    x += Ui.PKey(c.k1, c.b1, x, cy - 12, 24, false, a) + 8.0f;
                    if (c.k2 != null) x += Ui.PKey(c.k2, c.b2, x, cy - 12, 24, false, a) + 8.0f;
                    DrawText(c.label, x, CapsY(cy, 12, B), 12, Rl.WithAlpha(Ui.kMist, a), B);
                }
            }

            // The drawer's head: the tab's name, what it holds, the way back
            a = InR(0.12f);
            Ui.Caps(kTabs[tab], kX + 40.0f * (1.0f - a), 49.9f, 11, 0.3f, Rl.WithAlpha(Ui.kBlue, a));
            a = InR(0.16f);
            DrawText(kTabSub[tab], kX + 40.0f * (1.0f - a), 64, 16, Rl.WithAlpha(Ui.kSilver, a), B);
            if (Ui.Hovered(kClose)) Rl.DrawRectangleRec(kClose.x, kClose.y, kClose.width, kClose.height, Rl.WithAlpha(Ui.kSilver, 0.1f));
            Hair(kClose, 1.0f);
            Ui.DrawIcon(Icon.Close, kClose.center, 18, Ui.kSilver, 1.8f);

            float a0 = InR(0.18f);
            if (tab == 4)
            {
                Rl.PushMatrix(Matrix4x4.Translate(new Vector3(40.0f * (1.0f - a0), 0, 0)));
                DrawControls(a0);
                Rl.PopMatrix();
                return;
            }

            // The rows, as in « Règles & mode »
            var rows = kRows[tab];
            Rl.PushMatrix(Matrix4x4.Translate(new Vector3(40.0f * (1.0f - a0), 0, 0)));
            for (int r = 0; r < rows.Length; ++r)
            {
                var d = rows[r];
                int key = tab * 10 + r;
                var rr = RowRect(r);
                float cy = RowCy(r);
                bool on = r == row;
                a = a0;
                if (on)
                {
                    Rl.DrawRectangleRec(kX - 12, rr.y, rr.width + 24, rr.height - 1, Rl.WithAlpha(Ui.kSilver, 0.045f * a0));
                    Skewed(new Rect(kX - 26, rr.y + 9, 6, 34), Rl.WithAlpha(Ui.kBlue, a0));
                }
                Rl.DrawRectangleRec(rr.x, rr.yMax - 1, rr.width, 1, Rl.WithAlpha(kRim, 0.12f * a0));
                Ui.Big(d.title.ToUpperInvariant(), rr.x, rr.y + 6.65f, 24, Ui.Face.Cond, Rl.WithAlpha(on ? kWhite : Ui.kMist, a), 0.84f, 0.04f, 0, default);
                DrawText(d.sub, rr.x, rr.y + 30.81f, 12, Rl.WithAlpha(on ? Ui.kMist : Ui.kDim, a), B);
                switch (d.kind)
                {
                    case Kind.Slider:  // < the track, its cyan fill and its silver head > the value
                    {
                        int v = SliderOf(key);
                        Chevron(SliderPrev(cy), -1, 16, a);
                        Chevron(SliderNext(cy), 1, 16, a);
                        var tr = SliderTrack(cy);
                        Rl.DrawRectangleRec(tr.x, tr.y, tr.width, tr.height, Rl.WithAlpha(kRim, 0.16f * a));
                        Rl.DrawRectangleRec(tr.x, tr.y, tr.width * v / 100.0f, tr.height, Rl.WithAlpha(Ui.kBlue, a));
                        Skewed(new Rect(tr.x + tr.width * v / 100.0f - 2, tr.y - 7, 4, 17), Rl.WithAlpha(Ui.kSilver, a));
                        string txt = v.ToString();
                        Ui.Exo(txt, kR - Ui.ExoWidth(txt, 26), cy + 10.37f, 26, Rl.WithAlpha(Ui.kSilver, a));
                        break;
                    }
                    case Kind.Toggle: Toggle(d.opts, ChoiceOf(key), cy, a); break;
                    case Kind.Select:
                    {
                        string v = SelText(key, d.opts);
                        var sb = SelBox(v, cy);
                        Hair(sb, a);
                        Chevron(SelPrev(v, cy), -1, 14, a);
                        Chevron(SelNext(v, cy), 1, 14, a);
                        Ui.Caps(v, sb.x + (sb.width - Ui.CapsWidth(v, 10, 0.12f) - 1.2f) * 0.5f, cy, 10, 0.12f, Rl.WithAlpha(Ui.kSilver, a));
                        break;
                    }
                    case Kind.Number:
                    {
                        Chevron(NumPrev(cy), -1, 16, a);
                        Chevron(NumNext(cy), 1, 16, a);
                        string txt = (key == 30 ? s.stocks : s.cpuLevel).ToString();
                        Ui.Exo(txt, kR - 60 - Ui.ExoWidth(txt, 26) * 0.5f, cy + 10.37f, 26, Rl.WithAlpha(Ui.kSilver, a));
                        break;
                    }
                    case Kind.Button:
                        Button(BtnRect(d.opts[0], cy - 17), key == 3 && frames - soundTestAt < 96 ? "LECTURE…" : d.opts[0], a);
                        break;
                }
            }
            Rl.PopMatrix();

            // The help of the chosen row (and, for the display, what the fight is rendered at)
            a = InR(0.24f);
            float hx = kX + 40.0f * (1.0f - a);
            var h = rows[Math.Clamp(row, 0, rows.Length - 1)];
            Rl.DrawRectangleRec(hx, 560, kR - kX, 1, Rl.WithAlpha(kRim, 0.2f * a));
            Ui.Big(h.title.ToUpperInvariant(), hx, 577, 22, Ui.Face.Cond, Rl.WithAlpha(Ui.kSilver, a), 0.84f, 0.04f, 0, default);
            if (tab == 2)  // RENDU 1280 × 720 → ÉCRAN 1920 × 1080 (the fight's pixels), right-aligned on the title's baseline
            {
                float bs = 577 + 0.754f * 22;
                var (rw, rh) = Rl.WorldSize(s.WorldScale);
                string render = $"{rw} × {rh}", screen = ResolutionText, to = Screen.fullScreen ? "→ ÉCRAN" : "→ FENÊTRE";
                float x = kR + 40.0f * (1.0f - a) - Ui.ExoWidth(screen, 17);
                Ui.Exo(screen, x, bs, 17, Rl.WithAlpha(Ui.kSilver, a));
                x -= 8 + Ui.CapsWidth(to, 10, 0.24f) + 2.4f;
                Ui.Caps(to, x, bs - 3.43f, 10, 0.24f, Rl.WithAlpha(Ui.kMist, a));
                x -= 8 + Ui.ExoWidth(render, 17);
                Ui.Exo(render, x, bs, 17, Rl.WithAlpha(Ui.kSilver, a));
                x -= 8 + Ui.CapsWidth("RENDU", 10, 0.24f) + 2.4f;
                Ui.Caps("RENDU", x, bs - 3.43f, 10, 0.24f, Rl.WithAlpha(Ui.kBlue, a));
            }
            float y = 605.0f;
            foreach (string line in MatchScreen.Wrap(h.help, 680, 14, B))
            {
                DrawText(line, hx, y + 1.68f, 14, Rl.WithAlpha(Ui.kMist, a), B);
                y += 20.3f;
            }
        }

        // Commandes: the device first, then only its keys, then the reset (or the key being waited for)
        void DrawControls(float a)
        {
            var s = Settings.Current;
            int dev = Dev, n = Rows;
            for (int i = 0; i < 3; ++i)
            {
                var r = DevChip(i);
                bool on = i == dev;
                if (on) Rl.DrawRectangleRec(r.x, r.y, r.width, r.height, Rl.WithAlpha(Ui.kSilver, a));
                else Hair(r, a);
                Color32 ink = on ? Ui.kNight : Ui.Hovered(r) ? Ui.kSilver : Ui.kMist;
                Ui.Caps(kDevices[i], r.x + (r.width - Ui.CapsWidth(kDevices[i], 11, 0.12f) - 1.32f) * 0.5f, r.y + 23, 11, 0.12f, Rl.WithAlpha(ink, a));
                if (on && row == 0 && listen < 0) Ring(r);
            }
            var fam = Controls.PromptFamily();
            if (dev == 2)  // the pad: detected or forced, and the style of its buttons
            {
                bool any = Gamepad.all.Count > 0;
                string tag = s.padStyle > 0 ? "AFFICHAGE FORCÉ" : any ? "DÉTECTÉE" : "AUCUNE MANETTE";
                string name = s.padStyle > 0 ? kForced[s.padStyle - 1] : any ? Gamepad.all[0].displayName : "Branche-la : le jeu la reconnaît";
                Ui.Caps(tag, kX, 197, 10, 0.24f, Rl.WithAlpha(any || s.padStyle > 0 ? Ui.kBlue : Ui.kMist, a));
                DrawText(name, kX + Ui.CapsWidth(tag, 10, 0.24f) + 2.4f + 10, CapsY(197, 14, B), 14, Rl.WithAlpha(Ui.kSilver, a), B);
                Toggle(kStyles, s.padStyle, 197, a);
                if (row == 1 && listen < 0) Ring(new Rect(kR - TogWidth(kStyles), 180, TogWidth(kStyles), 34));
            }
            for (int r = First; r < n - 1; ++r)  // each action with its key or button, on two columns
                for (int c = 0; c < 2; ++c)
                {
                    int act = ActionAt(r, c);
                    var k = Cell(r, c);
                    bool on = (row == r && col == c && listen < 0) || listen == act;
                    if (on) Rl.DrawRectangleRec(k.x, k.y, k.width, k.height, Rl.WithAlpha(kRim, 0.045f * a));
                    Rl.DrawRectangleRec(k.x, k.yMax - 1, k.width, 1, on ? Rl.WithAlpha(Ui.kBlue, a) : Rl.WithAlpha(kRim, 0.12f * a));
                    float cy = k.y + 22;
                    DrawText(kActions[act], k.x, CapsY(cy, 15, B), 15, Rl.WithAlpha(on ? kWhite : Ui.kMist, a), B);
                    var b = dev == 2 && listen != act ? s.pad[act, 0] : Controls.PadButton.None;
                    if (b != Controls.PadButton.None) Ui.PadGlyph(b, k.xMax - Ui.PadGlyphWidth(b, 30, fam), cy - 15, 30, fam);
                    else
                    {
                        string key = listen == act ? "…" : dev < 2 ? Controls.KeyName(s.keys[dev][act]).ToUpperInvariant() : "—";
                        Ui.PKey(key, Controls.PadButton.None, k.xMax - Ui.PKeyWidth(key, Controls.PadButton.None, 30), cy - 15, 30, false, a);
                    }
                }
            if (dev < 2)
            {
                string note = "Attaque + Spéciale = smash · Bas, Bas-avant, Avant + Attaque = smash avant chargé · Bas, Haut + Attaque = smash haut chargé.";
                if (dev == 1) note += " Le pavé numérique marche aussi (0 à 7).";
                float y = 476;
                foreach (string line in MatchScreen.Wrap(note, kR - kX, 13, B))
                {
                    DrawText(line, kX, y, 13, Rl.WithAlpha(Ui.kDim, a), B);
                    y += 19.0f;
                }
            }

            if (listen >= 0)  // the silver banner: the action, and what to press
            {
                const float x0 = kX, y0 = 596;
                Rl.Quad(new Vector2(x0 + 10, y0), new Vector2(kR, y0), new Vector2(kR - 10, y0 + 44), new Vector2(x0, y0 + 44), Ui.kSilver);
                float x = x0 + 22;
                x += Ui.Caps(kActions[listen].ToUpperInvariant(), x, y0 + 22, 11, 0.2f, Ui.kNight) + 12;
                string msg = dev == 2 ? "Appuie sur un bouton de la manette · START annule · déjà pris : les deux actions s'échangent"
                                      : "Appuie sur une touche du clavier · ÉCHAP annule · déjà prise : les deux actions s'échangent";
                var lines = MatchScreen.Wrap(msg, kR - 22 - x, 13, B);
                float ty = y0 + 22 - lines.Count * 15.74f * 0.5f;
                foreach (string line in lines)
                {
                    DrawText(line, x, ty, 13, Ui.kNight, B);
                    ty += 15.74f;
                }
                return;
            }
            var rb = BtnRect(kReset, 600);
            Button(rb, kReset, a);
            if (row == n - 1) Ring(rb);
            // shortcut: no hints of what a pad button can do, the old game lists them under the chosen one; add them with the pad drawing
            DrawText(dev == 2 ? "Choisis une action, puis appuie sur son nouveau bouton." : "Choisis une action, puis appuie sur sa nouvelle touche.",
                     kX, CapsY(617, 13, B), 13, Rl.WithAlpha(Ui.kMist, a), B);
        }
    }
}
