#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace TraktorPerks
{
    // Values 0-3 are the prototype save IDs. Append new entries to preserve saved loadouts.
    public enum Perk
    {
        Damage, Stamina, Healing, Metabolism, Recoil, Ergonomics, Medkit, Carry,
        CombatXp, MasteryXp, WeaponXp, PhysicalXp, MentalXp, PracticalXp,
        Efreitor, Attending, FreeSpirit, Addict, Untar, WeaponSmith, Model,
        WellFed, Gladiator, Simp, Mtf, Gunner, Hooded
    }

    public sealed class Definition
    {
        public readonly string Name, Description, Quest, QuestId;
        public readonly int Maximum, Cost, Reward;
        public readonly bool Available;
        public Definition(string name, string description, int maximum, int cost = 1)
        {
            Quest = QuestId = ""; Name = name; Description = description; Maximum = maximum; Cost = cost; Available = true;
        }
        public Definition(string name, string description, string quest, string questId, int reward, bool available = true)
        {
            Name = name; Description = description; Quest = quest; QuestId = questId; Reward = reward; Available = available;
        }
    }

    public sealed class PerkState
    {
        public int Schema { get; set; }
        public int Revision { get; set; }
        public string Profile { get; set; } = "";
        public int[] Points { get; set; } = new int[Rules.GenericCount]; // whole upgrades, weighted by the configured cost
        public int[] Slots { get; set; } = Enumerable.Repeat(-1, Rules.SlotLimit).ToArray();
        public bool[] Unlocks { get; set; } = new bool[Rules.QuestIds.Length];
        public bool[] Rewards { get; set; } = new bool[Rules.Catalog.Length - Rules.GenericCount];
        // Rewards are permanent bonus points. QuestUnlocks separately tracks equip eligibility this prestige.
        public bool[]? QuestUnlocks { get; set; }
        public int? LastPrestige { get; set; }
        public static PerkState Create(string profile) => new PerkState { Schema = Rules.Schema, Profile = profile };
    }

    public sealed class PeerEffects { public float Armor { get; set; } public float Noise { get; set; } }

    public sealed class PerkView
    {
        public bool Ok { get; set; }
        public string Error { get; set; } = "";
        public string PmcId { get; set; } = "";
        public int Level { get; set; }
        public int Prestige { get; set; }
        public int Budget { get; set; }
        public int SlotCount { get; set; }
        public bool RelogRequired { get; set; }
        public bool? PocketsExpanded { get; set; }
        public PerkSettings Settings { get; set; } = new PerkSettings();
        public int SettingsRevision { get; set; }
        public ModSupport Support { get; set; } = new ModSupport();
        public string Notice { get; set; } = "";
        public PerkState State { get; set; } = new PerkState();
        public float[] Effects { get; set; } = Array.Empty<float>();
        public string[] MissingQuests { get; set; } = Array.Empty<string>();
    }

    public static class Rules
    {
        public const int Schema = 2, SlotLimit = 7, GenericCount = (int)Perk.Efreitor;
        // First three milestone positions match the original save format.
        public static readonly string[] QuestIds = {
            "59ca2eb686f77445a80ed049", "5c51aac186f77432ea65c552", "6750a04d753056276248642d",
            "60e71c48c1bfa3050473b8e5", "6917f4864286e5bd06fc451d", "63967028c4a91c5cb76abd81"
        };
        public static readonly string[] UnlockNames = {
            "The Punisher - Part 6", "Collector", "Quiet Days In Norvinsk",
            "Crisis", "ISB Elite Agent", "Trouble in the Big City"
        };
        public static readonly Definition[] Catalog = {
            new Definition("Damage reduction", "Incoming damage reduction", 35, 2),
            new Definition("Stamina regeneration", "Body and arm stamina recovery", 100),
            new Definition("Passive health regeneration", "Living body part max HP recovered per minute", 10, 2),
            new Definition("Metabolism reduction", "Energy and hydration drain reduction", 25),
            new Definition("Recoil reduction", "Weapon recoil reduction", 10),
            new Definition("Ergonomics", "Weapon ergonomics", 15),
            new Definition("Medkit usage speed", "Medkit use speed", 30),
            new Definition("Carry capacity", "Carried weight thresholds", 50, 2),
            new Definition("Combat skill XP", "Throwing, recoil control, aim drills and troubleshooting", 200),
            new Definition("Weapon mastery XP", "Mastery experience from weapon use", 200),
            new Definition("Weapon skill XP", "Pistol, revolver, SMG, assault, shotgun, sniper, LMG, melee and DMR", 200),
            new Definition("Physical skill XP", "Endurance, strength, vitality, health, metabolism, stress resistance and immunity", 200),
            new Definition("Mental skill XP", "Perception, intellect, attention and charisma", 200),
            new Definition("Practical skill XP", "Covert movement, surgery, search, mag drills, light/heavy armor and weapon maintenance", 200),
            new Definition("RUAF Efreitor", "Eastern weapons: +10% reload speed and ergonomics, -10% recoil", "The Art of Explosion", "67b45467814ab0ffa000c7e7", 5),
            new Definition("Attending", "Positive stim chances ×1.10, negative chances ×0.90", "Health Care Privacy - Part 6", "669fa3a3ad7f1eac2607ed48", 3),
            new Definition("Free Spirit", "+10% movement speed", "Is This a Reference?", "66d9cbb67b491f9d5304f6e6", 8),
            new Definition("Addict", "+15% positive stim duration", "Pyramid Scheme", "6572e876dc0d635f633a5714", 2),
            new Definition("UNTAR CPL", "NATO weapons: +10% reload speed and ergonomics, -10% recoil", "Peacekeeping Mission", "5c0d4c12d09282029f539173", 3),
            new Definition("WeaponSmith", "-25% weapon wear from shooting", "Gunsmith - Part 25", "64f83bd983cfca080a362c82", 10),
            new Definition("Model", "-25% armor wear", "Booze", "60e71dc67fcf9c556f325056", 5),
            new Definition("Well Fed", "Salty Dog sausage or Pevko restores 0.5 energy or hydration per second for 300 seconds", "Swift One", "60e729cf5698ee7b05057439", 15),
            new Definition("Gladiator", "+10% bullet damage, +100% melee damage", "Against the Conscience - Part 2 [PVE ZONE]", "68342446a8d674b5740b31fc", 2),
            new Definition("Simp", "Pocket 2 and pocket 3 each gain one column. Empty all pockets and relog when changing this perk.", "Light Of The Lotus - Part 20", "6747b877505baa44d501d079", 6),
            new Definition("MTF Operator", "-5% incoming damage, -25% armor wear, -10% weapon wear, +5% positive stim duration", "[CONTAINMENT BREACH] Targeting Leadership", "5387285ba1624dab9ac06d72", 15),
            new Definition("Gunner", "LMGs: +20% reload speed, -20% recoil", "Discombobulate", "6744aca8d3346c216702c583", 2),
            new Definition("Hooded Man", "-30% identifiable PMC action noise. Detached doors, impacts and later explosions can lack an owner.", "Snatch", "63966fccac6f8f3c677b9d89", 4)
        };

        public static int Budget(int level, int prestige, PerkSettings? settings = null) =>
            checked((int)(Math.Max(1, level) * (1L + (long)Math.Max(0, prestige) * (settings?.PrestigePointBonus ?? 1))));
        public static int Bonus(PerkState s) => s.Rewards.Select((earned, i) => earned ? Catalog[GenericCount + i].Reward : 0).Sum();
        public static int Slots(PerkState s, ModSupport? support = null) => 1 + s.Unlocks.Where((earned,i) => earned && (support?.MilestoneAvailable(i) ?? true)).Count();
        public static int Cost(int id, PerkSettings? settings = null) => settings == null ? Catalog[id].Cost : settings.Costs[id];
        public static long Spent(PerkState s, PerkSettings? settings = null) => s.Points.Select((p, i) => (long)p * Cost(i, settings)).Sum();
        public static int Maximum(int id, PerkSettings? settings = null) => settings == null ? Catalog[id].Maximum : settings.Caps[id];
        public static bool CanEquip(PerkState s, int id, ModSupport? support = null) => id >= 0 && id < Catalog.Length && Catalog[id].Available && (support?.PerkAvailable(id) ?? true) && (id < GenericCount || (s.QuestUnlocks ?? s.Rewards)[id - GenericCount]);
        public static float[] Effects(PerkState state, ModSupport? support = null)
        {
            var effects = new float[Catalog.Length];
            foreach (int i in state.Slots.Take(Slots(state,support)).Where(i => CanEquip(state, i,support)))
                effects[i] = i < GenericCount ? (1 + state.Points[i]) / 100f : 1f;
            return effects;
        }

        public static void Reconcile(PerkState s, string profile, int baseBudget, IEnumerable<string> completed, PerkSettings? settings = null, int? prestige = null)
        {
            if (s.Schema == 0 && s.Points?.Length == 4 && s.Slots?.Length == 4 && s.Unlocks?.Length == 3)
            {
                var old = s.Points;
                s.Points = new int[GenericCount];
                for (int i = 0; i < old.Length; i++)
                    s.Points[i] = Math.Max(0, Math.Min(old[i] / Cost(i, settings), Maximum(i, settings) - 1));
                s.Slots = s.Slots.Concat(Enumerable.Repeat(-1, 3)).ToArray();
                s.Unlocks = s.Unlocks.Concat(new bool[3]).ToArray();
                s.Rewards = new bool[Catalog.Length - GenericCount];
                s.Schema = Schema;
                s.Profile = profile;
            }
            if (s.Schema != Schema || s.Profile != profile || s.Points?.Length != GenericCount || s.Slots?.Length != SlotLimit ||
                s.Unlocks?.Length != QuestIds.Length || s.Rewards?.Length != Catalog.Length - GenericCount)
                throw new InvalidOperationException("Unsupported or damaged saved perk data. Check the profile backup.");
            if (s.QuestUnlocks == null) s.QuestUnlocks = (bool[])s.Rewards.Clone();
            if (s.QuestUnlocks.Length != s.Rewards.Length) throw new InvalidOperationException("Damaged quest perk unlock data.");
            if (prestige.HasValue)
            {
                if (s.LastPrestige.HasValue && prestige.Value > s.LastPrestige.Value)
                {
                    if (settings?.PersistPerkSlotsOnPrestige == false) Array.Clear(s.Unlocks, 0, s.Unlocks.Length);
                    if (settings?.PersistQuestPerksOnPrestige == false) Array.Clear(s.QuestUnlocks, 0, s.QuestUnlocks.Length);
                }
                s.LastPrestige = Math.Max(prestige.Value, s.LastPrestige ?? prestige.Value);
            }
            var quests = new HashSet<string>(completed);
            for (int i = 0; i < QuestIds.Length; i++) s.Unlocks[i] |= quests.Contains(QuestIds[i]);
            for (int i = 0; i < s.Rewards.Length; i++)
            {
                bool complete = quests.Contains(Catalog[GenericCount + i].QuestId);
                s.Rewards[i] |= complete;
                s.QuestUnlocks[i] |= complete;
            }
            for (int i = 0; i < GenericCount; i++) s.Points[i] = Math.Max(0, Math.Min(s.Points[i], Maximum(i, settings) - 1));
            if (!ValidPoints(s, checked(baseBudget + Bonus(s)), settings)) s.Points = new int[GenericCount];
            var seen = new HashSet<int>();
            for (int i = 0; i < s.Slots.Length; i++)
                if (i >= Slots(s) || !CanEquip(s, s.Slots[i]) || !seen.Add(s.Slots[i])) s.Slots[i] = -1;
        }

        private static bool ValidPoints(PerkState s, int budget, PerkSettings? settings = null) =>
            s.Points != null && s.Points.Length == GenericCount &&
            s.Points.Select((p,i) => p >= 0 && p < Maximum(i, settings)).All(ok => ok) && Spent(s, settings) <= budget;

        public static string Validate(PerkState draft, PerkState saved, int budget, PerkSettings? settings = null, ModSupport? support = null)
        {
            if (draft == null || draft.Schema != Schema || draft.Profile != saved.Profile || draft.Slots?.Length != SlotLimit)
                return "Invalid profile or loadout format. Refresh your loadout.";
            if (draft.Revision != saved.Revision) return "Loadout changed. Refresh and try again.";
            if (!ValidPoints(draft, budget, settings)) return "Invalid allocation or insufficient points.";
            var seen = new HashSet<int>();
            for (int i = 0; i < SlotLimit; i++)
                if (draft.Slots[i] != -1 && (i >= Slots(saved,support) || !CanEquip(saved, draft.Slots[i],support) || !seen.Add(draft.Slots[i])))
                    return "Locked slot, unavailable perk or duplicate perk.";
            return "";
        }
    }
}
