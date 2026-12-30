using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;
using URect = UnityEngine.Rect;

namespace ClashHorizon.Game
{
    // match_pause.cpp: the pause, its training settings and the move list.
    public sealed partial class MatchScreen
    {
        enum PauseItem { Resume, Moves, Reset, TrainSettings, Dummy, CpuLevel, InfiniteUlt, ZeroPercent, Fight, Boxes, Weapon, Back, Options, Quit }
        sealed class KitText { public string combo, ultName, ultDesc; public string[] skills; }

        const FontKind kT = FontKind.Title, kU = FontKind.Ui, kB = FontKind.Body;
        static readonly URect kPanel = new URect(440, 48, 580, 616);

        bool paused, quitAsk, debug, trainPage;  // trainPage: « PARAMÈTRES D'ENTRAÎNEMENT » is open
        int pauseAnim, pauseSel, pausedBy = -1, listTab, keysDevice, dropSlot;
        readonly InputState[] heldIn = new InputState[4];  // buttons held since the pause: released until let go
        readonly bool[] padLost = new bool[4];

        public bool Paused => paused;
        public void SetHitboxes(bool on) => debug = on;  // back from the settings opened in the pause
        public void ForcePause() => OpenPause(-1);
        bool Training => m.cfg.training;

        static readonly Dictionary<string, KitText[]> kMoveText = new Dictionary<string, KitText[]>
        {
            ["h01"] = new[]
            {
                new KitText { combo = "Karaté : direct, gyaku-zuki, coup de pied haut. Maintenu puis relâché sur l'éclat : Coupe-éclair.",
                    skills = new[] { "Un croissant qui file droit devant.", "Elle traverse l'adversaire et le coupe.", "Elle s'élève en tourbillonnant.", "Pare jusqu'à trois coups, puis riposte." },
                    ultName = "Forge de l'aube", ultDesc = "Des éclairs rouges tombent l'un après l'autre." },
                new KitText { combo = "Kenjutsu à deux mains : coupe diagonale, coupe montante, coupe descendante. Maintenu : rengaine et Coupe-éclair.",
                    skills = new[] { "Dégainé éclair : des coupes s'ouvrent, 4 fois de suite.", "Elle traverse l'adversaire et le coupe.", "Une coupe en spirale qui s'élève.", "Pare jusqu'à trois coups, puis riposte." },
                    ultName = "Crépuscule écarlate", ultDesc = "Des dizaines de coupes, elle rengaine : tout s'ouvre." },
                new KitText { combo = "À une main, comme une danse : Fente montante, Croix pourpre, Coupe rasante (une vague au ras du sol).",
                    skills = new[] { "Une grande coupe qui part droit devant.", "Elle traverse l'adversaire.", "Une spirale de feu qui monte.", "Pare jusqu'à trois coups, puis riposte." },
                    ultName = "Sentence pourpre", ultDesc = "Des traits rouges se croisent, puis un trait final." },
            },
            ["h02"] = new[]
            {
                new KitText { combo = "Aïkido : paume, revers de paume, projection des deux mains. Chaque coup guide l'adversaire vers le suivant.",
                    skills = new[] { "Un esprit vert part de sa paume, tout droit.", "Elle glisse et frappe de la paume.", "Elle s'élève dans une spirale d'esprits.", "Pare un coup, puis renvoie l'adversaire." },
                    ultName = "Sceau des cent esprits", ultDesc = "Des talismans enferment les ennemis, puis tout éclate." },
                new KitText { combo = "Glaive : estoc, balayage, moulinet. Ses coupes posent des marques (5 au plus) ; le moulinet les fait exploser.",
                    skills = new[] { "La lame tourne : quatre coupes, trois marques.", "Une longue ruée, la lame en avant : deux marques.", "Elle s'élève en tournoyant.", "La lame frappe le sol et fait exploser les marques." },
                    ultName = "Sceau des cent esprits", ultDesc = "Des talismans enferment les ennemis, puis tout éclate." },
                new KitText { combo = "Chaque coup de paume colle un talisman : une marque (5 au plus). Ses compétences les font exploser.",
                    skills = new[] { "Un talisman volant qui pose deux marques.", "Trois talismans en éventail.", "Un nuage de papiers la soulève.", "Un sceau au sol : il attire, puis explose." },
                    ultName = "Sceau des cent esprits", ultDesc = "Des talismans enferment les ennemis, puis tout éclate." },
            },
            ["h03"] = new[]
            {
                new KitText { combo = "Boxe anglaise : direct, cross, uppercut. Chaque coup charge la jauge de Surcharge.",
                    skills = new[] { "Un pieu de foudre : près de lui, chaque coup appelle un éclair.", "Il esquive en avançant, puis frappe d'un crochet.", "Il frappe le sol et bondit.", "Un uppercut qui fait jaillir la foudre du sol." },
                    ultName = "Surtension", ultDesc = "Une tempête de poings, puis la foudre traverse l'écran." },
                new KitText { combo = "Gantelets : direct à piston, crochet lourd, uppercut-fusée. Jauge pleine : le prochain gros coup paralyse.",
                    skills = new[] { "Un pieu de foudre : près de lui, chaque coup appelle un éclair.", "Il esquive en avançant, puis frappe d'un crochet.", "Il frappe le sol et bondit.", "Un uppercut qui fait jaillir la foudre du sol." },
                    ultName = "Marteau-foudre", ultDesc = "Un uppercut-fusée emporte l'ennemi au ciel, puis les deux poings le plantent au sol, qui explose." },
                new KitText { combo = "Canon : deux coups de canon, puis un tir à bout portant. En l'air, il tire dans toutes les directions.",
                    skills = new[] { "Maintenu : un tir chargé, qui fait exploser le pieu.", "Le recul le lance en avant, le poing devant.", "Un tir vers le sol qui le propulse.", "Un tir au plancher qui le fait rebondir en arrière." },
                    ultName = "Soleil d'orage", ultDesc = "Un orage plus grand que lui grossit au bout du canon, traverse l'écran et explose." },
            },
        };

