using System;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Game.Common;
using PadButton = ClashHorizon.Game.Controls.PadButton;
using URect = UnityEngine.Rect;

namespace ClashHorizon.Game
{
    // screen_title.cpp « Prestige »: the title (a trailer of hard cuts, the logo cut open on the blade, two fighters face to
    // face on the horizon, the call to start) on a 9 s loop.
    public sealed class TitleScreen
    {
        public enum Result { Stay, Menu, Quit }
        int frames;

        public Result Update(Controls.MenuNav nav)
        {
            ++frames;
            if (nav.confirm || nav.start || Ui.Clicked(new URect(0, 0, Rl.kScreenW, Rl.kScreenH)))
            {
                Audio.Play(Sfx.MenuSelect);
                return Result.Menu;
            }
            return nav.back ? Result.Quit : Result.Stay;
        }

        internal static Vector2 V(float x, float y) => new Vector2(x, y);

        // A fighter's idle in his own pixel art, every pixel `scale` square, its frame's bottom on `bottom`, its left on x.
        internal static void Figure(CharacterDef d, float t, float x, float bottom, float scale, bool flip, float alpha = 1.0f)
        {
            if (!FighterArt.ClipInfo(d, FighterArt.kSheetIdle, out int n, out _, out float fh, out float fps)) return;
            FighterArt.DrawClipPx(d, FighterArt.kSheetIdle, (int)MathF.Floor(t * fps) % Math.Max(1, n), x, bottom - fh * scale, scale, alpha, flip);
        }

        // A night plate with spaced small capitals at top y (right: x is its right end).
        static void Tag(string text, float x, float y, float size, float ls, Color32 col, bool right, float alpha)
        {
            float w = 18.0f + Ui.CapsWidth(text, size, ls) + ls * size, h = 10.0f + 1.088f * size, x0 = right ? x - w : x;
            Rl.DrawRectangleRec(x0, y, w, h, Rl.WithAlpha(Ui.kNight, alpha));
            Ui.Caps(text, x0 + 9, y + 5 + 0.534f * size, size, ls, Rl.WithAlpha(col, alpha));
        }

        // A trailer cut (u: % of the loop since it began, 0..5): its colour on one side of the blade, its name huge on the
        // other, its number and art, the fighter sliding in x4. shortcut: 5 cuts alternate the 2 shipped fighters; one each when more ship.
        static void DrawCut(int i, float u)
        {
            var d = Roster.All()[i % 2];
            var (fill, deep) = Ui.Flood(d.hero);
            bool nameLeft = i % 2 == 0;  // its colour on the right, the fighter facing left
            if (nameLeft)
            {
                Ui.Lean(700, 1600, fill);
                Ui.Lean(560, 700, deep);
                Ui.Lean(557, 561, Ui.kSilver);
            }
            else
            {
                Ui.Lean(-400, 580, fill, -Ui.kLean);
                Ui.Lean(580, 720, deep, -Ui.kLean);
                Ui.Lean(719, 723, Ui.kSilver, -Ui.kLean);
            }
            float inn = Ui.Seg(u, 0.0f, 1.6f), dx = u < 1.6f ? 140.0f * (1.0f - inn) : -18.0f * Ui.Seg(u, 1.6f, 5.0f);
            if (FighterArt.ClipInfo(d, FighterArt.kSheetIdle, out int n, out _, out float fh, out float fps))
                FighterArt.DrawClipPx(d, FighterArt.kSheetIdle, (int)MathF.Floor(u * 0.09f * fps) % Math.Max(1, n),
                                      (nameLeft ? 814 : 60) + (nameLeft ? dx : -dx), 720.0f - fh * 4.0f, 4.0f, 1.0f, nameLeft);
            string name = Nick(d).Split(' ')[0];
            float sc = u < 1.3f ? 1.18f - 0.18f * Ui.Seg(u, 0.0f, 1.3f) : 1.0f - 0.015f * Ui.Seg(u, 1.3f, 5.0f);
            float w = Ui.BigWidth(name, 230, Ui.Face.Cond), x = nameLeft ? 56.0f : Rl.kScreenW - 56.0f - w;
            Ui.Scaled(sc, nameLeft ? x : x + w, 437.0f + 0.7f * 0.84f * 230.0f,
                      () => Ui.Big(name, x, 437, 230, Ui.Face.Cond, Rl.WHITE, 0.84f, 0, 0, Ui.kNight));
            string lab = "N° " + d.id.Substring(1) + " · " + MatchScreen.Fiche(d).art.ToUpperInvariant();
            Tag(lab, nameLeft ? 62.0f : Rl.kScreenW - 62.0f, 410.0f + 10.0f * (1.0f - inn), 14, 0.3f, Ui.kSilver, !nameLeft, inn);
        }

