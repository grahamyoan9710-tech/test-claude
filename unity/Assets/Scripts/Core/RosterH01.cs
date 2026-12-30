using System.Collections.Generic;
using static ClashHorizon.Core.MoveId;

namespace ClashHorizon.Core
{
    public static partial class Roster
    {
        const float kAmbushGap = 134.0f;                    // the ultimate lands this far past the foe's body
        const float kAmbushBehind = 46.0f + kAmbushGap;     // then the foe's middle is this far behind his (two medium bodies)

        // Hakuen's katana skills and ultimate as redrawn (tools/pixellab/pxa/h01/b3), in the manner of Vergil (DMC):
        // he cuts through and stands with his back to the foe, the cuts open after. New game only: the old one keeps the
        // C++ kit (ParityTests). Their effects play from Game/FxH01.cs, so the moves carry none.
        static void KatanaKit(CharacterDef c)
        {
            MoveDef far = MoveOf(c, 0, NSpecial);
            far.castFx = null;
            far.projectile.fx = "pfx_h01_fente";             // the cuts on the spot (the hit field of its sheet sizes it)
            MoveDef dash = MoveOf(c, 0, SSpecial);
            dash.castFx = null;
            dash.turnAfterTeleport = false;                  // past the foe, facing on; its cut lies along the path (DrawnHits)
            for (int i = 0; i < dash.hitboxes.Count; ++i)    // so it sends the foe back the way he came, not into him
            {
                HitboxDef h = dash.hitboxes[i];
                h.reverse = true;
                dash.hitboxes[i] = h;
            }
            MoveOf(c, 0, USpecial).castFx = null;
            MoveOf(c, 0, DSpecial).sparkFx = null;
            MoveDef ult = MoveOf(c, 0, FinalSmash);
            ult.castFx = null;
            ult.vel = new List<VelEvent>();                   // the stance stays planted, as drawn
            ult.teleportPast = kAmbushGap;
            ult.turnAfterTeleport = true;                     // he reappears with his back to the foe, which hangs behind him
            ult.holdAt = new Vec2(-kAmbushBehind, -10.0f);
            for (int i = 0; i < ult.hitboxes.Count; ++i)
            {
                HitboxDef h = ult.hitboxes[i];
                h.offset = new Vec2(-kAmbushBehind, h.offset.y);
                h.reverse = !h.capture;                       // the blows send the foe away from him
                ult.hitboxes[i] = h;
            }
        }
    }
}
