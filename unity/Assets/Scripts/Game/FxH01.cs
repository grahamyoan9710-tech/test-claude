using System.Collections.Generic;
using ClashHorizon.Core;
using static ClashHorizon.Core.MathUtil;
using static ClashHorizon.Core.MoveId;

namespace ClashHorizon.Game
{
    // Hakuen's katana skills and ultimate (Blender: tools/blender/h01_skills_vfx.py), where and when the approved previews
    // show them. Places are pixels of his clips from his feet (156 to his height); the sheets are drawn at that scale too.
    public sealed partial class Fx
    {
        sealed class Cue1
        {
            public int move, from;
            public string name;
            public float x, up;
            public bool stays, ownClock, parried;  // left where it appears; plays on even while the move holds; only after a parry
        }

        static readonly Cue1[] kH01Cues =
        {
            new Cue1 { move = NSpecial, from = 8, name = "fente_eclat", x = 72, up = 102 },      // the draw flashes at the hand
            new Cue1 { move = NSpecial, from = 37, name = "fente_declic", x = 12, up = 82 },     // the click at the scabbard's mouth
            new Cue1 { move = SSpecial, from = 8, name = "ruee", x = -5, up = 77, stays = true }, // the cut along the dash, behind him
            new Cue1 { move = USpecial, from = 4, name = "spirale", x = -5, up = 77, stays = true },
            new Cue1 { move = DSpecial, from = 4, name = "presc_lueur", x = 28, up = 92, ownClock = true },   // the guard is ready
            new Cue1 { move = DSpecial, from = 22, name = "presc_lueur", x = 40, up = 103, ownClock = true },
            new Cue1 { move = DSpecial, from = 26, name = "presc_riposte", x = -5, up = 77, stays = true, parried = true },
        };
        const int kH01DuskFrom = 40, kH01DuskTo = 104;  // his ultimate greys the stage from his return to the last cuts

        static bool H01Katana(Fighter f) => f.def.hero == Hero.H01 && f.weapon == 0 && f.CurrentMove() != null;
        // His Ruee, ultimate and Pas-éclair (UAir, air combos) clips draw their own vanish (a blank picture just before the
        // teleport): no fade on top.
        public static bool DrawsItsVanish(Fighter f) => H01Katana(f) && (f.move == SSpecial || f.move == FinalSmash || f.move == UAir);
        static float H01Px(Fighter f) => f.Height() / 156.0f;

        SpriteFx H01Fx(string name, Vec2 at, Fighter f)
        {
            var s = new SpriteFx { name = "pfx_h01_" + name, pos = at, size = H01Px(f), flip = f.facing < 0 };
            if (FxArt.InfoOf(s.name) != null) sprites.Add(s);
            return s;
        }

        // His skill's effects, as its frames come (a parry jumps the guard to its riposte). They keep the move's clock, so
        // a hit pause holds them with him; the crepuscule's click (its picture 19) lands on the launch (frame 82).
        void H01Cues(Fighter f, int i, (int move, int frame) was)
        {
            if (!H01Katana(f)) return;
            bool fresh = f.move != was.move || f.moveFrame < was.frame;
            bool Now(int frame) => f.moveFrame >= frame && (fresh || was.frame < frame);
            float px = H01Px(f);
            foreach (var c in kH01Cues)
            {
                if (c.move != f.move || !Now(c.from) || (c.parried && !f.counterTriggered)) continue;
                var off = new Vec2(c.x, -c.up) * px;
                var s = H01Fx(c.name, f.pos + new Vec2(off.x * f.facing, off.y), f);
                if (!c.stays) { s.follow = i; s.off = off; s.front = true; }
                if (c.ownClock) continue;
                s.owner = i; s.move = c.move; s.from = c.from;
            }
            if (f.move == FinalSmash && Now(44))  // the web of cuts where the foe hangs, behind him
            {
                var md = f.CurrentMove();
                var s = H01Fx("crepuscule", f.Center() + new Vec2(md.holdAt.x * f.facing, md.holdAt.y), f);
                s.owner = i; s.move = FinalSmash; s.from = 44;
            }
        }

        // A blow of these skills shows their own cuts, not the usual hit (the fente's projectile reports no attacker).
        static bool H01SkillHit(List<Fighter> F, GameEvent e)
        {
            int by = e.a >= 0 ? e.a : e.b >= 0 ? F[e.b].lastHitBy : -1;
            if (by < 0 || by >= F.Count || !H01Katana(F[by])) return false;
            int mv = F[by].move;
            return e.a < 0 || mv == NSpecial || mv == SSpecial || mv == USpecial || mv == DSpecial || mv == FinalSmash;
        }

        // A parried blow: the guard's arcs on the blade (instead of the generic spark).
        bool H01Parry(List<Fighter> F, GameEvent e)
        {
            if (e.type != EvType.Counter || e.a < 0 || e.a >= F.Count || !H01Katana(F[e.a]) || F[e.a].move != DSpecial) return false;
            var f = F[e.a];
            H01Fx("presc_parade", f.pos + new Vec2(22.0f * f.facing, -92.0f) * H01Px(f), f);
            return true;
        }

        // The stage goes dark grey under his ultimate (the fighters and the cuts stay lit).
        void H01Dusk()
        {
            float k = 0.0f;
            foreach (var f in match.fighters)
                if (f.move == FinalSmash && H01Katana(f) && f.moveFrame < kH01DuskTo + 12)
                    k = Maxf(k, Clampf((f.moveFrame - kH01DuskFrom) / 8.0f, 0.0f, 1.0f) * Clampf((kH01DuskTo + 12 - f.moveFrame) / 12.0f, 0.0f, 1.0f));
            if (k > 0.0f) Rl.DrawRectangle(-5000, -5000, 10000, 10000, Rl.WithAlpha(new UnityEngine.Color32(14, 14, 20, 255), 0.55f * k));
        }
    }
}
