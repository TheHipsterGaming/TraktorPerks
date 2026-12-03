#nullable enable
using System;
using System.Linq;

namespace TraktorPerks
{
    public sealed class ModSupport
    {
        // Defaults keep older servers and offline rule tests compatible.
        public bool Lotus { get; set; } = true;
        public bool Aishi { get; set; } = true;
        public bool SkillsExtended { get; set; }
        public string Warning { get; set; } = "";
        public string[] UntarWeapons { get; set; } = Array.Empty<string>();
        public string[] EfreitorWeapons { get; set; } = Array.Empty<string>();
        public bool PerkAvailable(int id) => (id != (int)Perk.Simp || Lotus) && (id != (int)Perk.Mtf || Aishi);
        public bool MilestoneAvailable(int id) => (id != 2 || Lotus) && (id != 4 || Aishi);
        public string MissingSlotMod(int slot)
        {
            if (!Lotus && !Aishi && slot == 5) return "Lotus";
            if (slot != 6) return "";
            return !Aishi ? "Aishi" : !Lotus ? "Lotus" : "";
        }
        public bool SanitizeDraft(PerkState draft, PerkState earned)
        {
            bool changed = false;
            for (int i = 0; i < draft.Slots.Length; i++)
                if (draft.Slots[i] >= 0 && (i >= Rules.Slots(earned,this) || !Rules.CanEquip(earned,draft.Slots[i],this)))
                { draft.Slots[i] = -1; changed = true; }
            return changed;
        }
    }
}
