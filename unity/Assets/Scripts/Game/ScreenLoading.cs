using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Game.Common;

namespace ClashHorizon.Game
{
    // screen_loading.cpp « Prestige »: the launch screen. Every shipped fighter's clips and every effect are loaded while the
    // word CHARGEMENT fills, so nothing is decoded in the middle of a fight. The logo top left, the night raised on the right
    // with a tip. shortcut: the arenas' pictures still load on first use; add them here if an arena's first frame hitches.
    public sealed class LoadingScreen
    {
        const float kBudget = 1.0f / 90.0f;  // seconds of loading per frame: the word keeps filling
        const int kOutroFrames = 30;         // « PRÊT » holds, then the title
        static readonly Color32 kRim = new Color32(214, 226, 255, 255);
        static readonly string[] kTips =  // only what the game really does
        {
            "Casse la Clash Orb : c'est la seule façon d'obtenir ton ultime.",
            "Les armes tombent sur l'arène : reste dessus et maintiens la touche Arme 1 s pour la prendre.",
            "Avec tes deux armes, la touche Arme passe de l'une à l'autre, sans attendre.",
            "Attaque et Spéciale ensemble : une attaque smash. Sur une manette, le stick droit aussi.",
            "Paramètres, Commandes : choisis ton clavier ou ta manette, puis change ses touches.",
            "Manette PlayStation vue comme une Xbox (Steam Input) ? Paramètres, Commandes : PS4 ou PS5.",
            "F11 : plein écran ou fenêtre, à tout moment.",
        };

        // kind 0: a fighter, 1: an effect; item 0, the shaders, has nothing to do (Rl's one material is up with the first frame)
        readonly List<(int kind, Action load)> items = new List<(int, Action)> { (-1, () => { }) };
        public int tip, next;
        int frames, doneAt = -1;

        public LoadingScreen(int shipped, int tip = -1)
        {
            var r = Roster.All();
            for (int i = 0; i < Math.Min(shipped, r.Count); ++i)
            {
                var h = r[i].hero;
                items.Add((0, () => FighterArt.Preload(h)));
            }
            foreach (string name in FxArt.Keys()) items.Add((1, () => FxArt.Preload(name)));
            this.tip = tip >= 0 ? tip % kTips.Length : (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() % kTips.Length);
        }

        public int Count => items.Count;

        // true: on to the title
        public bool Update(bool nextTip)
        {
            ++frames;
            if (nextTip) tip = (tip + 1) % kTips.Length;
            if (next >= items.Count)
            {
                if (doneAt < 0) doneAt = frames;
                return frames - doneAt >= kOutroFrames;
            }
            float t0 = Time.realtimeSinceStartup;
            do items[next++].load();
            while (next < items.Count && Time.realtimeSinceStartup - t0 < kBudget);
            return false;
        }

        // The outline of display type: its copies in the line colour, then the type filled with what is under it.
        // shortcut: the copies stack their alpha, so each is thinned to a fourth of the look; an SDF font material would be exact.
        static void Hollow(string s, float x, float top, float em, Color32 under, Color32 line)
        {
            var thin = Rl.WithAlpha(line, 1.0f - MathF.Pow(1.0f - line.a / 255.0f, 0.25f));
            Ui.Big(s, x, top, em, Ui.Face.Cond, under, 0.84f, 0.0f, 3.0f, thin);
        }

