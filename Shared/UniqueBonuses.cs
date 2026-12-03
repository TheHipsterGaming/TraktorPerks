#nullable enable
using System;
using System.Globalization;
using System.Linq;

namespace TraktorPerks
{
    public enum UniqueStat
    {
        EfreitorReload, EfreitorErgonomics, EfreitorRecoil, AttendingPositiveChance, AttendingNegativeChance,
        FreeSpiritMovement, AddictDuration, UntarReload, UntarErgonomics, UntarRecoil, WeaponSmithWear,
        ModelArmorWear, GladiatorBullet, GladiatorMelee, MtfDamage, MtfArmorWear, MtfWeaponWear,
        MtfDuration, GunnerReload, GunnerRecoil, HoodedNoise
    }
    public sealed class UniqueBonusDefinition
    {
        public readonly Perk Perk;
        public readonly string Label;
        public readonly float Default, Maximum;
        public UniqueBonusDefinition(Perk perk, string label, float value, float maximum = 10000)
        { Perk = perk; Label = label; Default = value; Maximum = maximum; }
    }
    public static class UniqueBonuses
    {
        // Positions match UniqueStat and the serialized settings array. Append new entries only.
        public static readonly UniqueBonusDefinition[] Catalog = {
            new UniqueBonusDefinition(Perk.Efreitor, "Eastern weapon reload speed increase", 10),
            new UniqueBonusDefinition(Perk.Efreitor, "Eastern weapon ergonomics increase", 10),
            new UniqueBonusDefinition(Perk.Efreitor, "Eastern weapon recoil reduction", 10, 100),
            new UniqueBonusDefinition(Perk.Attending, "Positive stim chance increase (relative)", 10),
            new UniqueBonusDefinition(Perk.Attending, "Negative stim chance reduction (relative)", 10, 100),
            new UniqueBonusDefinition(Perk.FreeSpirit, "Movement speed increase", 10),
            new UniqueBonusDefinition(Perk.Addict, "Positive stim duration increase", 15),
            new UniqueBonusDefinition(Perk.Untar, "NATO weapon reload speed increase", 10),
            new UniqueBonusDefinition(Perk.Untar, "NATO weapon ergonomics increase", 10),
            new UniqueBonusDefinition(Perk.Untar, "NATO weapon recoil reduction", 10, 100),
            new UniqueBonusDefinition(Perk.WeaponSmith, "Weapon wear reduction", 25, 100),
            new UniqueBonusDefinition(Perk.Model, "Armor wear reduction", 25, 100),
            new UniqueBonusDefinition(Perk.Gladiator, "Bullet damage increase", 10),
            new UniqueBonusDefinition(Perk.Gladiator, "Melee damage increase", 100),
            new UniqueBonusDefinition(Perk.Mtf, "Incoming damage reduction", 5, 100),
            new UniqueBonusDefinition(Perk.Mtf, "Armor wear reduction", 25, 100),
            new UniqueBonusDefinition(Perk.Mtf, "Weapon wear reduction", 10, 100),
            new UniqueBonusDefinition(Perk.Mtf, "Positive stim duration increase", 5),
            new UniqueBonusDefinition(Perk.Gunner, "LMG reload speed increase", 20),
            new UniqueBonusDefinition(Perk.Gunner, "LMG recoil reduction", 20, 100),
            new UniqueBonusDefinition(Perk.Hooded, "Identifiable PMC action noise reduction", 30, 100)
        };
        public static float[] Defaults() => Catalog.Select(d => d.Default).ToArray();
        public static float Percent(UniqueStat stat, PerkSettings? settings = null) => settings == null ? Catalog[(int)stat].Default : settings.UniquePercent[(int)stat];
        public static float Bonus(UniqueStat stat, float equipped, PerkSettings? settings = null) => Percent(stat, settings) / 100f * equipped;
        public static string Description(int id, PerkSettings? settings = null)
        {
            string P(UniqueStat stat) => Percent(stat, settings).ToString("0.##", CultureInfo.InvariantCulture) + "%";
            switch ((Perk)id)
            {
                case Perk.Efreitor: return "Eastern weapons: +" + P(UniqueStat.EfreitorReload) + " reload speed, +" + P(UniqueStat.EfreitorErgonomics) + " ergonomics, -" + P(UniqueStat.EfreitorRecoil) + " recoil";
                case Perk.Attending: return "Positive stim chances +" + P(UniqueStat.AttendingPositiveChance) + ", negative chances -" + P(UniqueStat.AttendingNegativeChance) + " of their existing chance";
                case Perk.FreeSpirit: return "+" + P(UniqueStat.FreeSpiritMovement) + " movement speed";
                case Perk.Addict: return "+" + P(UniqueStat.AddictDuration) + " positive stim duration";
                case Perk.Untar: return "NATO weapons: +" + P(UniqueStat.UntarReload) + " reload speed, +" + P(UniqueStat.UntarErgonomics) + " ergonomics, -" + P(UniqueStat.UntarRecoil) + " recoil";
                case Perk.WeaponSmith: return "-" + P(UniqueStat.WeaponSmithWear) + " weapon wear from shooting";
                case Perk.Model: return "-" + P(UniqueStat.ModelArmorWear) + " armor wear";
                case Perk.Gladiator: return "+" + P(UniqueStat.GladiatorBullet) + " bullet damage, +" + P(UniqueStat.GladiatorMelee) + " melee damage";
                case Perk.Mtf: return "-" + P(UniqueStat.MtfDamage) + " incoming damage, -" + P(UniqueStat.MtfArmorWear) + " armor wear, -" + P(UniqueStat.MtfWeaponWear) + " weapon wear, +" + P(UniqueStat.MtfDuration) + " positive stim duration";
                case Perk.Gunner: return "LMGs: +" + P(UniqueStat.GunnerReload) + " reload speed, -" + P(UniqueStat.GunnerRecoil) + " recoil";
                case Perk.Hooded: return "-" + P(UniqueStat.HoodedNoise) + " identifiable PMC action noise. Detached doors, impacts and later explosions can lack an owner.";
                default: return Rules.Catalog[id].Description;
            }
        }
    }
}
