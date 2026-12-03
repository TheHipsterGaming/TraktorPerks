#nullable enable
using System;

namespace TraktorPerks
{
    public static class LoadoutEditor
    {
        public static bool NeedsPocketReload(PerkState draft,PerkView view) =>
            Array.IndexOf(draft.Slots,(int)Perk.Simp)>=0 != (view.PocketsExpanded ?? Array.IndexOf(view.State.Slots,(int)Perk.Simp)>=0);

        // Moving an equipped perk swaps with the target. A fresh catalog perk replaces it.
        public static string Assign(PerkState draft, PerkState earned, int perk, int target, ModSupport? support = null)
        {
            if (target < 0 || target >= Rules.Slots(earned,support)) return "This slot is locked. Complete another slot milestone or install its required mod.";
            if (!Rules.CanEquip(earned, perk,support)) return "Complete this perk's quest and install its required mod before equipping it.";
            int previous = Array.IndexOf(draft.Slots, perk);
            if (previous == target) return "";
            if (previous >= 0) draft.Slots[previous] = draft.Slots[target];
            draft.Slots[target] = perk;
            return "";
        }

        public static bool Remove(PerkState draft, int slot)
        {
            if (slot < 0 || slot >= draft.Slots.Length || draft.Slots[slot] < 0) return false;
            draft.Slots[slot] = -1;
            return true;
        }
    }

    public static class PerkMenuGeometry
    {
        public const float Width = 1340, Height = 860, CenterX = 347, CenterY = 366, RingRadius = 143, HexRadius = 46;
        public static float SlotX(int slot) => CenterX + RingRadius * (float)Math.Cos(-Math.PI / 2 + slot * Math.PI * 2 / Rules.SlotLimit);
        public static float SlotY(int slot) => CenterY + RingRadius * (float)Math.Sin(-Math.PI / 2 + slot * Math.PI * 2 / Rules.SlotLimit);
        public static bool ContainsHex(float x, float y, float centerX, float centerY, float radius)
        {
            float dx = Math.Abs(x - centerX) / radius, dy = Math.Abs(y - centerY) / radius;
            return dx <= .8660254f && dy <= 1 && dx + 1.7320508f * dy <= 1.7320508f;
        }
    }
}