        public void Draw(float t)
        {
            const FontKind B = FontKind.Body;
            float sec = frames / 60.0f;
            int n = items.Count, loaded = Math.Min(next, n);
            float p = (float)loaded / n;
            float outro = doneAt < 0 ? 0.0f : Math.Clamp((frames - doneAt - 12) / (float)(kOutroFrames - 12), 0.0f, 1.0f);
            float Up(float delay) => Ui.Seg(sec, delay, delay + 0.5f, 0.2f, 0.8f, 0.2f);  // .ld-up: fades in, rising
            Rl.DrawRectangleRec(0, 0, Rl.kScreenW, Rl.kScreenH, Ui.kNight);

            // The night raised on the right, cut at the 12° blade, « CLASH HORIZON » drifting hollow in it.
            // shortcut: each line is clipped square at the blade's x on its top, not along the blade (Rl has no slanted clip).
            float dx = 480.0f * (1.0f - Ui.Seg(sec, 0.0f, 0.6f));
            Ui.Lean(930 + dx, 1500 + dx, Ui.kNightUp);
            const string echo = "CLASH HORIZON CLASH HORIZON CLASH HORIZON CLASH HORIZON ";
            float half = Ui.BigWidth(echo, 220, Ui.Face.Cond) * 0.5f;  // a loop: half of it, two names
            float x1 = -half * (t / 40.0f % 1.0f), x2 = -half * (1.0f - t / 56.0f % 1.0f);
            foreach (var (ex, ey) in new[] { (x1, 40.0f), (x2, 300.0f) })
            {
                int cx = (int)(930 + dx - Ui.kLean * ey);
                Rl.BeginScissorMode(cx, 0, Math.Max(0, Rl.kScreenW - cx), Rl.kScreenH);
                Hollow(echo, ex + dx, ey, 220, Ui.kNightUp, Rl.WithAlpha(kRim, 0.07f));
                Rl.EndScissorMode();
            }
            Ui.Lean(926 + dx, 930 + dx, Ui.kSilver);

            // The logo, as on the main menu, top left
            float a = Up(0.0f);
            var inn = Ui.LogoIn.Done;
            (inn.word, inn.lines, inn.cut) = (a, a, Ui.Seg(sec, 0.0f, 0.6f));
            Ui.PrestigeLogo(-48, 24 + 14.0f * (1.0f - a), 0.42f, t, inn);

            // The tip, on the night raised
            a = Up(0.4f);
            float y = 470 + 14.0f * (1.0f - a);
            Ui.Caps("ASTUCE", 868, y + 0.534f * 11, 11, 0.22f, Rl.WithAlpha(Ui.kBlue, a));
            float ty = y + 11.97f + 8;
            foreach (string line in MatchScreen.Wrap(kTips[tip], 370, 15, B))
            {
                DrawText(line, 868, ty + (21.75f - 1.2109f * 15) * 0.5f, 15, Rl.WithAlpha(Ui.kSilver, a), B);  // 1.45
                ty += 21.75f;
            }
            float ky = ty + 8 + 6 + 12;  // the gap, the key row's margin, half the key
            float kw = Controls.PadPrompts() ? Ui.PadGlyph(Controls.PadButton.A, 868, ky - 11, 22, Controls.PromptFamily())
                                             : Ui.PKey("ENTRÉE", Controls.PadButton.None, 868, ky - 12, 24, false, a);
            DrawText("Astuce suivante", 868 + kw + 8, CapsY(ky, 12, B), 12, Rl.WithAlpha(Ui.kMist, a), B);

            // The word fills as the game loads; the cyan head is where it is
            a = Up(0.15f);
            y = 438 + 14.0f * (1.0f - a);
            float w = Ui.BigWidth("CHARGEMENT", 120, Ui.Face.Cond) * p;
            Hollow("CHARGEMENT", 52, y, 120, Ui.kNight, Rl.WithAlpha(Ui.kMist, 0.55f * a));
            if (w > 0.5f)
            {
                Rl.BeginScissorMode(52, (int)(y - 20), (int)MathF.Ceiling(w), 140);
                Ui.Big("CHARGEMENT", 52, y, 120, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, a), 0.84f, 0.0f, 0.0f, default);
                Rl.EndScissorMode();
            }
            if (p < 1.0f)  // skewed 12°, 8 x 112, 6 px after the fill
            {
                float hx = 52 + w + 6, k = 56.0f * Ui.kLean;
                Rl.Quad(new Vector2(hx + k, y - 6), new Vector2(hx + 8 + k, y - 6), new Vector2(hx + 8 - k, y + 106), new Vector2(hx - k, y + 106),
                        Rl.WithAlpha(Ui.kBlue, a));
            }

            // What is loading, how many, how far; the bar under it
            a = Up(0.25f);
            float dy = 14.0f * (1.0f - a), bs = 592 + dy;  // the line's baseline: the 40 px percentage's
            string step = loaded >= n ? "PRÊT" : loaded <= 1 ? "SHADERS" : items[loaded].kind == 0 ? "COMBATTANTS" : "EFFETS";
            Ui.Caps(step, 56, bs - 3.77f, 11, 0.24f, Rl.WithAlpha(Ui.kBlue, a));
            Ui.Exo($"{loaded} / {n}", 56 + Ui.CapsWidth(step, 11, 0.24f) + 2.64f + 12, bs, 16, Rl.WithAlpha(Ui.kMist, a));
            string pct = ((int)(p * 100.0f + 0.5f)).ToString();
            float sw = Ui.ExoWidth(" %", 22);
            Ui.Exo(" %", 660 - sw, bs, 22, Rl.WithAlpha(Ui.kSilver, a));
            Ui.Exo(pct, 660 - sw - Ui.ExoWidth(pct, 40), bs, 40, Rl.WithAlpha(Ui.kSilver, a));
            float by = 604 + dy, fx = 56 + 604 * p, kb = 8.5f * Ui.kLean;
            Rl.DrawRectangleRec(56, by, 604, 3, Rl.WithAlpha(kRim, 0.14f * a));
            Rl.DrawRectangleRec(56, by, fx - 56, 3, Rl.WithAlpha(Ui.kBlue, a));
            Rl.Quad(new Vector2(fx - 2 + kb, by - 7), new Vector2(fx + 2 + kb, by - 7), new Vector2(fx + 2 - kb, by + 10), new Vector2(fx - 2 - kb, by + 10),
                    Rl.WithAlpha(Ui.kSilver, a));

            a = Up(0.35f);
            DrawText("Une seule fois au lancement : ensuite, plus rien ne se charge pendant les combats.", 56, 640 + 14.0f * (1.0f - a), 13,
                     Rl.WithAlpha(Ui.kMist, a), B);
            if (outro > 0.0f) Rl.DrawRectangleRec(0, 0, Rl.kScreenW, Rl.kScreenH, Rl.WithAlpha(Ui.kNight, outro));
        }
    }
}
