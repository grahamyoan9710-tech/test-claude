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
    public sealed class SettingsScreen
    {
        enum Kind { Slider, Toggle, Select, Number, Button }
        static readonly Color32 kRim = new Color32(214, 226, 255, 255), kWhite = new Color32(255, 255, 255, 255);
        const float kX = 548, kR = 1240, kRowsY = 118, kRowH = 53;  // the drawer's column; a row is 52 and its hairline (8 fit above the help)
        const FontKind B = FontKind.Body;

        static readonly string[] kTabs = { "AUDIO", "AFFICHAGE", "GRAPHISMES", "JEU", "COMMANDES" };
        static readonly string[] kTabSub =
        {
            "Le volume de tout le jeu, de la musique et des effets.",
            "L'écran, la résolution et ce qui s'affiche pendant les combats.",
            "La qualité de l'image : les effets, la mise à l'échelle, l'anticrénelage.",
            "Les règles par défaut des prochains combats.",
            "Prends des touches prêtes, ou crée les tiennes et donne-leur ton nom.",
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
                ("Tout réinitialiser", "Paramètres", Kind.Button, "Remet tous les paramètres par défaut. Les touches enregistrées par chacun restent.", new[] { "RÉINITIALISER" }),
            },
            Array.Empty<(string, string, Kind, string, string[])>(),  // COMMANDES has its own rows
        };
        static readonly string[] kActions = { "Gauche", "Droite", "Haut", "Bas", "Saut", "Attaque", "Spéciale", "Bouclier", "Saisie", "Attaque smash", "Ultime", "Arme" };
        static readonly string[] kStyles = { "AUTO", "XBOX", "PS4", "PS5" },
            kForced = { "Manette Xbox", "DualShock 4 · PS4", "DualSense · PS5" };

        int tab, tabFrom, tabAt, row, col, frames, dragSlider = -1, soundTestAt = -1000;
        readonly SlotSetup[] slots;  // who plays with what
        readonly bool join;  // START on a new pad adds a player (not during a fight)
        // Commandes: the list of presets (open -1: sel is its cell), one opened (its part: 0 the pad, 1 and 2 the keyboards), or a name being typed
        int open = -1, sel, part, btn, me;  // btn: the button of the last row; me: the player who pressed last
        bool sure;  // SUPPRIMER pressed once
        string typed;  // the name being typed, null: none; it names a copy of copyOf, or renames the opened preset (-1)
        int copyOf, padR, padC;  // the letters' cursor
        bool taken;  // that name is empty or someone's
        int listen = -1, listenSlot, listenPad = -1, padFocus = -1;  // the action waiting for its key; the pad: its slot (0, 1), the pad that answers (-1 any), the label chosen (PadLabel.id)
        public bool Typing => typed != null;

        public SettingsScreen(SlotSetup[] slots, bool join, int tab = 0)
        {
            (this.slots, this.join) = (slots, join);
            this.tab = tabFrom = Math.Clamp(tab, 0, kTabs.Length - 1);
        }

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
                    else
                    {
                        var old = Settings.Current;
                        Settings.Current = new Settings();
                        Settings.Current.mine.AddRange(old.mine);  // they are people's own
                        Array.Copy(old.choice, Settings.Current.choice, old.choice.Length);
                    }  // shortcut: no « Paramètres par défaut rétablis » toast, there is no toast yet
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
        internal static Rect RowRect(int r) => new Rect(kX, kRowsY + r * kRowH, kR - kX, kRowH);
        internal static float RowCy(int r) => kRowsY + r * kRowH + 26.0f;

        static float SegWidth(string s) => MathF.Max(64.0f, Ui.CapsWidth(s, 10, 0.1f) + 1.0f + 24.0f);
        static float TogWidth(string[] opts)
        {
            float w = 2.0f;
            foreach (string o in opts) w += SegWidth(o);
            return w;
        }
        internal static Rect TogSeg(string[] opts, float cy, int k)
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
        internal static Rect SelPrev(string text, float cy) => new Rect(SelBox(text, cy).x + 1, cy - 16, 32, 32);
        internal static Rect SelNext(string text, float cy) => new Rect(SelBox(text, cy).xMax - 33, cy - 16, 32, 32);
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
            if (Typing)
            {
                UpdateName(nav);
                return false;
            }
            (int, int, int, int, int, int, int, int) Where() => (tab, open, sel, part, row, col, btn, padFocus);
            var before = Where();
            void Open(int t)
            {
                if (t == tab) return;
                (tabFrom, tab, tabAt, row, open) = (tab, t, frames, 0, -1);
            }
            var kb = Keyboard.current;  // Q and E where they lie (A and E on AZERTY: the keys around Up)
            if ((kb != null && kb.qKey.wasPressedThisFrame) || Controls.PadAnyPressed(Controls.PadButton.LB)) Open((tab + kTabs.Length - 1) % kTabs.Length);
            if ((kb != null && kb.eKey.wasPressedThisFrame) || Controls.PadAnyPressed(Controls.PadButton.RB)) Open((tab + 1) % kTabs.Length);
            for (int i = 0; i < kTabs.Length; ++i)
                if (Ui.Clicked(TabRect(i))) Open(i);

            if (tab == 4) UpdateControls(nav);
            else UpdateRows(nav);
            if (Where() != before) Audio.Play(Sfx.MenuMove, 0.6f);
            if (nav.back && open >= 0 && listen < 0 && !Typing)  // back to the list
            {
                open = -1;
                Audio.Play(Sfx.MenuBack);
                return false;
            }

            if (nav.back && !Typing || Ui.Clicked(kClose))  // shortcut: no « Paramètres enregistrés » toast, there is no toast yet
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

        // ---- Commandes, the list: the three ready-made presets, then people's own two by two, the last cell creates one ----
        const int kReadyN = 3;
        static readonly string[] kReadySub = { "Les touches du jeu", "Saut en bas · smash en haut", "Smash et bouclier dessus" };
        static bool Full => Settings.Current.mine.Count >= Settings.kMaxMine;
        static int Cells => Settings.Current.PresetCount + (Full ? 0 : 1);
        static Rect ListCell(int i) => i < kReadyN ? new Rect(kX + i * 236.0f, 146, 220, 92) : new Rect(kX + (i - kReadyN) % 2 * 354.0f, 292 + (i - kReadyN) / 2 * 70.0f, 338, 60);
        int Owner(int dev) => Array.FindIndex(slots, s => s.type == 1 && s.device == dev);

        void UpdateControls(Controls.MenuNav nav)
        {
            int took = CharSelectScreen.Claim(slots, join, false);
            if (took >= 0) (me, nav.confirm) = (took, false);  // that press takes the device, no more
            else if (nav.device >= 0) me = Math.Max(0, Owner(nav.device));
            if (open < 0) UpdateList(nav);
            else UpdatePreset(nav);
        }
        void UpdateList(Controls.MenuNav nav)
        {
            int n = Cells;
            if (nav.left && (sel < kReadyN ? sel > 0 : (sel - kReadyN) % 2 == 1)) --sel;
            if (nav.right && (sel < kReadyN ? sel < kReadyN - 1 : (sel - kReadyN) % 2 == 0 && sel + 1 < n)) ++sel;
            if (nav.up && sel >= kReadyN) sel = sel - 2 >= kReadyN ? sel - 2 : sel == kReadyN ? 0 : 2;
            else if (nav.down) sel = sel < kReadyN ? Math.Min(sel == 2 ? 4 : 3, n - 1) : sel + 2 < n ? sel + 2 : (sel - kReadyN) / 2 < (n - 1 - kReadyN) / 2 ? n - 1 : sel;
            bool go = nav.confirm;
            for (int i = 0; i < n; ++i)
            {
                if (Ui.Hovered(ListCell(i)) && Ui.MouseMoved) sel = i;
                if (Ui.Clicked(ListCell(i))) (sel, go) = (i, true);
            }
            if (!go) return;
            if (sel < Settings.Current.PresetCount) Open(sel);
            else StartName(0);
        }
        void Open(int i)
        {
            (open, sel, btn, sure, padFocus) = (i, i, 0, false, -1);
            int d = slots[me].type == 1 ? slots[me].device : 0;
            part = d >= Controls.kPad1 ? 0 : 1 + d;
            row = Rows - 1;
        }

        // ---- A name: letters picked with the pad or the arrows, or typed on the keyboard ----
        static readonly string[] kLetters = { "ABCDEFGHIJ", "KLMNOPQRST", "UVWXYZ0123", "456789-_.!" };
        static readonly string[] kNameKeys = { "ESPACE", "EFFACER", "VALIDER" };
        static Rect LetterRect(int r, int c) => new Rect(kX + c * 69.8f, 262 + r * 58.0f, 63.8f, 50);
        static Rect NameKeyRect(int k) => new Rect(kX + k * 233.0f, 498, 226, 50);
        static int NameKeyAt(int c) => c < 4 ? 0 : c < 7 ? 1 : 2;
        void StartName(int from)  // from: the preset to copy, -1 renames the opened one
        {
            if (from >= 0 && Full)
            {
                Audio.Play(Sfx.MenuBack);
                return;
            }
            (typed, copyOf, padR, padC, taken, sure) = (from < 0 ? Settings.Current.PresetAt(open).name : "", from, 0, 0, false, false);
            Audio.Play(Sfx.MenuSelect);
        }
        void UpdateName(Controls.MenuNav nav)
        {
            var kb = Keyboard.current;
            string was = typed;
            void Put(string s) => typed = KeyPreset.Clean(typed + s);
            void Erase() => typed = typed.Length > 0 ? typed.Substring(0, typed.Length - 1) : typed;
            void Press(int k)
            {
                if (k == 0) Put(" ");
                else if (k == 1) Erase();
                else EndName();
            }
            if (nav.back || Ui.Clicked(kClose))
            {
                typed = null;
                Audio.Play(Sfx.MenuBack);
                return;
            }
            Put(Controls.TakeTyped());
            if (kb != null && kb.spaceKey.wasPressedThisFrame) Put(" ");
            if (kb != null && kb.backspaceKey.wasPressedThisFrame || Controls.PadAnyPressed(Controls.PadButton.X)) Erase();
            if (nav.up || nav.down) padR = Wrap(padR + (nav.up ? -1 : 1), 5);
            if (nav.left || nav.right)
            {
                int dx = nav.left ? -1 : 1;
                padC = padR < 4 ? Wrap(padC + dx, 10) : new[] { 1, 5, 8 }[Wrap(NameKeyAt(padC) + dx, 3)];
            }
            if (nav.up || nav.down || nav.left || nav.right) Audio.Play(Sfx.MenuMove, 0.6f);
            if (nav.start) EndName();
            else if (nav.confirm && padR == 4) Press(NameKeyAt(padC));
            else if (nav.confirm) Put(kLetters[padR][padC].ToString());
            for (int r = 0; r < 4 && Typing; ++r)
                for (int c = 0; c < 10; ++c)
                    if (Ui.Clicked(LetterRect(r, c)))
                    {
                        (padR, padC) = (r, c);
                        Put(kLetters[r][c].ToString());
                    }
            for (int k = 0; k < 3 && Typing; ++k)
                if (Ui.Clicked(NameKeyRect(k))) Press(k);
            if (!Typing || typed == was) return;
            taken = false;
            Audio.Play(Sfx.MenuMove, 0.8f);
        }
        void EndName()
        {
            var s = Settings.Current;
            string name = typed.Trim();
            taken = name == "";
            for (int i = 0; i < s.PresetCount; ++i) taken |= s.PresetAt(i).name == name && !(copyOf < 0 && i == open);
            if (taken)
            {
                Audio.Play(Sfx.MenuBack);
                return;
            }
            typed = null;
            if (copyOf < 0) s.PresetAt(open).name = name;
            else
            {
                Open(s.choice[me] = s.AddPreset(name, s.PresetAt(copyOf)));  // whoever makes it plays with it
                row = Math.Min(2, Rows - 1);  // ready to change its buttons
            }
            Settings.Save();
            Audio.Play(Sfx.MenuSelect);
        }

        // ---- One preset: row 0 its parts (the pad, keyboard 1, keyboard 2); a keyboard's 12 actions on rows 1-6; the pad's style on
        // row 1, its labels on row 2; what to do with it last ----
        static readonly string[] kParts = { "MANETTE", "CLAVIER", "CLAVIER 2" }, kPartSub = { "Toutes les manettes", "Côté gauche", "Côté droit, à deux dessus" };
        KeyPreset Cur => Settings.Current.PresetAt(open);
        bool Fixed => open < kReadyN;
        bool IsPad => part == 0;
        int Kb => part - 1;
        int Dev => Controls.DeviceAvailable(Controls.LastPadDevice) ? Controls.LastPadDevice : -1;  // the pad drawn: the last used
        Controls.PadButton[,] PadKeys => Cur.pad;
        int Rows => IsPad ? 4 : 8;
        static int ActionAt(int r, int c) => (r - 1) * 2 + c;
        static Rect Cell(int r, int c) => new Rect(kX + c * 364, 196 + (r - 1) * 44, 328, 44);
        static Rect PartRect(int i) => new Rect(kX + i * 236.0f, 118, 220, 46);
        string[] Buttons => Fixed ? new[] { Mine ? "TU LES UTILISES" : "UTILISER", "COPIER ET MODIFIER" }
                                  : new[] { Mine ? "TU LES UTILISES" : "UTILISER", "RENOMMER", sure ? "VRAIMENT SUPPRIMER ?" : "SUPPRIMER" };
        bool Mine => Settings.Current.choice[me] == open;
        Rect ButtonRect(string[] all, int k)  // from the left, under the hints
        {
            float x = kX;
            for (int i = 0; i < k; ++i) x += BtnRect(all[i], 0).width + 12;
            return new Rect(x, 654, BtnRect(all[k], 0).width, 34);
        }

        void UpdatePreset(Controls.MenuNav nav)
        {
            int n = Rows, was = row;
            row = Math.Min(row, n - 1);
            if (nav.up || nav.down || nav.left || nav.right) sure = false;
            if (IsPad) UpdatePad(nav);
            else
            {
                if (nav.up) row = (row + n - 1) % n;
                if (nav.down) row = (row + 1) % n;
                if (row >= 1 && row < n - 1)
                {
                    if (nav.confirm) Bind(ActionAt(row, col));
                    else if (nav.left || nav.right) col ^= 1;
                }
                for (int r = 1; r < n - 1 && listen < 0; ++r)
                    for (int c = 0; c < 2; ++c)
                    {
                        if (Ui.Hovered(Cell(r, c)) && Ui.MouseMoved) (row, col) = (r, c);
                        if (!Ui.Clicked(Cell(r, c))) continue;
                        (row, col) = (r, c);
                        Bind(ActionAt(r, c));
                    }
            }
            int step = nav.left ? -1 : nav.right || nav.confirm ? 1 : 0;
            var all = Buttons;
            if (was == 0 && row == 0 && step != 0) part = Wrap(part + step, kParts.Length);
            else if (was == n - 1 && row == n - 1)
            {
                if (nav.confirm)
                {
                    Do(btn);
                    return;
                }
                btn = Wrap(btn + step, all.Length);
            }
            for (int i = 0; i < kParts.Length; ++i)
                if (Ui.Clicked(PartRect(i))) (part, row) = (i, 0);
            if (IsPad)
                for (int k = 0; k < kStyles.Length; ++k)
                    if (Ui.Clicked(TogSeg(kStyles, 197, k)))
                    {
                        row = 1;
                        SetStyle(k);
                    }
            for (int k = 0; k < all.Length; ++k)
                if (Ui.Clicked(ButtonRect(all, k)))
                {
                    (row, btn) = (Rows - 1, k);
                    Do(k);
                    return;
                }
        }
        void Do(int k)
        {
            var s = Settings.Current;
            if (k == 1) { StartName(Fixed ? open : -1); return; }
            if (k == 2 && !sure) { sure = true; Audio.Play(Sfx.MenuMove); return; }
            if (k == 0) s.choice[me] = open;
            else
            {
                s.RemovePreset(open);
                (sel, open, sure) = (Math.Min(sel, Cells - 1), -1, false);
            }
            Settings.Save();
            Audio.Play(k == 0 ? Sfx.MenuSelect : Sfx.MenuBack);
        }
        // An action waits for its key; a ready-made preset does not change: the cursor goes to « COPIER ET MODIFIER »
        void Bind(int action, int slot = 0)
        {
            if (Fixed) (row, btn) = (Rows - 1, 1);
            else (listen, listenSlot, listenPad) = (action, slot, Controls.Used(Controls.LastPadDevice, false) ? Controls.LastPadDevice : -1);
        }
        void SetStyle(int k)
        {
            Settings.Current.padStyle = k;
            Settings.Save();
            Audio.Play(Sfx.MenuMove, 0.8f);
        }
        // ---- The pad, wired (board A « Câblé », after the old game's padLabels): a label per bound button, one for the stick and
        // the cross (100), the right stick's smash (102) and START (103), each in a chip wired to its spot on the pad ----
        struct PadLabel { public int id, action, slot, spot, spot2; public bool right; public float y; public Rect chip; }
        readonly List<PadLabel> labels = new List<PadLabel>();
        const int kSmash = 9;
        const float kPadK = 1.18f, kPadX = 646.0f + 12.0f * kPadK, kPadY = 250.0f, kLE = 632.0f, kRE = 1068.0f;  // left of centre: the caps names need room on the right
        static readonly string[] kPadPic = { "ui_pad_xbox", "ui_pad_ps4", "ui_pad_ps5" };
        // On the 344×240 picture: centre and radius. Spots LT LB RT RB, LS DP RS, BACK START, Y X B A.
        // shortcut: the pictures are cleaned Sony / Microsoft manual art (yoyo's references), redraw our own before Steam
        static readonly Vector3[][] kSpot =
        {
            new[] { new Vector3(75.4f, 19.8f, 5.5f), new Vector3(92.6f, 32.3f, 4.7f), new Vector3(249.1f, 19.8f, 5.5f), new Vector3(231.9f, 32.3f, 4.7f), new Vector3(83.2f, 83.2f, 18),
                    new Vector3(121.5f, 130.1f, 23.5f), new Vector3(206, 136.4f, 18), new Vector3(140.3f, 81.6f, 6.3f), new Vector3(185.7f, 81.6f, 6.3f), new Vector3(242.8f, 61.2f, 9.4f),
                    new Vector3(220.9f, 81.6f, 9.4f), new Vector3(264.7f, 81.6f, 9.4f), new Vector3(242.8f, 102.7f, 9.4f) },
            new[] { new Vector3(63.6f, 20, 5.4f), new Vector3(54.2f, 33.5f, 4.1f), new Vector3(255.4f, 20, 5.4f), new Vector3(264.9f, 33.5f, 4.1f), new Vector3(108.1f, 142.9f, 17.6f),
                    new Vector3(62.3f, 100.4f, 20.3f), new Vector3(210.9f, 142.9f, 17.6f), new Vector3(94, 65.6f, 4.7f), new Vector3(225.2f, 65.6f, 4.7f), new Vector3(259.1f, 74.6f, 8.8f),
                    new Vector3(236, 97.9f, 8.8f), new Vector3(282.4f, 97.9f, 8.8f), new Vector3(259.1f, 121.2f, 8.8f) },
            new[] { new Vector3(46.2f, 28.7f, 5), new Vector3(57, 36.2f, 5), new Vector3(252, 28.7f, 5), new Vector3(241.2f, 36.2f, 5), new Vector3(102.6f, 117.9f, 18.3f),
                    new Vector3(58.6f, 80.1f, 21.6f), new Vector3(196, 117.5f, 18.3f), new Vector3(83.5f, 49.4f, 5), new Vector3(216.3f, 48.6f, 5), new Vector3(238.7f, 59.4f, 8.7f),
                    new Vector3(218.8f, 80.1f, 8.7f), new Vector3(259.4f, 80.1f, 8.7f), new Vector3(238.7f, 101.7f, 8.7f) },
        };
        static readonly int[] kSpotOf = { -1, 12, 11, 10, 9, 1, 3, 0, 2, 7, 8 };  // by PadButton: None A B X Y LB RB LT RT Back Start
        static readonly Color32 kSys = new Color32(163, 174, 203, 255);
        static readonly (string key, Controls.PadButton b, string text)[] kHints =
            { ("ENTRÉE", Controls.PadButton.A, "Changer"), ("INSER", Controls.PadButton.Y, "Ajouter un bouton"), ("SUPPR", Controls.PadButton.X, "Effacer") };

        int PadArt()
        {
            int st = Settings.Current.padStyle;
            if (st > 0) return st - 1;
            return Controls.DeviceFamily(Dev) != Controls.PadFamily.PlayStation ? 0 : Controls.PadModel(Dev - Controls.kPad1).StartsWith("DualSense") ? 2 : 1;
        }
        static Vector3 Spot(int art, int i)
        {
            var p = kSpot[art][i];
            return new Vector3(kPadX + p.x * kPadK, kPadY + p.y * kPadK, p.z * kPadK);
        }
        // Wires like the pad manuals: level and 45° runs, x never turning back. Each picks the shape that crosses the fewest other
        // buttons, then the fewest other wires, then the fewest elbows. Routed once a frame in label order, then again against them all.
        static readonly Vector2[] wireP = new Vector2[32 * 6], tryWire = new Vector2[6];
        static readonly int[] wireN = new int[32], wireL = new int[32], wireS = new int[32];
        static int wires;
        void RouteAll(int art)
        {
            wires = 0;
            for (int li = 0; li < labels.Count && wires < 30; ++li)
                for (int k = 0; k < 2; ++k)
                {
                    int sp = k == 0 ? labels[li].spot : labels[li].spot2;
                    if (sp < 0) continue;
                    wireL[wires] = li; wireS[wires] = sp;
                    Route(art, wires, wires); ++wires;
                }
            for (int w = 0; w < wires; ++w) Route(art, w, wires);
        }
        void Route(int art, int at, int others)
        {
            int sp = wireS[at], li = wireL[at];
            bool right = labels[li].right;
            float ly = labels[li].y;
            var b = Spot(art, sp);
            float s = right ? 1 : -1, ex = right ? kRE : kLE, dy = MathF.Abs(ly - b.y), o = b.z + 4, v = MathF.Min(o, dy), sy = MathF.Sign(ly - b.y);
            int best = int.MaxValue, n = 0;
            void Add(float x, float y) { if (n == 0 || (new Vector2(x, y) - tryWire[n - 1]).sqrMagnitude > 0.01f) tryWire[n++] = new Vector2(x, y); }
            for (int c = 0; c < 13; ++c)
            {
                n = 0;
                Add(b.x, b.y);
                if (c == 0) Add(b.x + s * dy, ly);  // 45°, then level
                else if (c == 1) { Add(b.x + s * o, b.y); Add(b.x + s * (o + dy), ly); }  // a step out, then 45°
                else if (c == 2) { Add(b.x, b.y + sy * v); Add(b.x + s * (dy - v), ly); }  // a step down or up, then 45°
                else if (c == 3) Add(b.x, ly);  // square
                else if (c == 4) { Add(ex - s * (dy + 12), b.y); Add(ex - s * 12, ly); }  // level, 45° by the label
                else  // over or under a button in the way: 45° to a lane 12-48 off the label's height, level, 45° back by the label
                {
                    float lane = ly + (c < 9 ? -12 : 12) * (1 + (c - 5) % 4), d = MathF.Abs(ly - lane);
                    Add(b.x + s * MathF.Abs(lane - b.y), lane); Add(ex - s * (d + 12), lane); Add(ex - s * 12, ly);
                }
                Add(ex, ly);
                bool ok = true;
                for (int i = 1; i < n; ++i) ok &= (tryWire[i].x - tryWire[i - 1].x) * s > -0.01f;
                if (!ok) continue;
                int cost = n;
                for (int q = 0; q < kSpot[art].Length; ++q)
                {
                    var p = Spot(art, q);
                    for (int i = 1; i < n && q != sp; ++i)
                        if (SegDist(new Vector2(p.x, p.y), tryWire[i - 1], tryWire[i]) < p.z + 1.5f) { cost += 1000; break; }
                }
                for (int w = 0; w < others; ++w)
                {
                    if (wireL[w] == li) continue;  // the stick and the cross meet at their one label
                    bool hit = false;
                    for (int i = 1; i < n && !hit; ++i)
                        for (int j = 1; j < wireN[w] && !hit; ++j)
                            hit = SegSeg(tryWire[i - 1], tryWire[i], wireP[w * 6 + j - 1], wireP[w * 6 + j]) < 3.0f;
                    if (hit) cost += 30;
                }
                if (cost < best) { best = cost; wireN[at] = n; Array.Copy(tryWire, 0, wireP, at * 6, n); }
            }
        }
        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
        static float SegSeg(Vector2 a, Vector2 b, Vector2 c, Vector2 d) =>
            Cross(a, b, c) * Cross(a, b, d) < 0 && Cross(c, d, a) * Cross(c, d, b) < 0 ? 0
            : MathF.Min(MathF.Min(SegDist(a, c, d), SegDist(b, c, d)), MathF.Min(SegDist(c, a, b), SegDist(d, a, b)));
        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-4f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + t * ab);
        }
        int FreeSlot(int a)
        {
            var p = PadKeys;
            return p[a, 0] == Controls.PadButton.None ? 0 : p[a, 1] == Controls.PadButton.None ? 1 : -1;
        }
        bool CanClear(int a, int sl)
        {
            var p = PadKeys;
            return sl >= 0 && p[a, sl] != Controls.PadButton.None && (a == kSmash || p[a, 1 - sl] != Controls.PadButton.None);
        }
        bool Can(in PadLabel l, int what) => what == 0 ? l.slot >= 0 : what == 1 ? l.action >= 0 && FreeSlot(l.action) >= 0 : CanClear(l.action, l.slot);
        static string FixedNote(int id) => id == 100 ? "Toujours le stick gauche ou la croix : ne se change pas."
                                         : id == 102 ? "Le stick droit fait toujours les smashs." : "START met toujours le jeu en pause.";
        static float HintW(int k) => Ui.PKeyWidth(kHints[k].key, kHints[k].b, 22) + 8 + TextWidth(kHints[k].text, 13, B);
        Rect HintRect(in PadLabel l, int what)  // empty when the label can't do it
        {
            float x = kX;
            for (int k = 0; k < what; ++k)
                if (Can(l, k)) x += HintW(k) + 24;
            return Can(l, what) ? new Rect(x, 606, HintW(what), 22) : default;
        }

        // Each side sorted by its spot's height, then pushed down to stay 38 apart; the left side first.
        void BuildLabels()
        {
            labels.Clear();
            var pad = PadKeys;
            int art = PadArt();
            var fam = Controls.DeviceFamily(Dev);
            void Add(int id, int act, int slot, int spot, int spot2 = -1) =>
                labels.Add(new PadLabel { id = id, action = act, slot = slot, spot = spot, spot2 = spot2, right = kSpot[art][spot].x > 160, y = Spot(art, spot).y });
            Add(100, -1, -1, 5, 4);
            Add(102, kSmash, -1, 6);
            Add(103, -1, -1, 8);
            for (int a = 4; a < pad.GetLength(0); ++a)
                for (int sl = 0; sl < 2; ++sl)
                    if (pad[a, sl] != Controls.PadButton.None) Add(a * 2 + sl, a, sl, kSpotOf[(int)pad[a, sl]]);
            labels.Sort((p, q) => p.right != q.right ? (p.right ? 1 : -1) : p.y != q.y ? p.y.CompareTo(q.y) : kSpot[art][p.spot].x.CompareTo(kSpot[art][q.spot].x));
            float y = -1e9f;
            for (int i = 0; i < labels.Count; ++i)
            {
                var l = labels[i];
                if (i > 0 && l.right != labels[i - 1].right) y = -1e9f;
                l.y = y = MathF.Max(l.y, y + 38);
                float w = 30 + 8 + TextWidth(LabelName(l), 13, B) + LabelGlyphs(l, 0, 0, fam, false);
                l.chip = new Rect(l.right ? kRE : kLE - w, l.y - 16, w, 32);
                labels[i] = l;
            }
        }
        string LabelName(in PadLabel l) => (l.id == 100 ? "Déplacement" : l.id == 103 ? "Pause" : kActions[l.action]).ToUpperInvariant();  // caps like the pad manuals

        // The glyphs, 24 tall: the button's own, or the stick and the cross (no PadButton for them)
        float LabelGlyphs(in PadLabel l, float x, float y, Controls.PadFamily fam, bool draw)
        {
            const float h = 24;
            if (l.id == 100)
            {
                if (draw) { Stick("+", x, y, h); Stick("L", x + h + 8, y, h); }
                return h * 2 + 8;
            }
            if (l.id == 102)
            {
                if (draw) Stick("R", x, y, h);
                return h;
            }
            var b = l.id == 103 ? Controls.PadButton.Start : PadKeys[l.action, l.slot];
            return draw ? Ui.PadGlyph(b, x, y, h, fam) : Ui.PadGlyphWidth(b, h, fam);
        }
        static void Stick(string what, float x, float y, float h)
        {
            var c = new Vector2(x + h * 0.5f, y + h * 0.5f);
            float r = h * 0.5f - 1.0f;
            Rl.DrawRing(c, r - 1.4f, r, 0, 360, 32, Ui.kSilver);
            if (what != "+") Ui.Centred(what, c, h * 0.48f, Ui.kSilver);
            else
            {
                Rl.DrawRectangleRec(c.x - h * 0.24f, c.y - h * 0.06f, h * 0.48f, h * 0.12f, Ui.kSilver);
                Rl.DrawRectangleRec(c.x - h * 0.06f, c.y - h * 0.24f, h * 0.12f, h * 0.48f, Ui.kSilver);
            }
        }

        // Rows 0 the parts, 1 the style, 2 the labels (up and down in a column, left and right to the other), 3 the buttons (UpdatePreset: 0 and 3)
        void UpdatePad(Controls.MenuNav nav)
        {
            BuildLabels();
            int first = labels.FindIndex(l => l.right), i = labels.FindIndex(l => l.id == padFocus);
            if (i < 0) i = first;  // its button was cleared or moved
            bool Same(int j) => j >= 0 && j < labels.Count && labels[j].right == labels[i].right;
            if (nav.up)
            {
                if (row == 2 && Same(i - 1)) --i;
                else if (row == 3) (row, i) = (2, labels.Count - 1);
                else row = row == 0 ? 3 : row - 1;
            }
            else if (nav.down)
            {
                if (row == 2 && Same(i + 1)) ++i;
                else if (row == 1) (row, i) = (2, first);
                else row = (row + 1) % 4;
            }
            else if (row == 2 && (nav.left || nav.right))
            {
                int best = -1;  // the other column's label nearest in height
                for (int j = 0; j < labels.Count; ++j)
                    if (labels[j].right != labels[i].right && (best < 0 || MathF.Abs(labels[j].y - labels[i].y) < MathF.Abs(labels[best].y - labels[i].y))) best = j;
                if (best >= 0) i = best;
            }
            else if (nav.left || nav.right || nav.confirm)
            {
                int step = nav.left ? -1 : 1;
                if (row == 1) SetStyle(Wrap(Settings.Current.padStyle + step, kStyles.Length));
            }
            padFocus = labels[i].id;
            var kb = Keyboard.current;
            if (row == 2)
            {
                if (nav.confirm) PadDo(labels[i], labels[i].slot >= 0 ? 0 : 1);
                else if ((kb != null && kb.insertKey.wasPressedThisFrame) || Controls.PadAnyPressed(Controls.PadButton.Y)) PadDo(labels[i], 1);
                else if ((kb != null && kb.deleteKey.wasPressedThisFrame) || Controls.PadAnyPressed(Controls.PadButton.X)) PadDo(labels[i], 2);
                for (int k = 0; k < kHints.Length; ++k)
                    if (listen < 0 && !Fixed && Ui.Clicked(HintRect(labels[i], k))) PadDo(labels[i], k);
            }
            foreach (var l in labels)
            {
                if (Ui.Hovered(l.chip) && Ui.MouseMoved) (row, padFocus) = (2, l.id);
                if (listen < 0 && Ui.Clicked(l.chip))
                {
                    (row, padFocus) = (2, l.id);
                    PadDo(l, l.slot >= 0 ? 0 : 1);
                }
            }
        }
        // 0 change the button, 1 add one, 2 clear it; what the label can't do says no
        void PadDo(in PadLabel l, int what)
        {
            if (!Can(l, what))
            {
                Audio.Play(Sfx.MenuBack);  // shortcut: no toast saying why (two buttons already, the only one, fixed), the hint line shows what it can do
                return;
            }
            if (what < 2 || Fixed) Bind(l.action, what == 0 ? l.slot : FreeSlot(l.action));
            else
            {
                PadKeys[l.action, l.slot] = Controls.PadButton.None;
                padFocus = l.action == kSmash && PadKeys[l.action, 1 - l.slot] == Controls.PadButton.None ? 102 : l.action * 2 + 1 - l.slot;
                Settings.Save();
                Audio.Play(Sfx.MenuBack);
            }
        }

        // The key or button pressed goes to the waiting action; one already taken (on either keyboard, or on the pad) gets the old one.
        void Listen()
        {
            var keys = Cur.keys;
            var kb = Keyboard.current;
            int dev = Kb;
            var pad = IsPad ? PadKeys : null;
            bool Pressed(Controls.PadButton b) => listenPad >= 0 ? Controls.PadPressed(listenPad - Controls.kPad1, b) : Controls.PadAnyPressed(b);
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && Pressed(Controls.PadButton.Start)))
            {
                listen = -1;
                Audio.Play(Sfx.MenuBack);
                return;
            }
            if (pad == null)
            {
                if (kb == null) return;
                foreach (var k in kb.allKeys)
                {
                    if (!k.wasPressedThisFrame || k.keyCode is Key.F1 or Key.F11 or Key.Enter or Key.NumpadEnter) continue;  // they keep their own use
                    Key old = keys[dev][listen];
                    for (int d = 0; d < 2; ++d)
                        for (int a = 0; a < keys[d].Length; ++a)
                            if (keys[d][a] == k.keyCode) keys[d][a] = old;
                    keys[dev][listen] = k.keyCode;
                    Bound();
                    return;
                }
            }
            else
                for (var b = Controls.PadButton.A; b <= Controls.PadButton.Back; ++b)
                {
                    if (!Pressed(b)) continue;
                    var old = pad[listen, listenSlot];
                    for (int a = 0; a < pad.GetLength(0); ++a)  // the old game's bindPadButton: no action may lose its only button
                        for (int sl = 0; sl < 2; ++sl)
                            if (pad[a, sl] == b && old == Controls.PadButton.None && a != listen && a != kSmash && pad[a, 1 - sl] == Controls.PadButton.None)
                            {
                                listen = -1;  // shortcut: no « C'est le seul bouton de … » toast, there is no toast yet; add it with one
                                Audio.Play(Sfx.MenuBack);
                                return;
                            }
                    for (int a = 0; a < pad.GetLength(0); ++a)
                        for (int sl = 0; sl < 2; ++sl)
                            if (pad[a, sl] == b) pad[a, sl] = old;
                    pad[listen, listenSlot] = b;
                    padFocus = listen * 2 + listenSlot;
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
        internal static void Hair(Rect r, float a) => Rl.DrawRectangleLinesEx(r.x, r.y, r.width, r.height, 1.0f, Rl.WithAlpha(kRim, 0.2f * a));
        static void Skewed(Rect r, Color32 c)  // leaning like the blade (CSS skewX(-12deg) around its centre)
        {
            float k = r.height * 0.5f * Ui.kLean;
            Rl.Quad(new Vector2(r.x + k, r.y), new Vector2(r.xMax + k, r.y), new Vector2(r.xMax - k, r.yMax), new Vector2(r.x - k, r.yMax), c);
        }
        static void Chevron(Rect r, int dir, float size, float a) =>
            Ui.DrawIcon(dir < 0 ? Icon.ChevronL : Icon.ChevronR, r.center, size, Rl.WithAlpha(Ui.Hovered(r) ? Ui.kSilver : Ui.kMist, a), 2.0f);
        internal static void Toggle(string[] opts, int chosen, float cy, float a)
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
        internal static void Select(string v, float cy, float a)  // « < value > »
        {
            var sb = SelBox(v, cy);
            Hair(sb, a);
            Chevron(SelPrev(v, cy), -1, 14, a);
            Chevron(SelNext(v, cy), 1, 14, a);
            Ui.Caps(v, sb.x + (sb.width - Ui.CapsWidth(v, 10, 0.12f) - 1.2f) * 0.5f, cy, 10, 0.12f, Rl.WithAlpha(Ui.kSilver, a));
        }
        // A row's band, mark and hairline, its title and what it is
        internal static void RowBack(Rect rr, string title, string sub, bool on, float a)
        {
            if (on)
            {
                Rl.DrawRectangleRec(kX - 12, rr.y, rr.width + 24, rr.height - 1, Rl.WithAlpha(Ui.kSilver, 0.045f * a));
                Skewed(new Rect(kX - 26, rr.y + 9, 6, 34), Rl.WithAlpha(Ui.kBlue, a));
            }
            Rl.DrawRectangleRec(rr.x, rr.yMax - 1, rr.width, 1, Rl.WithAlpha(kRim, 0.12f * a));
            Ui.Big(title.ToUpperInvariant(), rr.x, rr.y + 6.65f, 24, Ui.Face.Cond, Rl.WithAlpha(on ? kWhite : Ui.kMist, a), 0.84f, 0.04f, 0, default);
            DrawText(sub, rr.x, rr.y + 30.81f, 12, Rl.WithAlpha(on ? Ui.kMist : Ui.kDim, a), B);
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
            if (!Typing)
            {  // the keys of this screen, two by two: Onglet | Choisir, Changer | Retour
                a = InL(0.3f);
                float dx = -48.0f * (1.0f - a);
                string q = Controls.KeyName(Key.Q), e = Controls.KeyName(Key.E);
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
            bool one = tab == 4 && (open >= 0 || Typing);
            string head = !one ? kTabs[tab] : Typing ? copyOf < 0 ? "RENOMMER" : "NOUVELLES TOUCHES" : Fixed ? "TOUCHES PRÊTES" : "TOUCHES PERSO";
            Ui.Caps(head, kX + 40.0f * (1.0f - a), 49.9f, 11, 0.3f, Rl.WithAlpha(Ui.kBlue, a));
            a = InR(0.16f);
            if (one && !Typing) Ui.Big(Cur.name, kX, 62, 46, Ui.Face.Cond, kWhite, 0.84f, 0, 0, default);
            else DrawText(Typing ? "Écris ton nom : tu le retrouveras au choix des combattants." : kTabSub[tab], kX + 40.0f * (1.0f - a), 64, 16, Rl.WithAlpha(Ui.kSilver, a), B);
            if (Ui.Hovered(kClose)) Rl.DrawRectangleRec(kClose.x, kClose.y, kClose.width, kClose.height, Rl.WithAlpha(Ui.kSilver, 0.1f));
            Hair(kClose, 1.0f);
            Ui.DrawIcon(Icon.Close, kClose.center, 18, Ui.kSilver, 1.8f);

            float a0 = InR(0.18f);
            if (tab == 4)
            {
                Rl.PushMatrix(Matrix4x4.Translate(new Vector3(40.0f * (1.0f - a0), 0, 0)));
                if (Typing) DrawName(a0);
                else if (open < 0) DrawList(a0);
                else DrawPreset(a0);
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
                RowBack(rr, d.title, d.sub, on, a);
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
                    case Kind.Select: Select(SelText(key, d.opts), cy, a); break;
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
            if (tab == 1 || tab == 2)  // RENDU 1280 × 720 → ÉCRAN 1920 × 1080 (the fight's pixels), right-aligned on the title's baseline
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

        // The list: each preset, what the ready ones are, and who plays with which
        void DrawList(float a)
        {
            var s = Settings.Current;
            Ui.Caps("TOUCHES PRÊTES", kX, 128, 10, 0.24f, Rl.WithAlpha(Ui.kMist, a));
            Ui.Caps($"TOUCHES PERSO · {s.mine.Count} SUR {Settings.kMaxMine}", kX, 274, 10, 0.24f, Rl.WithAlpha(Ui.kMist, a));
            for (int i = 0; i < Cells; ++i)
            {
                var r = ListCell(i);
                bool on = i == sel, add = i == s.PresetCount;
                Rl.DrawRectangleRec(r.x, r.y, r.width, r.height, Rl.WithAlpha(Ui.kSilver, (on ? 0.12f : add ? 0.0f : 0.045f) * a));
                Hair(r, a);
                if (on) Skewed(new Rect(r.x - 3, r.y + 10, 6, r.height - 20), Rl.WithAlpha(Ui.kBlue, a));
                Color32 ink = Rl.WithAlpha(on ? kWhite : add ? Ui.kMist : Ui.kSilver, a);
                if (add)
                {
                    Ui.Caps("+  CRÉER MES TOUCHES", r.x + 18, r.y + r.height * 0.5f, 11, 0.12f, ink);
                    continue;
                }
                Ui.Big(s.PresetAt(i).name, r.x + 18, r.y + (i < kReadyN ? 14 : 16), 32, Ui.Face.Cond, ink, 0.84f, 0.02f, 0, default);
                if (i < kReadyN) DrawText(kReadySub[i], r.x + 18, r.y + 58, 13, Rl.WithAlpha(Ui.kMist, a), B);
                float x = r.xMax - 8;
                for (int p = Settings.kPlayers - 1; p >= 0; --p)
                {
                    if (slots[p].type != 1 || s.choice[p] != i) continue;
                    x -= 26;
                    Rl.DrawRectangleRec(x, r.y + 8, 24, 18, Rl.WithAlpha(PortColor(p), a));
                    Ui.Caps($"J{p + 1}", x + 12 - (Ui.CapsWidth($"J{p + 1}", 10, 0.08f)) * 0.5f, r.y + 17, 10, 0.08f, Rl.WithAlpha(Ui.kNight, a));
                }
            }
            string note = sel == s.PresetCount ? "Donne un nom à tes touches, puis change-les comme tu veux." : sel < kReadyN ? "Ces touches ne changent jamais. Ouvre-les pour les voir, les prendre ou les copier."
                                                                                              : "Ouvre-les pour les prendre, les changer ou les renommer.";
            DrawText(note, kX, CapsY(617, 14, B), 14, Rl.WithAlpha(Ui.kSilver, a), B);
            DrawText("Avant un combat, chacun choisit ses touches sous son nom.", kX, CapsY(641, 13, B), 13, Rl.WithAlpha(Ui.kMist, a), B);
        }

        void DrawName(float a)
        {
            string shown = typed + (frames / 30 % 2 == 0 ? "_" : "");
            Ui.Big(shown, kX, 128, 84, Ui.Face.Cond, Rl.WithAlpha(kWhite, a), 0.84f, 0.02f, 0, default);
            Rl.DrawRectangleRec(kX, 210, kR - kX, 2, Rl.WithAlpha(taken ? Ui.kSplitR : Ui.kBlue, a));
            string count = $"{typed.Length} / {KeyPreset.kMaxName}";
            DrawText(count, kR - TextWidth(count, 13, B), 220, 13, Rl.WithAlpha(Ui.kMist, a), B);
            if (taken) DrawText(typed.Trim() == "" ? "Il faut un nom." : "Ce nom est déjà pris.", kX, 220, 14, Rl.WithAlpha(Ui.kSplitR, a), B);
            void Key(Rect r, string s, bool on, float size)
            {
                Rl.DrawRectangleRec(r.x, r.y, r.width, r.height, Rl.WithAlpha(Ui.kSilver, (on ? 1.0f : Ui.Hovered(r) ? 0.12f : 0.045f) * a));
                if (!on) Hair(r, a);
                Ui.Caps(s, r.center.x - Ui.CapsWidth(s, size, 0.1f) * 0.5f, r.center.y, size, 0.1f, Rl.WithAlpha(on ? Ui.kNight : Ui.kSilver, a));
            }
            for (int r = 0; r < 4; ++r)
                for (int c = 0; c < 10; ++c) Key(LetterRect(r, c), kLetters[r][c].ToString(), padR == r && padC == c, 17);
            for (int k = 0; k < 3; ++k) Key(NameKeyRect(k), kNameKeys[k], padR == 4 && NameKeyAt(padC) == k, 12);
            float x = kX;
            foreach (var (key, b, text) in new[] { ("RET. ARR.", Controls.PadButton.X, "Effacer"), ("ENTRÉE", Controls.PadButton.Start, "Valider"), ("ÉCHAP", Controls.PadButton.B, "Annuler") })
            {
                x += Ui.PKey(key, b, x, 580, 24, false, a) + 8;
                DrawText(text, x, CapsY(592, 13, B), 13, Rl.WithAlpha(Ui.kMist, a), B);
                x += TextWidth(text, 13, B) + 26;
            }
            DrawText("Avec un clavier, tape directement ton nom.", kX, CapsY(630, 13, B), 13, Rl.WithAlpha(Ui.kDim, a), B);
        }

        // One preset: its parts, then the buttons of the one chosen, then what to do with it (or the key being waited for)
        void DrawPreset(float a)
        {
            var s = Settings.Current;
            int dev = Dev, n = Rows;
            for (int i = 0; i < kParts.Length; ++i)
            {
                var r = PartRect(i);
                bool on = i == part;
                if (on) Rl.DrawRectangleRec(r.x, r.y, r.width, r.height, Rl.WithAlpha(Ui.kSilver, a));
                else Hair(r, a);
                Color32 ink = on ? Ui.kNight : Ui.Hovered(r) ? Ui.kSilver : Ui.kMist;
                Ui.Caps(kParts[i], r.x + (r.width - Ui.CapsWidth(kParts[i], 10, 0.1f) - 1.0f) * 0.5f, r.y + 16, 10, 0.1f, Rl.WithAlpha(ink, a));
                DrawText(kPartSub[i], r.x + (r.width - TextWidth(kPartSub[i], 12, B)) * 0.5f, CapsY(r.y + 32, 12, B), 12, Rl.WithAlpha(ink, a), B);
                if (on && row == 0 && listen < 0) Ring(r);
            }
            var fam = Controls.DeviceFamily(dev);
            if (IsPad)  // the pad: held or forced, and the style of its buttons
            {
                bool any = dev >= 0;
                string tag = s.padStyle > 0 ? "AFFICHAGE FORCÉ" : any ? "DÉTECTÉE" : "PAS DE MANETTE";
                string name = s.padStyle > 0 ? kForced[s.padStyle - 1] : any ? Controls.PadAt(dev - Controls.kPad1).displayName : "Branche-la, ou appuie sur un de ses boutons";
                Ui.Caps(tag, kX, 197, 10, 0.24f, Rl.WithAlpha(any || s.padStyle > 0 ? Ui.kBlue : Ui.kMist, a));
                DrawText(name, kX + Ui.CapsWidth(tag, 10, 0.24f) + 2.4f + 10, CapsY(197, 14, B), 14, Rl.WithAlpha(Ui.kSilver, a), B);
                Toggle(kStyles, s.padStyle, 197, a);
                float lx = kX;
                for (var b = Controls.PadButton.LT; any && b <= Controls.PadButton.RT; ++b)  // the triggers, live: lit once the game takes them as pressed
                {
                    float v = Controls.Trigger(dev - Controls.kPad1, b);
                    float gw = Ui.PadGlyph(b, lx, 217, 20, fam);
                    DrawText($"{Mathf.RoundToInt(v * 100)} %", lx + gw + 8, CapsY(227, 14, B), 14, Rl.WithAlpha(v > 0.12f ? Ui.kBlue : Ui.kMist, a), B);
                    lx += gw + 72;
                }
                if (row == 1 && listen < 0) Ring(new Rect(kR - TogWidth(kStyles), 180, TogWidth(kStyles), 34));
                DrawPad(fam, a);
            }
            else
            {
                for (int r = 1; r < n - 1; ++r)  // each action with its key, on two columns
                    for (int c = 0; c < 2; ++c)
                    {
                        int act = ActionAt(r, c);
                        var k = Cell(r, c);
                        bool on = (row == r && col == c && listen < 0) || listen == act;
                        if (on) Rl.DrawRectangleRec(k.x, k.y, k.width, k.height, Rl.WithAlpha(kRim, 0.045f * a));
                        Rl.DrawRectangleRec(k.x, k.yMax - 1, k.width, 1, on ? Rl.WithAlpha(Ui.kBlue, a) : Rl.WithAlpha(kRim, 0.12f * a));
                        float cy = k.y + 22;
                        DrawText(kActions[act], k.x, CapsY(cy, 15, B), 15, Rl.WithAlpha(on ? kWhite : Ui.kMist, a), B);
                        string key = listen == act ? "…" : Controls.KeyName(Cur.keys[Kb][act]).ToUpperInvariant();
                        Ui.PKey(key, Controls.PadButton.None, k.xMax - Ui.PKeyWidth(key, Controls.PadButton.None, 30), cy - 15, 30, false, a);
                    }
                string note = "Attaque + Spéciale = smash · Bas, Bas-avant, Avant + Attaque = smash avant chargé · Bas, Haut + Attaque = smash haut chargé.";
                if (Kb == 1) note += " Le pavé numérique marche aussi (0 à 7).";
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
                string msg = IsPad ? "Appuie sur un bouton de ta manette · START annule · déjà pris : les deux actions s'échangent"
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
            var all = Buttons;
            for (int k = 0; k < all.Length; ++k)
            {
                Button(ButtonRect(all, k), all[k], a);
                if (row == n - 1 && btn == k) Ring(ButtonRect(all, k));
            }
            if (Fixed)
            {
                DrawText(Full ? $"Déjà {Settings.kMaxMine} touches perso : supprime un nom pour copier celles-ci." : "Ces touches ne changent pas : copie-les pour faire les tiennes.", kX, CapsY(617, 13, B), 13, Rl.WithAlpha(Ui.kMist, a), B);
                return;
            }
            int at = labels.FindIndex(l => l.id == padFocus);
            if (IsPad && row == 2 && at >= 0)  // what the chosen label can do, and what never changes
            {
                var l = labels[at];
                bool any = false;
                for (int k = 0; k < kHints.Length; ++k)
                {
                    var h = HintRect(l, k);
                    if (h.width <= 0) continue;
                    any = true;
                    float w = Ui.PKey(kHints[k].key, kHints[k].b, h.x, h.y, 22, false, a);
                    DrawText(kHints[k].text, h.x + w + 8, CapsY(h.y + 11, 13, B), 13, Rl.WithAlpha(Ui.Hovered(h) ? Ui.kSilver : Ui.kMist, a), B);
                }
                if (l.slot < 0) DrawText(FixedNote(l.id), kX, CapsY(any ? 639 : 617, 13, B), 13, Rl.WithAlpha(Ui.kDim, a), B);
            }
            else
                DrawText(IsPad ? "Choisis une action, puis appuie sur son nouveau bouton." : "Choisis une action, puis appuie sur sa nouvelle touche.",
                         kX, CapsY(617, 13, B), 13, Rl.WithAlpha(Ui.kMist, a), B);
        }

        // The pad picture, the wires from each label to its spot (the chosen one in Éclat, its button lit), then the chips
        void DrawPad(Controls.PadFamily fam, float a)
        {
            BuildLabels();
            int art = PadArt();
            var tex = StageArt.Picture(kPadPic[art]);
            if (tex != null)
                Rl.DrawTexturePro(tex, new Rect(0, 0, tex.width, tex.height), new Rect(kPadX - 12 * kPadK, kPadY, 344 * kPadK, 240 * kPadK), Rl.WithAlpha(Rl.WHITE, a));
            bool On(in PadLabel l) => listen >= 0 ? l.action == listen && l.slot == listenSlot : row == 2 && l.id == padFocus;
            RouteAll(art);
            for (int pass = 0; pass < 2; ++pass)  // the chosen wire over the others
                for (int w = 0; w < wires; ++w)
                {
                    if (On(labels[wireL[w]]) != (pass == 1)) continue;
                    var b = Spot(art, wireS[w]);
                    Color32 col = pass == 1 ? Rl.WithAlpha(Ui.kBlue, a) : Rl.WithAlpha(kSys, 0.8f * a);
                    float t = pass == 1 ? 2.0f : 1.0f;
                    int n = wireN[w], o = w * 6;
                    var d = wireP[o + 1] - wireP[o];
                    var rim = wireP[o] + d.normalized * MathF.Min(b.z, d.magnitude);  // from the button's rim
                    for (int i = 1; i < n; ++i) Rl.DrawLineEx(i == 1 ? rim : wireP[o + i - 1], wireP[o + i], t, col);
                    for (int i = 1; i < n - 1; ++i) Rl.DrawCircleV(wireP[o + i], t * 0.5f, col);  // round elbows
                    Rl.DrawCircleV(rim, 2.4f, col);
                    if (pass == 0) continue;
                    var c = new Vector2(b.x, b.y);  // lit: an Éclat halo and ring, a white ring on it
                    Ui.Glow(c, b.z + 16, Rl.WithAlpha(Ui.kBlue, 0.5f * a));
                    Rl.DrawCircleV(c, b.z + 9, Rl.WithAlpha(Ui.kBlue, 0.22f * a));
                    Rl.DrawRing(c, b.z + 3.5f, b.z + 6.5f, 0, 360, 40, Rl.WithAlpha(Ui.kBlue, a));
                    Rl.DrawRing(c, b.z + 4.4f, b.z + 5.6f, 0, 360, 40, Rl.WithAlpha(Rl.WHITE, a));
                }
            foreach (var l in labels)  // no chip, like the pad manuals: the glyph and the name in caps, the chosen one in Éclat and underlined
            {
                var r = l.chip;
                bool on = On(l);
                string name = LabelName(l);
                float gw = LabelGlyphs(l, 0, 0, fam, false), tx = l.right ? r.x + 16 + gw + 8 : r.x + 14, gx = l.right ? r.x + 16 : r.xMax - 16 - gw;
                DrawText(name, tx, CapsY(l.y, 13, B), 13, Rl.WithAlpha(on ? Ui.kBlue : Ui.kSilver, a), B);
                LabelGlyphs(l, gx, l.y - 12, fam, true);
                if (on) Rl.DrawRectangleRec(r.x + 12, l.y + 15, r.width - 24, 2, Rl.WithAlpha(Ui.kBlue, a));
            }
        }
    }
}
