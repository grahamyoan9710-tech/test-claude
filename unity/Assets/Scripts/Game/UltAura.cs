using System;
using ClashHorizon.Core;
using UnityEngine;

namespace ClashHorizon.Game
{
    // The ultimate is won (yoyo, 28 Dec): the stage darkens, a shock wave bursts from the fighter, then their body
    // shines until they use it, so that everyone sees whom to flee. Sheets: tools/blender/ult_drop_vfx.py.
    public sealed class UltAura
    {
        const int kWait = 48;  // frames the burst waits when nobody calls it: longer than the Clash Orb's spark takes to fly there
        readonly int[] age = { -kWait, -kWait, -kWait, -kWait };  // frames since each fighter's burst

        public void Burst(Fighter f, Fx fx)
        {
            age[f.id & 3] = 0;
            float size = WeaponDrops.kPx * f.def.height / 170.0f;
            fx.Fire("pfx_ult_burst", f.pos, size, f.def, true);
            fx.Fire("pfx_ult_burst_front", f.pos, size, f.def, false);
        }

        public void Update(Match m, Fx fx)
        {
            foreach (var f in m.fighters)
            {
                ref int a = ref age[f.id & 3];
                if (!f.finalSmash) { a = -kWait; continue; }
                if (++a == 0) Burst(f, fx);  // online, a rollback can lose the event
                if (a != 12) continue;  // the wave leaves
                fx.Shake(9.0f);
                Audio.Play(Sfx.ImpactBoom, 0.7f, 0.9f);
            }
        }

        // Over the stage, under the effects and the fighters.
        public void DrawDim()
        {
            float dim = 0.0f;
            foreach (int a in age) dim = MathF.Max(dim, 0.55f * Math.Clamp(a / 10.0f, 0.0f, 1.0f) * Math.Clamp((52 - a) / 26.0f, 0.0f, 1.0f));
            if (dim > 0.0f) Rl.DrawRectangle(-5000, -5000, 10000, 10000, Rl.WithAlpha(Rl.BLACK, dim));
        }

        // How much the fighter shines, 0 .. 1: it comes out of the burst (Render.DrawFighter draws the outline).
        public float Light(Fighter f) =>
            !f.Active() || (f.state == FState.Attack && f.move == MoveId.FinalSmash) ? 0.0f : WeaponDrops.Ease((age[f.id & 3] - 18) / 12.0f);

        // The lines of light that rise behind their fighter, then in front.
        public void Draw(Fighter f, Match m, bool front)
        {
            float on = Light(f);
            if (on <= 0.0f) return;
            Ui.BeginFire(f.def);
            FxArt.DrawFrame(front ? "pfx_ult_aura_front" : "pfx_ult_aura", m.frame / 2 % 24, new Vector2(f.pos.x, f.pos.y),
                            WeaponDrops.kPx * f.def.height / 170.0f * (1.22f - 0.22f * on), 0.0f, false, on);
            Ui.EndFire();
        }
    }
}