        static readonly float[] kShakeT = { 35.6f, 36.0f, 36.5f, 37.0f, 37.6f, 38.3f };
        static readonly Vector2[] kShakeV = { V(0, 0), V(-8, 5), V(7, -5), V(-5, 3), V(3, -2), V(0, 0) };

        public void Draw()
        {
            float T = frames / 60.0f, p = T % 9.0f / 9.0f * 100.0f;  // p: % of the loop
            float Up(float a, float b) => Ui.Seg(p, a, b, 0.2f, 0.8f, 0.2f, 1.0f);
            Rl.DrawRectangle(0, 0, Rl.kScreenW, Rl.kScreenH, Ui.kNight);
            Vector2 sh = Vector2.zero;  // the hold, shaken as the logo is cut open
            for (int k = 0; k + 1 < kShakeT.Length; ++k)
                if (p >= kShakeT[k] && p < kShakeT[k + 1]) sh = Vector2.Lerp(kShakeV[k], kShakeV[k + 1], (p - kShakeT[k]) / (kShakeT[k + 1] - kShakeT[k]));
            Rl.PushMatrix(Matrix4x4.Translate(new Vector3(sh.x, sh.y, 0)));
            if (p >= 36.0f)  // the horizon line, from its middle
            {
                float k = Up(36.0f, 41.0f);
                Rl.DrawRectangleRec(640.0f - 640.0f * k, 652, 1280.0f * k, 1, Rl.WithAlpha(Ui.kSilver, 0.3f));
            }
            if (p >= 37.0f)  // the two fighters face to face, x3
            {
                float a = Up(37.0f, 42.0f), dy = 30.0f * (1.0f - a);
                Figure(Roster.All()[0], T, 70, 655 + dy, 3, false, a);
                Figure(Roster.All()[1], T, 838, 655 + dy, 3, true, a);
            }
            if (p >= 35.6f)
            {
                var inn = new Ui.LogoIn { cut = Ui.Seg(p, 35.6f, 38.4f), word = Up(38.6f, 42.5f), lines = Up(39.0f, 43.5f) };
                if (p >= 42.5f && p < 45.0f) { inn.starScale = 1.3f * Ui.Seg(p, 42.5f, 45.0f); inn.starRot = -90.0f + 100.0f * Ui.Seg(p, 42.5f, 45.0f); }
                else if (p >= 45.0f) { inn.starScale = 1.3f - 0.3f * Ui.Seg(p, 45.0f, 47.5f); inn.starRot = 10.0f * (1.0f - Ui.Seg(p, 45.0f, 47.5f)); }
                Ui.PrestigeLogo(280, 86, 0.6f, T, inn);
            }
            if (p >= 40.0f)
            {
                float a = Up(40.0f, 44.5f);
                const string tagline = "COMBAT DE PLATEFORME · 1 À 4 JOUEURS";
                Ui.Caps(tagline, (Rl.kScreenW - Ui.CapsWidth(tagline, 13, 0.34f)) * 0.5f, 362 + 0.534f * 13 + 14 * (1.0f - a), 13, 0.34f,
                        Rl.WithAlpha(Ui.kMist, a));
            }
            if (p >= 42.0f) DrawStart(T, p, Up(42.0f, 46.5f), Up(44.0f, 49.0f));
            Rl.PopMatrix();

            if (p < 3.3f)  // the blade crossing
            {
                float k = Ui.Seg(p, 0.0f, 2.2f, 0.7f, 0.0f, 0.2f, 1.0f), r = -12.0f * Mathf.Deg2Rad;
                Vector2 c = V(640, 359.5f), U = V(MathF.Cos(r), MathF.Sin(r)) * 700.0f * k, W = V(-MathF.Sin(r), MathF.Cos(r)) * 1.5f;
                Rl.Quad(c - U - W, c + U - W, c + U + W, c - U + W, Ui.kSilver);
            }
            for (int i = 0; i < 5; ++i)
            {
                float u = p - (0.30f + 0.45f * i) / 9.0f * 100.0f;
                if (u >= 0.0f && u < 5.0f) DrawCut(i, u);
            }
        }

