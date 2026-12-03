#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TraktorPerks
{
    public sealed class RaidWeaponContext
    {
        public bool Held, Eastern, Nato, Lmg;
    }

    public sealed class RaidPerk
    {
        public readonly int Id;
        public readonly string Name, Description;
        internal RaidPerk(int id, string description)
        { Id = id; Name = Rules.Catalog[id].Name; Description = description; }
    }

    public sealed class RaidBonus
    {
        public readonly string Label, Value;
        // Fractions match the live combat/recovery modifiers; null identifies a text-only status.
        public readonly float? Amount;
        internal RaidBonus(string label, string value, float? amount = null)
        { Label = label; Value = value; Amount = amount; }
    }

    public sealed class RaidSummary
    {
        public readonly RaidPerk[] Perks;
        public readonly RaidBonus[] Bonuses;
        private RaidSummary(RaidPerk[] perks, RaidBonus[] bonuses) { Perks = perks; Bonuses = bonuses; }
        private static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        // The client supplies its live effects, never an unsaved editor draft. Weapon groups
        // come from the same resolved lists as the combat patches, including modded weapons.
        public static RaidSummary Build(float[] effects, PerkSettings settings, RaidWeaponContext weapon,
            float foodSeconds = 0, float drinkSeconds = 0)
        {
            float E(Perk perk) => (int)perk < effects.Length ? Math.Max(0, effects[(int)perk]) : 0;
            float U(UniqueStat stat, Perk perk) => UniqueBonuses.Bonus(stat, E(perk), settings);
            var perks = Enumerable.Range(0, Rules.Catalog.Length).Where(i => E((Perk)i) > 0)
                .Select(i => new RaidPerk(i, i < Rules.GenericCount ?
                    "+" + Number(E((Perk)i) * 100) + "% — " + Rules.Catalog[i].Description :
                    UniqueBonuses.Description(i, settings))).ToArray();
            var bonuses = new List<RaidBonus>();
            void Percent(string label, float amount, bool reduction = false, string suffix = "")
            {
                if (amount <= .000001f) return;
                bonuses.Add(new RaidBonus(label, (reduction ? "-" : "+") + Number(amount * 100) + "%" + suffix, amount));
            }
            void Status(string label, string value) => bonuses.Add(new RaidBonus(label, value));

            Percent("Incoming damage", 1 - Modifiers.Incoming(E(Perk.Damage), E(Perk.Mtf), settings), true);
            Percent("Stamina regeneration", E(Perk.Stamina));
            Percent("Health regeneration", E(Perk.Healing), suffix: " max HP/min");
            Percent("Energy / hydration drain", E(Perk.Metabolism), true);
            Percent("Medkit usage speed", E(Perk.Medkit));
            Percent("Carry capacity", E(Perk.Carry));
            for (int i = (int)Perk.CombatXp; i <= (int)Perk.PracticalXp; i++)
                Percent(Rules.Catalog[i].Name, E((Perk)i));
            Percent("Armor wear", Modifiers.Armor(E(Perk.Model), E(Perk.Mtf), settings), true);
            Percent("Movement speed", U(UniqueStat.FreeSpiritMovement, Perk.FreeSpirit));
            Percent("Positive stim chance", U(UniqueStat.AttendingPositiveChance, Perk.Attending), suffix: " relative");
            Percent("Negative stim chance", U(UniqueStat.AttendingNegativeChance, Perk.Attending), true, " relative");
            Percent("Positive stim duration", Modifiers.StimDuration(1, true, E(Perk.Addict), E(Perk.Mtf), settings) - 1);
            Percent("Bullet damage", U(UniqueStat.GladiatorBullet, Perk.Gladiator));
            Percent("Melee damage", U(UniqueStat.GladiatorMelee, Perk.Gladiator));
            Percent("Identifiable action noise", U(UniqueStat.HoodedNoise, Perk.Hooded), true);
            if (E(Perk.Simp) > 0) Status("Expanded pockets", "Pockets 2 & 3: +1 column");
            if (E(Perk.WellFed) > 0)
            {
                if (foodSeconds > 0) Status("Well Fed energy", "+0.5/s · " + Math.Ceiling(foodSeconds) + "s left");
                if (drinkSeconds > 0) Status("Well Fed hydration", "+0.5/s · " + Math.Ceiling(drinkSeconds) + "s left");
                if (foodSeconds <= 0 && drinkSeconds <= 0) Status("Well Fed", "Eat sausage / drink Pevko");
            }
            if (weapon.Held)
            {
                float National(UniqueStat east, UniqueStat west) =>
                    (weapon.Eastern ? U(east, Perk.Efreitor) : 0) + (weapon.Nato ? U(west, Perk.Untar) : 0);
                float Lmg(UniqueStat stat) => weapon.Lmg ? U(stat, Perk.Gunner) : 0;
                Percent("Held weapon reload speed", National(UniqueStat.EfreitorReload, UniqueStat.UntarReload) + Lmg(UniqueStat.GunnerReload));
                Percent("Held weapon ergonomics", E(Perk.Ergonomics) + National(UniqueStat.EfreitorErgonomics, UniqueStat.UntarErgonomics));
                Percent("Held weapon recoil", 1 - Modifiers.Recoil(E(Perk.Recoil), National(UniqueStat.EfreitorRecoil, UniqueStat.UntarRecoil), Lmg(UniqueStat.GunnerRecoil)), true);
                Percent("Held weapon wear", Modifiers.GunWear(E(Perk.WeaponSmith), E(Perk.Mtf), settings), true);
            }
            return new RaidSummary(perks, bonuses.ToArray());
        }
    }
}
