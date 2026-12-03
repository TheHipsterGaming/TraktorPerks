#nullable enable
using System;
namespace TraktorPerks
{
    public static class Modifiers
    {
        public static float Armor(float model, float mtf, PerkSettings? settings = null) => Math.Min(1, UniqueBonuses.Bonus(UniqueStat.ModelArmorWear, model, settings) + UniqueBonuses.Bonus(UniqueStat.MtfArmorWear, mtf, settings));
        public static float GunWear(float weaponSmith, float mtf, PerkSettings? settings = null) => Math.Min(1, UniqueBonuses.Bonus(UniqueStat.WeaponSmithWear, weaponSmith, settings) + UniqueBonuses.Bonus(UniqueStat.MtfWeaponWear, mtf, settings));
        public static float Incoming(float generic, float mtf, PerkSettings? settings = null) => Math.Max(0, 1 - generic - UniqueBonuses.Bonus(UniqueStat.MtfDamage, mtf, settings));
        public static float Recoil(float generic, float national, float lmg) => Math.Max(0, 1 - generic - national - lmg);
        public static float Chance(float probability, bool positive, float attending, PerkSettings? settings = null) =>
            Math.Min(1, Math.Max(0, probability * (1 + (positive ? 1 : -1) * UniqueBonuses.Bonus(positive ? UniqueStat.AttendingPositiveChance : UniqueStat.AttendingNegativeChance, attending, settings))));
        public static float StimDuration(float seconds, bool positive, float addict, float mtf, PerkSettings? settings = null) =>
            positive ? seconds * (1 + UniqueBonuses.Bonus(UniqueStat.AddictDuration, addict, settings) + UniqueBonuses.Bonus(UniqueStat.MtfDuration, mtf, settings)) : seconds;
    }
}