        // The call to start: the blade's lean, its key, an arrow nudging on, a cyan line drawing under it; the version and F11.
        static void DrawStart(float T, float p, float a, float line)
        {
            const float h = 60.0f, cut = 13.0f;
            const string word = "COMMENCER";
            float dy = 14.0f * (1.0f - a);
            bool pad = Controls.PadPrompts();
            float kw = pad ? Ui.PadGlyphWidth(PadButton.A, 30, Controls.PromptFamily()) : 20.0f + Ui.CapsWidth("ENTRÉE", 11, 0.14f) + 1.54f;
            float tw = Ui.CapsWidth(word, 20, 0.24f) + 4.8f, w = 30.0f + kw + 18.0f + tw + 18.0f + 22.0f + 40.0f;
            float x = (Rl.kScreenW - w) * 0.5f, y = 532.0f + dy;
            Rl.Quad(V(x + cut, y), V(x + w, y), V(x + w - cut, y + h), V(x, y + h), Rl.WithAlpha(Ui.kSilver, a));
            float cx = x + 30.0f;
            if (pad) Ui.PadGlyph(PadButton.A, cx, y + (h - 30.0f) * 0.5f, 30, Controls.PromptFamily());
            else
            {
                Rl.DrawRectangleRec(cx, y + 16, kw, 28, Rl.WithAlpha(Ui.kNight, a));
                Ui.Caps("ENTRÉE", cx + 10, y + 30, 11, 0.14f, Rl.WithAlpha(Ui.kSilver, a));
            }
            cx += kw + 18.0f;
            Ui.Caps(word, cx, y + 30, 20, 0.24f, Rl.WithAlpha(Ui.kNight, a));
            cx += tw + 18.0f;
            float nudge = 3.0f - 3.0f * MathF.Cos(T * 2.0f * MathF.PI / 1.6f), k = 22.0f / 24.0f, ax = cx + nudge, ay = y + 30 - 12 * k;
            Color32 ink = Rl.WithAlpha(Ui.kNight, a);
            Rl.DrawLineEx(V(ax + 4 * k, ay + 12 * k), V(ax + 19 * k, ay + 12 * k), 2.4f * k, ink);
            Rl.DrawLineEx(V(ax + 13 * k, ay + 5.5f * k), V(ax + 19.5f * k, ay + 12 * k), 2.4f * k, ink);
            Rl.DrawLineEx(V(ax + 19.5f * k, ay + 12 * k), V(ax + 13 * k, ay + 18.5f * k), 2.4f * k, ink);
            if (p >= 44.0f) Rl.DrawRectangleRec(x, y + h + 7, (w - cut) * line, 4, Rl.WithAlpha(Ui.kBlue, a));
            Color32 mist = Rl.WithAlpha(Ui.kMist, a);
            DrawText("Version " + Application.version + " · bêta", 24, 682 + dy, 12, mist, FontKind.Body);
            float fw = TextWidth("Plein écran", 12, FontKind.Body), fk = Ui.PKeyWidth("F11", PadButton.None, 24);
            DrawText("Plein écran", Rl.kScreenW - 24 - fk - 8 - fw, 682 + dy, 12, mist, FontKind.Body);
            Ui.PKey("F11", PadButton.None, Rl.kScreenW - 24 - fk, 676 + dy, 24, false, a);
        }
    }

