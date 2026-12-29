using System;

namespace ClashHorizon.Game
{
    // Which of Windows' slots is each of Unity's pads? Unity does not say, so a pad gets the slot that shows the same buttons and
    // stick while it is used, and loses it when they part: two players' pads never share triggers for long, whatever Unity calls
    // the pads, and a pad that Unity sees twice still gets its own.
    public sealed class PadSlots
    {
        public struct Pad { public bool on; public int buttons; public float x, y, lt, rt; }
        const int kLearn = 3, kPart = 15;  // frames alike to get a slot, frames apart to lose it
        public readonly Pad[] pads, slots;
        readonly int[] slotOf, candidate, alike, apart;

        public PadSlots(int padCount, int slotCount)
        {
            (pads, slots) = (new Pad[padCount], new Pad[slotCount]);
            (slotOf, candidate, alike, apart) = (new int[padCount], new int[padCount], new int[padCount], new int[padCount]);
            Array.Fill(slotOf, -1);
        }

        public int SlotOf(int pad) => slotOf[pad];

        static bool Same(in Pad a, in Pad b) => a.buttons == b.buttons && MathF.Abs(a.x - b.x) < 0.25f && MathF.Abs(a.y - b.y) < 0.25f;

        // Once a frame, pads and slots filled in.
        public void Step()
        {
            for (int i = 0; i < pads.Length; ++i)
            {
                ref Pad p = ref pads[i];
                int s = slotOf[i];
                if (s >= 0)
                {
                    apart[i] = Same(p, slots[s]) ? 0 : apart[i] + 1;
                    if (!p.on || !slots[s].on || apart[i] >= kPart) slotOf[i] = -1;
                    else continue;
                }
                int found = -1, count = 0;
                if (p.on && (p.buttons != 0 || MathF.Abs(p.x) > 0.5f || MathF.Abs(p.y) > 0.5f))
                    for (int k = 0; k < slots.Length; ++k)
                        if (slots[k].on && Same(p, slots[k])) (found, count) = (k, count + 1);
                alike[i] = count != 1 ? 0 : found == candidate[i] ? alike[i] + 1 : 1;
                candidate[i] = found;
                if (alike[i] >= kLearn) (slotOf[i], alike[i], apart[i]) = (found, 0, 0);
            }
        }
    }
}