        static KitText KitTextFor(CharacterDef d, int kit) => kMoveText.TryGetValue(d.id, out var t) && kit < t.Length ? t[kit] : null;

        static MoveDef KitMove(CharacterDef d, int kit, int id)
        {
            if (kit > 0)
                foreach (var (first, second) in d.weapons[kit - 1].moves)
                    if (first == id) return second;
            return d.moves[id];
        }

        internal static (string art, string style) Fiche(CharacterDef d) =>
            d.id == "h01" ? ("Karaté", "Lame blanche") : d.id == "h02" ? ("Aïkido", "Sceaux et talismans") : d.id == "h03" ? ("Boxe anglaise", "Poings de foudre") : ("", "");

        internal static List<string> Wrap(string text, float width, float size, FontKind kind = kU)
        {
            var lines = new List<string>();
            string line = "";
            foreach (string word in text.Split(' '))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && Common.TextWidth(next, size, kind) > width) { lines.Add(line); line = word; }
                else line = next;
            }
            if (line.Length > 0) lines.Add(line);
            return lines;
        }

        // An empty keycap with an arrow: 0 side, 1 up, 2 down.
        static float ArrowKey(int dir, float x, float y, float h)
        {
            float w = Ui.Keycap("", x, y, h), s = h * 0.2f;
            var c = new Vector2(x + w * 0.5f, y + h * 0.5f);
            Vector2 d = dir == 0 ? new Vector2(1, 0) : dir == 1 ? new Vector2(0, -1) : new Vector2(0, 1), n = new Vector2(-d.y, d.x);
            Vector2 tip = c + d * (s * 1.4f), back = c - d * (s * 1.4f), bas = c + d * (s * 0.1f);
            Rl.DrawLineEx(back, bas, MathF.Max(2.0f, h * 0.09f), Ui.kCream);
            Rl.DrawTriangle(tip, bas + n * s, bas - n * s, Ui.kCream);
            return w;
        }

        static URect PauseRect(int i, int n)
        {
            float h = n > 5 ? 34 : 52, gap = n > 5 ? 5 : 8;
            return new URect(64, 232 + i * (h + gap), 340, h);
        }
        static URect TabRect(int i) => new URect(kPanel.x + 26 + i * 178, kPanel.y + 98, 172, 48);
        static URect KeysRect(int k, string l0, string l1)
        {
            float x0 = 64 + Ui.CapsWidth("TOUCHES", 11, 0.24f) + 12, w0 = Common.TextWidth(l0, 15, kT) + 24, w1 = Common.TextWidth(l1, 15, kT) + 24;
            return k == 0 ? new URect(x0, 674, w0, 30) : new URect(x0 + w0 + 2, 674, w1, 30);
        }
        static bool IsSetting(PauseItem k) => k == PauseItem.Dummy || k == PauseItem.CpuLevel || k == PauseItem.InfiniteUlt || k == PauseItem.ZeroPercent ||
                                              k == PauseItem.Fight || k == PauseItem.Boxes || k == PauseItem.Weapon;
        static string KeyLabel(int dev, Controls.Action a) => Controls.KeyName(Controls.KeyFor(dev, a));

        static string DummyName(CpuBrain b, int level) => b.Dummy() switch
        {
            CpuBrain.kDummyStand => "IMMOBILE",
            CpuBrain.kDummyJump => "SAUTE",
            CpuBrain.kDummyShield => "BOUCLIER",
            _ => "ORDINATEUR (niv. " + level + ")",
        };

        List<(PauseItem kind, string text)> PauseItems()
        {
            var items = new List<(PauseItem kind, string text)>();
            if (Training && trainPage)  // the training settings on their own page, so the pause stays short
            {
                int dummy = -1;
                foreach (var f in m.fighters) if (f.cpu) dummy = f.id;  // the last CPU
                string OnOff(bool b) => b ? "OUI" : "NON";
                Fighter me = m.fighters[0];
                items.Add((PauseItem.Dummy, "MANNEQUIN : " + (dummy >= 0 ? DummyName(brains[dummy], m.fighters[dummy].cpuLevel) : "-")));
                items.Add((PauseItem.CpuLevel, "NIVEAU DU CPU : " + (dummy >= 0 ? m.fighters[dummy].cpuLevel : Settings.Current.cpuLevel)));
                items.Add((PauseItem.InfiniteUlt, "ULTI INFINIE : " + OnOff(m.trainInfiniteUlt)));
                items.Add((PauseItem.ZeroPercent, "RESTER À 0 % : " + OnOff(m.trainZeroPercent)));
                items.Add((PauseItem.Fight, "MODE COMBAT (3 VIES) : " + OnOff(m.trainFight)));
                items.Add((PauseItem.Boxes, "ZONES DE COUP : " + OnOff(debug)));
                items.Add((PauseItem.Weapon, ("ARME " + ((dropSlot & 1) + 1) + "/2 : " + me.def.weapons[dropSlot & 1].name).ToUpperInvariant()));
                items.Add((PauseItem.Back, "RETOUR"));
                return items;
            }
            items.Add((PauseItem.Resume, "REPRENDRE"));
            items.Add((PauseItem.Moves, "LISTE DES COUPS"));
            if (Training)
            {
                items.Add((PauseItem.Reset, "RÉINITIALISER LES POSITIONS"));
                items.Add((PauseItem.TrainSettings, "PARAMÈTRES D'ENTRAÎNEMENT"));
            }
            items.Add((PauseItem.Options, "OPTIONS"));
            items.Add((PauseItem.Quit, quitAsk ? "VRAIMENT QUITTER ?" : Training ? "QUITTER L'ENTRAÎNEMENT" : "QUITTER LE COMBAT"));
            return items;
        }

        void TrainPage(bool open)
        {
            trainPage = open;
            pauseSel = open ? 0 : PauseItems().FindIndex(it => it.kind == PauseItem.TrainSettings);
        }

        // The fighter whose move list shows: whoever paused, else the first player.
        Fighter ListFighter()
        {
            foreach (var f in m.fighters) if (!f.cpu && f.port == pausedBy) return f;
            foreach (var f in m.fighters) if (!f.cpu) return f;
            return m.fighters[0];
        }

        void OpenPause(int port)
        {
            paused = true;
            pauseAnim = 0;
            pauseSel = 0;
            quitAsk = false;
            trainPage = false;
            pausedBy = port;
            Fighter f = ListFighter();
            listTab = f.weapon + 1;
            keysDevice = f.cpu ? Controls.kKeyboard1 : Controls.PortDevice(f.port);
        }

        // The two choices of « TOUCHES »: the fighter's own device, then a keyboard or a pad.
        int KeysChoice(int k)
        {
            Fighter f = ListFighter();
            int own = f.cpu ? Controls.kKeyboard1 : Controls.PortDevice(f.port);
            return k == 0 ? own : own >= Controls.kPad1 ? Controls.kKeyboard1 : Controls.kPad1;
        }

        static void Mask(ref bool now, ref bool held) { if (!now) held = false; else if (held) now = false; }
        public static void MaskHeld(ref InputState now, ref InputState held)
        {
            Mask(ref now.attack, ref held.attack);
            Mask(ref now.special, ref held.special);
            Mask(ref now.jump, ref held.jump);
            Mask(ref now.shield, ref held.shield);
            Mask(ref now.grab, ref held.grab);
            Mask(ref now.smash, ref held.smash);
            Mask(ref now.ultimate, ref held.ultimate);
        }

        // Back to the fight: a button pressed during the pause stays released until let go.
        void Resume()
        {
            paused = false;
            foreach (var f in m.fighters)
            {
                if (f.cpu) continue;
                InputState now = Controls.Read(f.port), last = f.@in;
                ref InputState h = ref heldIn[f.port & 3];
                h.attack = now.attack && !last.attack;
                h.special = now.special && !last.special;
                h.jump = now.jump && !last.jump;
                h.shield = now.shield && !last.shield;
                h.grab = now.grab && !last.grab;
                h.smash = now.smash && !last.smash;
                h.ultimate = now.ultimate && !last.ultimate;
            }
        }

        Result UpdatePause()
        {
            Controls.MenuNav nav = Controls.ReadMenuNav();
            var items = PauseItems();
            int n = items.Count, before = pauseSel;
            if (nav.up) pauseSel = (pauseSel + n - 1) % n;
            if (nav.down) pauseSel = (pauseSel + 1) % n;
            bool click = false;
            int clickSide = 0;
            for (int i = 0; i < n; ++i)
            {
                URect r = PauseRect(i, n);
                if (!Ui.Hovered(r)) continue;
                if (Ui.MouseMoved) pauseSel = i;
                if (!Ui.MousePressed) continue;
                pauseSel = i;
                click = true;
                float mx = Ui.MousePos.x;
                if (IsSetting(items[i].kind)) clickSide = mx < r.x + 50 ? -1 : mx > r.x + r.width - 50 ? 1 : 0;
            }
            if (pauseSel != before) { Audio.Play(Sfx.MenuMove); quitAsk = false; }
            if (trainPage && (nav.back || Controls.PadAnyPressed(Controls.PadButton.B))) { TrainPage(false); Audio.Play(Sfx.MenuBack); return Result.Running; }
            bool unpause = Controls.PadAnyPressed(Controls.PadButton.B);
            foreach (var f in m.fighters) if (!f.cpu && Controls.PortPausePressed(f.port)) unpause = true;
            if (unpause) { Resume(); Audio.Play(Sfx.MenuBack); return Result.Running; }
            PauseItem kind = items[pauseSel].kind;
            bool setting = IsSetting(kind);
            int tab = listTab;
            if (Controls.PadAnyPressed(Controls.PadButton.LB) || (!setting && nav.left)) tab = (tab + 2) % 3;
            if (Controls.PadAnyPressed(Controls.PadButton.RB) || (!setting && nav.right)) tab = (tab + 1) % 3;
            for (int t = 0; t < 3; ++t) if (Ui.Clicked(TabRect(t))) tab = t;
            if (tab != listTab) { listTab = tab; Audio.Play(Sfx.MenuMove); }
            string k0 = Controls.DeviceName(KeysChoice(0)), k1 = Controls.DeviceName(KeysChoice(1));
            for (int k = 0; k < 2; ++k)
                if (Ui.Clicked(KeysRect(k, k0, k1)) && keysDevice != KeysChoice(k)) { keysDevice = KeysChoice(k); Audio.Play(Sfx.MenuMove); }
            bool left = nav.left || clickSide < 0, right = nav.right || clickSide > 0, activate = nav.confirm || (click && clickSide == 0);
            if (setting && (kind == PauseItem.Weapon ? left || right : activate || left || right))
            {
                switch (kind)
                {
                    case PauseItem.Dummy:
                        foreach (var b in brains) b.SetDummy((b.Dummy() + (left ? -1 : 1) + CpuBrain.kDummyCount) % CpuBrain.kDummyCount);
                        break;
                    case PauseItem.CpuLevel:
                    {
                        int lv = Settings.Current.cpuLevel;
                        foreach (var f in m.fighters) if (f.cpu) lv = f.cpuLevel;  // the level shown: the last CPU's
                        lv = 1 + (lv - 1 + (left ? -1 : 1) + Fighter.kMaxCpuLevel) % Fighter.kMaxCpuLevel;
                        Settings.Current.cpuLevel = lv;  // the same level as OPTIONS', kept for the next CPU
                        Settings.Save();
                        foreach (var f in m.fighters) if (f.cpu) { f.cpuLevel = lv; brains[f.id].SetLevel(lv); }
                        break;
                    }
                    case PauseItem.InfiniteUlt: m.trainInfiniteUlt = !m.trainInfiniteUlt; break;
                    case PauseItem.ZeroPercent: m.trainZeroPercent = !m.trainZeroPercent; break;
                    case PauseItem.Fight: m.SetTrainFight(!m.trainFight); break;
                    case PauseItem.Boxes: debug = !debug; break;
                    case PauseItem.Weapon: dropSlot ^= 1; break;
                }
                Audio.Play(Sfx.MenuMove);
                return Result.Running;
            }
            if (!activate) return Result.Running;
            Audio.Play(Sfx.MenuSelect);
            switch (kind)
            {
                case PauseItem.Resume: Resume(); break;
                case PauseItem.Moves: listTab = (listTab + 1) % 3; break;
                case PauseItem.Reset: m.ResetPositions(); Resume(); break;
                case PauseItem.TrainSettings: TrainPage(true); break;
                case PauseItem.Back: TrainPage(false); break;
                case PauseItem.Weapon:
                    if (((m.fighters[0].weapons >> (dropSlot & 1)) & 1) != 0) m.LoseWeapon(m.fighters[0]);
                    m.DropWeaponFor(0, dropSlot & 1);
                    Resume();
                    break;
                case PauseItem.Options: return Result.Options;
                case PauseItem.Quit:
                    if (quitAsk) return Result.Quit;
                    quitAsk = true;
                    break;
            }
            return Result.Running;
        }

        void DrawPause()
        {
            // « Prestige »: the fight under the night, the menu on a night band cut by the blade, the fighter on its colour's flood
            float pin = 1.0f - MathF.Pow(1.0f - Clampf(++pauseAnim / 24.0f, 0.0f, 1.0f), 3.0f);
            Rl.DrawRectangle(0, 0, Rl.kScreenW, Rl.kScreenH, Rl.WithAlpha(Ui.kNight, 0.6f));
            Fighter lf = ListFighter();
            var (flood, _) = Ui.Flood(lf.def.hero);
            float sx = 220.0f * (1.0f - pin);
            Ui.Lean(1110 + sx, 1500, Rl.WithAlpha(flood, 0.9f));
            Ui.Lean(1106 + sx, 1110 + sx, Ui.kSilver);
            float ox = -480.0f * (1.0f - pin);
            Ui.Lean(-400 + ox, 580 + ox, Rl.WithAlpha(Ui.kNight, 0.92f));
            Ui.Lean(580 + ox, 582 + ox, Rl.WithAlpha(Ui.kSilver, 0.5f));

            var items = PauseItems();
            int n = items.Count;
            float hx = 64;
            Fighter by = null;
            foreach (var f in m.fighters) if (f.port == pausedBy && !f.cpu) by = f;
            if (by != null)
            {
                string tag = "J" + (by.port + 1);
                float cw = Ui.CapsWidth(tag, 12, 0.1f) + 16;
                Ui.Fill(new URect(hx, 49, cw, 22), Common.SlotColor(by));
                Ui.Caps(tag, hx + 8, 60, 12, 0.1f, Ui.kNight);
                hx += cw + 10;
            }
            Common.DrawText(padLost[Math.Max(0, pausedBy) & 3] && by != null ? "manette débranchée : le combat attend"
                            : by != null ? "a mis le combat en pause" : Training ? "Entraînement" : "Combat en pause",
                            hx, Common.CapsY(60, 14, kB), 14, Ui.kMist, kB);
            Ui.Big("PAUSE", 60 - 30 * (1 - pin), 78, 96, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, pin), 0.84f, 0.0f, 0.0f, Ui.kNight);
            Ui.Fill(new URect(64, 168, 40 + 300 * pin, 1), Rl.WithAlpha(Ui.kSilver, 0.3f));
            Ui.Fill(new URect(64, 167, 40, 3), Ui.kBlue);
            string rules = m.Stage().name;
            if (Training) rules += " · Entraînement";
            else
            {
                rules += " · " + m.cfg.stocks + " vie" + (m.cfg.stocks > 1 ? "s" : "");
                rules += m.cfg.items && m.cfg.weapons ? " · Orbe et armes" : m.cfg.items ? " · Orbe" : m.cfg.weapons ? " · Armes" : " · Sans orbe ni armes";
            }
            Common.DrawText(rules, 64, Common.CapsY(196, 14, kB), 14, Ui.kMist, kB);

            for (int i = 0; i < n; ++i)  // the menu: night plates, the chosen one silver; a training setting shows its arrows
            {
                URect r = PauseRect(i, n);
                r.x -= 40 * MathF.Pow(1.0f - Clampf((pauseAnim - 2 - i * 2.5f) / 21.0f, 0.0f, 1.0f), 3.0f);
                bool sel = i == pauseSel;
                PauseItem kind = items[i].kind;
                bool danger = kind == PauseItem.Quit;
                if (sel)
                {
                    Color32 plate = danger && quitAsk ? Ui.kSplitR : Ui.kSilver;
                    float k = r.height * Ui.kLean;
                    Rl.Quad(new Vector2(r.x + k, r.y), new Vector2(r.x + r.width, r.y), new Vector2(r.x + r.width - k, r.y + r.height),
                            new Vector2(r.x, r.y + r.height), plate);
                }
                else Ui.Fill(new URect(r.x, r.y + r.height - 1, r.width, 1), Rl.WithAlpha(Ui.kSilver, 0.1f));
                bool arrows = sel && IsSetting(kind);
                string note = kind == PauseItem.Options ? "Son, image, touches"
                              : kind == PauseItem.Quit ? (quitAsk ? "Valider pour quitter" : "Confirmation demandée") : null;
                int cut = note?.LastIndexOf(' ') ?? -1;  // a note beside a long label folds onto two lines at its last space
                string n1 = cut > 0 ? note.Substring(0, cut) : note, n2 = cut > 0 ? note.Substring(cut + 1) : "";
                float noteW = note != null ? Common.TextWidth(note, 16, kB) : 0.0f;
                float foldW = cut > 0 ? MathF.Max(Common.TextWidth(n1, 15, kB), Common.TextWidth(n2, 15, kB)) : noteW;
                float size = r.height > 40 ? 15 : 12;
                float room = r.width - 36 - (arrows ? 52 : 0) - (note != null && !arrows ? foldW + 12 : 0);
                string label = items[i].text.ToUpperInvariant();
                while (size > 9 && Ui.CapsWidth(label, size, 0.16f) > room) size -= 0.5f;
                float lx = r.x + 18 + (arrows ? 26 : 0), cy = r.y + r.height * 0.5f;
                float lw = Ui.Caps(label, lx, cy, size, 0.16f, sel ? Ui.kNight : danger ? Ui.kDanger : Ui.kSilver);
                if (arrows)
                {
                    Ui.ArrowTri(new Vector2(r.x + 22, cy), 14, -1, Ui.kNight);
                    Ui.ArrowTri(new Vector2(r.x + r.width - 22, cy), 14, 1, Ui.kNight);
                }
                if (note != null && !arrows)
                {
                    float right = r.x + r.width - 18;
                    Color32 nc = sel ? Rl.WithAlpha(Ui.kNight, 0.65f) : Ui.kDim;
                    if (cut <= 0 || lx + lw + 12 + noteW <= right) Common.DrawText(note, right - noteW, Common.CapsY(cy, 16, kB), 16, nc, kB);
                    else
                    {
                        Common.DrawText(n1, right - Common.TextWidth(n1, 15, kB), Common.CapsY(cy - 8, 15, kB), 15, nc, kB);
                        Common.DrawText(n2, right - Common.TextWidth(n2, 15, kB), Common.CapsY(cy + 8, 15, kB), 15, nc, kB);
                    }
                }
            }

            if (!Training)  // « EN JEU »: each fighter's stocks, ultimate and percent, then the Clash Orb
            {
                float sy = 486;
                Ui.Caps("EN JEU", 64, sy + 7, 11, 0.24f, Ui.kMist);
                sy += 20;
                foreach (var f in m.fighters)
                {
                    Color32 pc = Common.SlotColor(f);
                    Ui.Fill(new URect(64, sy, 340, 28), Rl.WithAlpha(Ui.kNightUp, 0.85f));
                    Ui.Fill(new URect(64, sy + 7, 3, 14), pc);
                    var pr = new URect(75, sy + 1, 26, 26);
                    Ui.Fill(pr, Common.MixColor(Ui.AuraColor(f.def.hero), Ui.kNight, 0.45f));
                    Ui.DrawPortraitIn(f.def, new Vector2(pr.x + 13, pr.y + 16), 34, pr);
                    string tag = Render.Who(f);
                    Common.DrawText(tag, 109, Common.CapsY(sy + 14, 16, kT), 16, pc, kT);
                    float dx = 159;
                    if (f.eliminated) Common.DrawText("K.O.", dx, Common.CapsY(sy + 14, 15, kT), 15, Ui.kDim, kT);
                    else
                    {
                        for (int s = 0; s < Math.Min(Math.Max(m.cfg.stocks, f.stocks), 5); ++s)
                        {
                            Ui.Diamond(new Vector2(dx + 5, sy + 14), 5.5f, pc);
                            if (s >= f.stocks) Ui.Diamond(new Vector2(dx + 5, sy + 14), 3.8f, Ui.kNight);
                            dx += 13;
                        }
                        if (f.finalSmash)
                        {
                            float cw = Ui.TrackedWidth("ULTIME PRÊT", 12, 0.08f) + 10;
                            Ui.Fill(new URect(dx + 6, sy + 7, cw, 15), Ui.kBlue);
                            Ui.Tracked("ULTIME PRÊT", dx + 11, Common.CapsY(sy + 14.5f, 12, kT), 12, 0.08f, Ui.kNight);
                        }
                        string pct = (int)f.percent + " %";
                        Ui.Exo(pct, 394 - Ui.ExoWidth(pct, 20), sy + 21, 20, Common.PercentColor(f.percent));
                    }
                    sy += 32;
                }
                Ui.Fill(new URect(64, sy, 340, 28), Rl.WithAlpha(Ui.kNightUp, 0.85f));
                Render.DrawClashOrb(new Vector2(82, sy + 14), 7, time, 0);
                string orbText = !m.cfg.items ? "Clash Orb désactivée" : m.orb.active ? "Clash Orb en jeu" : "Clash Orb : bientôt de retour";
                Common.DrawText(orbText, 98, Common.CapsY(sy + 14, 18, kB), 18, Ui.kSilver, kB);
                if (m.cfg.items && m.orb.active)
                {
                    string hp = (int)MathF.Ceiling(MathF.Max(0.0f, m.orb.hp)) + " / 40 PV";
                    Common.DrawText(hp, 394 - Common.TextWidth(hp, 16, kT), Common.CapsY(sy + 14, 16, kT), 16, Ui.kSilver, kT);
                }
            }

            // The fighter, behind the move list so that a wide pose never hides its text.
            // shortcut: its idle clip only, no procedural rest pose, until a fighter without clips is ported.
            CharacterDef d = lf.def;
            Rl.DrawEllipse(new Vector2(1105, 652), 95, 9, Rl.WithAlpha(Rl.BLACK, 0.55f));
            var pose = new Pose();
            if (FighterArt.HasSheet(d.hero, FighterArt.kSheetIdle)) { pose.sheet = FighterArt.kSheetIdle; pose.sheetT = time; }
            FighterArt.DrawCharacter(d, pose, new Vec2(1105, 650), -1, 300.0f * 1.1f / d.height, 1.0f, Rl.WHITE, 0.0f, time);
            DrawMoveList(lf);

            int lostCount = 0, lostPort = 0;  // an unplugged gamepad
            foreach (var f in m.fighters) if (!f.cpu && padLost[f.port & 3]) { ++lostCount; lostPort = f.port; }
            if (lostCount > 0)
            {
                var b = new URect(kPanel.x + 20, 572, kPanel.width - 40, 72);
                Ui.Fill(b, new Color32(84, 14, 30, 250));
                Ui.Fill(new URect(b.x, b.y, 3, b.height), Ui.kSplitR);
                string title = lostCount > 1 ? "MANETTES DÉBRANCHÉES"
                    : Controls.DeviceName(Controls.PortDevice(lostPort)) + " DÉBRANCHÉE (JOUEUR " + (lostPort + 1) + ")";
                Common.DrawText(title, b.x + 18, Common.CapsY(b.y + 22, 22, kT), 22, Ui.kSilver, kT);
                Common.DrawText(lostCount > 1 ? "Rebranchez-les : chacune retrouve son joueur. Ou reprenez sans elles."
                                : "Rebranchez-la : elle retrouve son joueur. Ou reprenez le combat sans elle.",
                                b.x + 18, Common.CapsY(b.y + 50, 17, kB), 17, new Color32(250, 218, 200, 255), kB);
            }

            Ui.Caps("TOUCHES", 64, 689, 11, 0.24f, Ui.kMist);  // whose keys the list shows; what the buttons do here
            string k0 = Controls.DeviceName(KeysChoice(0)), k1 = Controls.DeviceName(KeysChoice(1));
            for (int k = 0; k < 2; ++k)
            {
                URect r = KeysRect(k, k0, k1);
                bool on = keysDevice == KeysChoice(k);
                Ui.Fill(r, on ? Ui.kSilver : Ui.Hovered(r) ? Rl.WithAlpha(Ui.kSilver, 0.2f) : Ui.kNightUp);
                Common.DrawText(k == 0 ? k0 : k1, r.x + 12, Common.CapsY(r.y + 15, 15, kT), 15, on ? Ui.kNight : Ui.kMist, kT);
            }
            bool padUi = Controls.PadPrompts();
            Controls.PadFamily fam = Controls.PromptFamily();
            float rx = Rl.kScreenW - 40;
            void Hint(string text, Action keys)
            {
                rx -= Common.TextWidth(text, 14, kB);
                Common.DrawText(text, rx, Common.CapsY(689, 14, kB), 14, Ui.kMist, kB);
                rx -= 6;
                keys();
                rx -= 18;
            }
            Hint("Reprendre", () =>
            {
                if (padUi) rx -= Ui.PadGlyph(Controls.PadButton.Start, rx - Ui.PadGlyphWidth(Controls.PadButton.Start, 22, fam), 678, 22, fam);
                else rx -= Ui.Keycap("Échap", rx - Ui.KeycapWidth("Échap", 22), 678, 22);
            });
            Hint("Onglet", () =>
            {
                if (padUi)
                {
                    rx -= Ui.PadGlyph(Controls.PadButton.RB, rx - Ui.PadGlyphWidth(Controls.PadButton.RB, 22, fam), 678, 22, fam) + 4;
                    rx -= Ui.PadGlyph(Controls.PadButton.LB, rx - Ui.PadGlyphWidth(Controls.PadButton.LB, 22, fam), 678, 22, fam);
                }
                else
                {
                    string kr = KeyLabel(Controls.kKeyboard1, Controls.Action.Right), kl = KeyLabel(Controls.kKeyboard1, Controls.Action.Left);
                    rx -= Ui.Keycap(kr, rx - Ui.KeycapWidth(kr, 22), 678, 22) + 4;
                    rx -= Ui.Keycap(kl, rx - Ui.KeycapWidth(kl, 22), 678, 22);
                }
            });
        }

        void DrawMoveList(Fighter f)
        {
            CharacterDef d = f.def;
            URect P = kPanel;
            Color32 aura = Ui.AuraColor(d.hero);
            Ui.Fill(P, Rl.WithAlpha(Ui.kNight, 0.94f));
            Rl.DrawRectangleLinesEx(P.x, P.y, P.width, P.height, 1, Rl.WithAlpha(Ui.kSilver, 0.12f));
            Ui.Fill(new URect(P.x, P.y, P.width, 3), aura);
            float x = P.x + 26, y = P.y + 22, w = P.width - 52;
            var fc = new Vector2(x + 32, y + 32);
            Rl.DrawCircleV(fc, 32, aura);
            Rl.DrawCircleV(fc, 30, Common.MixColor(aura, Ui.kNightUp, 0.55f));
            Ui.DrawArtDisc(d, fc, 30);
            Ui.Caps("LISTE DES COUPS", x + 80, y + 9, 11, 0.24f, Ui.kBlue);
            string who = "N° " + d.id.Substring(1) + " · " + Common.Nick(d).ToUpperInvariant();
            float ns = 34;
            while (ns > 16 && Ui.BigWidth(who, ns, Ui.Face.Cond) > w - 80) ns -= 1;
            Ui.Big(who, x + 80, y + 32 - 0.42f * ns, ns, Ui.Face.Cond, Rl.WHITE, 0.84f, 0.0f, 0.0f, Ui.kNight);
            var (art, style) = Fiche(d);
            string meta = art + (style.Length == 0 ? "" : " · " + style) + (d.forms.Count > 0 ? " · Transformation T" + d.id.Substring(1) : "");
            Common.DrawText(meta, x + 80, Common.CapsY(y + 55, 14, kB), 14, Ui.kMist, kB);
            for (int t = 0; t < 3; ++t)  // the three kits: bare hands, weapon A, weapon B
            {
                URect r = TabRect(t);
                bool on = t == listTab, hot = Ui.Hovered(r);
                Ui.Fill(r, on ? Ui.kNightUp : Rl.WithAlpha(Ui.kNightUp, hot ? 0.8f : 0.45f));
                Rl.DrawRectangleLinesEx(r.x, r.y, r.width, r.height, 1, Rl.WithAlpha(Ui.kSilver, on ? 0.6f : 0.12f));
                if (on) Ui.Fill(new URect(r.x, r.y + r.height - 3, r.width, 3), Ui.kBlue);
                var ic = new Vector2(r.x + 25, r.y + 23);
                if (t == 0) Ui.Diamond(ic, 7, Rl.WHITE);
                else Render.DrawWeaponIcon(d, t - 1, ic, 30);
                string sub = t == 0 ? "Sans arme" : t == 1 ? "Arme A" : "Arme B";
                Common.DrawText(sub, r.x + 46, Common.CapsY(r.y + 15, 15, kU), 15, on ? Ui.kBlue : Ui.kDim, kU);
                string label = t == 0 ? "MAINS NUES" : d.weapons[t - 1].name.ToUpperInvariant();
                float ls = 18.5f;
                while (ls > 11 && Ui.CapsWidth(label, ls * 0.8f, 0.06f) > r.width - 54) ls -= 0.5f;
                Ui.Caps(label, r.x + 46, r.y + 32, ls * 0.8f, 0.06f, on ? Rl.WHITE : Ui.kMist);
                if (t == f.weapon + 1)
                {
                    float cw = Ui.TrackedWidth("EN MAIN", 11, 0.08f) + 10;
                    Ui.Fill(new URect(r.x + r.width - 6 - cw, r.y + 5, cw, 15), Ui.kBlue);
                    Ui.Tracked("EN MAIN", r.x + r.width - 1 - cw, Common.CapsY(r.y + 12.5f, 11, kT), 11, 0.08f, Ui.kNight);
                }
            }
            int kit = listTab;
            KitText tx = KitTextFor(d, kit);
            string caption = kit == 0 ? "Sans arme : " + art + "." : d.weapons[kit - 1].desc + ".";
            if (kit == 0 && d.forms.Count > 0) caption += " L'ultime déclenche la transformation.";
            Common.DrawText(caption, x, Common.CapsY(y + 146, 18, kU), 18, Ui.kMist, kU);
            int dev = keysDevice >= 0 ? keysDevice : Controls.kKeyboard1;
            bool pad = dev >= Controls.kPad1;
            float ry = y + 164;
            for (int row = 0; row < 6; ++row)  // the combo, the four skills, the ultimate
            {
                bool ult = row == 5;
                int id = row == 0 ? MoveId.Jab : ult ? MoveId.FinalSmash : MoveId.NSpecial + row - 1;
                MoveDef mv = KitMove(d, kit, id);
                string name = row == 0 ? "Enchaînement" : ult && tx != null ? tx.ultName : mv.name;
                string desc = tx == null ? "" : row == 0 ? tx.combo : ult ? tx.ultDesc : tx.skills[row - 1];
                List<string> lines = Wrap(desc, w - 24 - 128 - 14, 18);
                float h = MathF.Max(56, 12 + 26 + lines.Count * 18.5f + 6);
                var r = new URect(x, ry, w, h);
                if (ult)
                {
                    Rl.Quad4(new Vector2(r.x, r.y), new Vector2(r.x + r.width * 0.8f, r.y), new Vector2(r.x + r.width * 0.8f, r.y + r.height), new Vector2(r.x, r.y + r.height),
                             Rl.WithAlpha(Ui.kBlue, 0.18f), Rl.WithAlpha(Ui.kBlue, 0.0f), Rl.WithAlpha(Ui.kBlue, 0.0f), Rl.WithAlpha(Ui.kBlue, 0.18f));
                    Ui.Fill(new URect(r.x, r.y, 3, r.height), Ui.kBlue);
                }
                else Ui.Fill(new URect(r.x, r.y + r.height - 1, r.width, 1), Rl.WithAlpha(Ui.kSilver, 0.08f));
                float kx = r.x + 12, kh = 30, ky = r.y + (r.height - kh) * 0.5f;
                if (row >= 2 && row <= 4)
                {
                    kx += ArrowKey(row - 2, kx, ky, kh) + 4;
                    Common.DrawText("+", kx + 2, Common.CapsY(ky + kh * 0.5f, 18, kT), 18, Ui.kDim, kT);
                    kx += Common.TextWidth("+", 18, kT) + 8;
                }
                Controls.Action action = row == 0 ? Controls.Action.Attack : ult ? Controls.Action.Ultimate : Controls.Action.Special;
                kx += Ui.ActionPrompt(dev, action, kx, ky, kh, ult);
                if (row == 0) Common.DrawText("×3", kx + 6, Common.CapsY(ky + kh * 0.5f, 17, kT), 17, Ui.kBlue, kT);
                float nx = r.x + 12 + 128 + 14, ny = r.y + 6;
                Common.DrawText(name, nx, Common.CapsY(ny + 13, 23, kU), 23, ult ? Ui.kBlue : Ui.kSilver, kU);
                if (ult)
                {
                    float cx = nx + Common.TextWidth(name, 23, kU) + 10, cw = 20 + Ui.TrackedWidth("APRÈS LA CLASH ORB", 11, 0.1f) + 8;
                    var chip = new URect(cx, ny + 4, cw, 18);
                    Rl.DrawRectangleLinesEx(chip.x, chip.y, chip.width, chip.height, 1, Rl.WithAlpha(Ui.kBlue, 0.6f));
                    Render.DrawClashOrb(new Vector2(chip.x + 10, chip.y + 9), 5, time, 0);
                    Ui.Tracked("APRÈS LA CLASH ORB", chip.x + 20, Common.CapsY(chip.y + 9, 11, kT), 11, 0.1f, Ui.kBlue);
                }
                ny += 30;
                foreach (string l in lines)
                {
                    Common.DrawText(l, nx, Common.CapsY(ny + 7, 18, kU), 18, Ui.kMist, kU);
                    ny += 18.5f;
                }
                ry += h;
            }
            float by = P.y + P.height - 22 - 8;
            string dirs = pad ? "Directions : stick gauche · côté = gauche ou droite"
                : "Directions : " + KeyLabel(dev, Controls.Action.Up) + " " + KeyLabel(dev, Controls.Action.Left) + " " + KeyLabel(dev, Controls.Action.Down) + " " +
                  KeyLabel(dev, Controls.Action.Right) + " · côté = gauche ou droite";
            Common.DrawText(dirs, x, Common.CapsY(by, 17, kU), 17, Ui.kMist, kU);
            float gw = Ui.ActionPromptWidth(dev, Controls.Action.Weapon, 22);
            string take = "Prendre son arme :", hold = "maintenue 1 s";
            float hx = x + w - Common.TextWidth(hold, 17, kU);
            Common.DrawText(hold, hx, Common.CapsY(by, 17, kU), 17, Ui.kMist, kU);
            hx -= gw + 6;
            Ui.ActionPrompt(dev, Controls.Action.Weapon, hx, by - 11, 22);
            Common.DrawText(take, hx - 6 - Common.TextWidth(take, 17, kU), Common.CapsY(by, 17, kU), 17, Ui.kMist, kU);
        }
    }
}