    // screen_title.cpp drawMainMenu: the four ways to play as big as a scoreboard (the chosen one huge, the others hollow),
    // the other four as small buttons, Hakuen on his colour on the right.
    public sealed class MainMenuScreen
    {
        public const int kPlay = 0, kVersus = 1, kTraining = 2, kFighters = 4, kArenas = 5, kOptions = 6, kQuit = 7;
        const int kBig = 4;
        // shortcut: the gallery, arenas and options say « not yet » until their screens are ported (P4)
        static readonly (string label, string tag, string desc, string tip, bool ready)[] kItems =
        {
            ("JOUER", "1 JOUEUR", "Un combat contre l'ordinateur : choisis ton combattant et ton arène.",
             "Casse la Clash Orb : c'est la seule façon d'obtenir ton ultime.", true),
            ("VERSUS", "2 À 4", "De 2 à 4 joueurs sur la même machine, en équipes ou chacun pour soi.",
             "Clavier 1, clavier 2 et manettes : jusqu'à 4 joueurs.", true),
            ("ENTRAÎNEMENT", "LIBRE", "Vies infinies, mannequin réglable en pause.", "Zones de coup visibles avec la touche F1.", true),
            ("EN LIGNE", "BIENTÔT", "Le jeu en ligne arrive dans une prochaine version.", "Le jeu en ligne arrive plus tard.", false),
            ("PERSONNAGES", "", "La galerie des combattants : leur style, leurs armes, leurs compétences.",
             "Les deux armes de chacun tombent sur l'arène pendant le combat.", false),
            ("ARÈNES", "", "L'aperçu des arènes et de leurs plateformes ; ENTRÉE pour s'y entraîner.", "Chaque arène a ses propres plateformes.", false),
            ("OPTIONS", "", "Son, affichage, règles du jeu, touches et manettes.", "Plein écran : touche F11.", false),
            ("QUITTER", "", "Quitter Clash Horizon.", "À bientôt sur l'horizon.", true),
        };
        static readonly Icon[] kIcons = { Icon.Fighters, Icon.Arenas, Icon.Options, Icon.Quit };
        public int sel;
        int frames, changed, mark;

        public MainMenuScreen(int sel = 0) { this.sel = mark = sel; }

        static URect ItemRect(int i, int sel)
        {
            if (i >= kBig)
            {
                float x = 56.0f;
                for (int k = kBig; k < i; ++k) x += 54.3f + Ui.CapsWidth(kItems[k].label, 11, 0.12f) + 8.0f;  // 12 | icon 18 | 9 | label | 14
                return new URect(x, 598, 54.3f + Ui.CapsWidth(kItems[i].label, 11, 0.12f), 44);
            }
            float y = 146.0f;
            for (int k = 0; k < i; ++k) y += k == sel ? 200.0f : 78.0f;
            return new URect(40, y, 620, i == sel ? 190.0f : 78.0f);
        }

        // The item chosen this frame (confirm or a click), or -1.
        public int Update(Controls.MenuNav nav)
        {
            ++frames;
            int before = sel, n = kItems.Length;
            if (nav.up) sel = (sel + n - 1) % n;
            if (nav.down) sel = (sel + 1) % n;
            if (nav.back) sel = kQuit;
            for (int i = 0; i < n; ++i)
            {
                if (!Ui.Hovered(ItemRect(i, sel))) continue;
                if (Ui.MouseMoved) sel = i;
                if (Ui.MousePressed)
                {
                    sel = i;
                    return Activate(i);
                }
            }
            if (sel != before) Audio.Play(Sfx.MenuMove, 0.7f);
            return nav.confirm || nav.start ? Activate(sel) : -1;
        }

        static int Activate(int i)
        {
            if (!kItems[i].ready)
            {
                Audio.Play(Sfx.MenuBack);
                return -1;
            }
            Audio.Play(Sfx.MenuSelect);
            return i;
        }

        public void Draw(float t)
        {
            float T = frames / 60.0f;
            float In(float delay, float len, float x1 = 0.2f, float y1 = 0.9f, float x2 = 0.1f) => Ui.Seg(T, delay, delay + len, x1, y1, x2, 1.0f);
            Vector2 V(float x, float y) => new Vector2(x, y);
            const FontKind B = FontKind.Body;
            Rl.DrawRectangle(0, 0, Rl.kScreenW, Rl.kScreenH, Ui.kNight);
            if (mark != sel)  // the chosen one lands again on each change
            {
                mark = sel;
                changed = frames;
            }
            float re = changed > 0 ? (frames - changed) / 60.0f : T;

            // Hakuen's colour takes the right side, cut by the blade; his name scrolls in it, tone on tone.
            // shortcut: the name is clipped square, then the deep band covers its left (Rl has no slanted clip), so it starts at the band.
            var hk = Roster.All()[0];
            var (fill, deep) = Ui.Flood(hk.hero);
            float ox = 560.0f * (1.0f - In(0.0f, 0.45f));
            Ui.Lean(820 + ox, 1700 + ox, fill);
            const string word = "HAKUEN ";
            float ww = Ui.BigWidth(word, 300, Ui.Face.Cond);
            Rl.BeginScissorMode((int)(820 + ox), 0, 4000, Rl.kScreenH);
            for (int row = 0; row < 2; ++row)
            {
                float off = t * 3.0f * ww / (row == 0 ? 34.0f : 46.0f) % (3.0f * ww), x0 = row == 0 ? -off : -3.0f * ww + off;
                for (int k = 0; k < 6; ++k)
                    Ui.Big(word, x0 + k * ww + ox, row == 0 ? 28.0f : 300.0f, 300, Ui.Face.Cond, fill, 0.84f, 0, 2.0f, Rl.WithAlpha(Ui.kNight, 0.18f));
            }
            Rl.EndScissorMode();
            Ui.Lean(820 + ox, 960 + ox, deep);
            Ui.Lean(817 + ox, 821 + ox, Ui.kSilver);
            float fa = In(0.12f, 0.6f);
            TitleScreen.Figure(hk, T, 900 + 90.0f * (1.0f - fa), 720, 4, true, fa);

            {  // « Nouveau combattant »
                float a = In(0.3f, 0.4f, 0.2f, 0.8f, 0.2f), dy = 12.0f * (1.0f - a);
                float tw = 18.0f + Ui.CapsWidth("NOUVEAU COMBATTANT", 12, 0.3f) + 3.6f;
                Rl.DrawRectangleRec(700, 538 + dy, tw, 10.0f + 1.088f * 12, Rl.WithAlpha(fill, a));
                Ui.Caps("NOUVEAU COMBATTANT", 709, 538 + dy + 5 + 0.534f * 12, 12, 0.3f, Rl.WithAlpha(Ui.kNight, a));
                var (art, style) = MatchScreen.Fiche(hk);
                string sub = art + " · " + style;
                float py = 538 + dy + 23.06f + 6, nw = Ui.BigWidth("HAKUEN", 96, Ui.Face.Cond);
                float pw = 16 + MathF.Max(nw, TextWidth(sub, 15, B)) + 26, ph = 10 + 0.84f * 96 + 6 + 18.15f + 8;
                Rl.Quad(V(700, py), V(700 + pw, py), V(700 + pw - 22, py + ph), V(700, py + ph), Rl.WithAlpha(Ui.kNight, a));
                Ui.Big("HAKUEN", 716, py + 10, 96, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, a), 0.84f, 0, 0, Ui.kNight);
                DrawText(sub, 716, py + 10 + 0.84f * 96 + 6, 15, Rl.WithAlpha(Ui.kMist, a), B);
            }
            {  // the logo, small; the tip of the chosen way
                float a = In(0.0f, 0.4f, 0.2f, 0.8f, 0.2f);
                Rl.PushMatrix(Matrix4x4.Translate(new Vector3(0, 12.0f * (1.0f - a), 0)));
                Ui.PrestigeLogo(56, 30, 0.2f, t, Ui.LogoIn.Done);
                Rl.PopMatrix();
                float b = In(0.4f, 0.4f, 0.2f, 0.8f, 0.2f), dy = 12.0f * (1.0f - b);
                Ui.Caps("ASTUCE", 306, 50 + dy + 0.534f * 11, 11, 0.22f, Rl.WithAlpha(Ui.kBlue, b));
                DrawText(kItems[sel].tip, 306, 50 + dy + 11.97f + 6 + 1.33f, 14, Rl.WithAlpha(Ui.kMist, b), B);
            }

            for (int i = 0; i < kBig; ++i)  // the four ways to play, as big as a scoreboard
            {
                var it = kItems[i];
                var r = ItemRect(i, sel);
                float a = In(0.06f + 0.06f * i, 0.34f), ox2 = -56.0f * (1.0f - a);
                string num = (i + 1).ToString("00");
                bool chosen = i == sel, hover = !chosen && Ui.Hovered(r);
                float size = chosen ? 170.0f : 92.0f, box = 0.84f * size, bottom = r.y + box;
                Color32 dim = it.ready ? Ui.kMist : Ui.kDim;
                float x = 56.0f + ox2;
                Ui.Caps(num, x, bottom - (chosen ? 24 : 10) - 14.14f + 0.534f * 13, 13, 0.16f, Rl.WithAlpha(chosen ? Ui.kBlue : dim, a));
                x += Ui.CapsWidth(num, 13, 0.16f) + 2.08f + 16.0f;
                float lx = x;
                if (chosen)
                {
                    if (re >= 0.1f)  // it lands a little big, then settles
                    {
                        float u = (re - 0.1f) / 0.5f, k = u < 0.3f ? Ui.Seg(u, 0.0f, 0.3f) : 1.0f;
                        float sc = u < 0.3f ? 1.12f - 0.12f * k : 1.0f, al = u < 0.3f ? k : 1.0f;
                        Ui.Scaled(sc, lx, r.y + 0.8f * box,
                                  () => Ui.Big(it.label, lx, r.y, size, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, al * a), 0.84f, 0, 0, Ui.kNight));
                    }
                    float m = Ui.Seg(re, 0.18f, 0.58f), mh = 126.0f * m, my = r.y + 4 + 126.0f;  // the cyan mark, growing up
                    Rl.Quad(V(22 + Ui.kLean * mh, my - mh), V(32 + Ui.kLean * mh, my - mh), V(32, my), V(22, my), Ui.kBlue);
                    DrawText(it.desc, 104 + ox2, r.y + 160, 16, Rl.WithAlpha(Ui.kSilver, a), B);
                }
                else  // shortcut: hollow = night letters ringed in the colour (they lie on the night), not a true outline (P7)
                    Ui.Big(it.label, lx, r.y, size, Ui.Face.Cond, Rl.WithAlpha(Ui.kNight, a), 0.84f, 0, 2.0f, Rl.WithAlpha(hover ? Ui.kSilver : dim, a));
                x += Ui.BigWidth(it.label, size, Ui.Face.Cond) + 16.0f + (chosen ? 6.0f : 0.0f);
                if (it.tag != "")
                    Ui.Caps(it.tag, x, bottom - (chosen ? 24 : 12) - 11.97f + 0.534f * 11, 11, 0.18f,
                            Rl.WithAlpha(chosen ? Ui.kBlue : it.ready ? Ui.kMist : new Color32(127, 139, 174, 255), a));
            }
            {  // the other four, small buttons
                float a = In(0.36f, 0.4f, 0.2f, 0.8f, 0.2f), dy = 12.0f * (1.0f - a);
                for (int i = kBig; i < kItems.Length; ++i)
                {
                    var r = ItemRect(i, sel);
                    r.y += dy;
                    bool chosen = i == sel;
                    Color32 ink = chosen ? Ui.kNight : Ui.kSilver;
                    if (chosen) Rl.DrawRectangleRec(r.x, r.y, r.width, r.height, Rl.WithAlpha(Ui.kSilver, a));
                    else
                    {
                        if (Ui.Hovered(r)) Rl.DrawRectangleRec(r.x, r.y, r.width, r.height, Rl.WithAlpha(Ui.kSilver, 0.08f * a));
                        Rl.DrawRectangleLinesEx(r.x, r.y, r.width, r.height, 1, Rl.WithAlpha(new Color32(214, 226, 255, 255), 0.2f * a));  // (square corners)
                    }
                    Ui.DrawIcon(kIcons[i - kBig], V(r.x + 21, r.y + 22), 18, Rl.WithAlpha(ink, a), 1.35f);
                    Ui.Caps(kItems[i].label, r.x + 39, r.y + 22, 11, 0.12f, Rl.WithAlpha(ink, a));
                }
                if (sel >= kBig) DrawText(kItems[sel].desc, 56, 556 + dy, 16, Rl.WithAlpha(Ui.kSilver, a), B);
            }
            {  // the hints and the version
                float a = In(0.44f, 0.4f, 0.2f, 0.8f, 0.2f), y = 654.0f + 12.0f * (1.0f - a), x = 58.0f;
                Color32 mist = Rl.WithAlpha(Ui.kMist, a);
                void Hint(string key, PadButton b, string label)
                {
                    x += Ui.PKey(key, b, x, y, 22, false, a) + 8.0f;
                    DrawText(label, x, y + 11 - 0.605f * 12, 12, mist, B);
                    x += TextWidth(label, 12, B) + 18.0f;
                }
                Hint("↑ ↓", PadButton.None, "Choisir");
                Hint("ENTRÉE", PadButton.A, "Valider");
                Hint("ÉCHAP", PadButton.B, "Quitter");
                DrawText("Version " + Application.version, x + 8, y + 11 - 0.605f * 12, 12, mist, B);
            }
        }
    }
}
