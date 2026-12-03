using System;
using System.Collections.Generic;
using System.Reflection;
using EFT;
using EFT.Animations.NewRecoil;
using EFT.Ballistics;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;

namespace TraktorPerks.Client
{
    internal static class WeaponGroups
    {
        private static HashSet<string> eastern, nato;
        internal static void Reset() { eastern = nato = null; }
        internal static void Configure(ModSupport support)
        {
            eastern = new HashSet<string>(support.EfreitorWeapons, StringComparer.OrdinalIgnoreCase);
            nato = new HashSet<string>(support.UntarWeapons, StringComparer.OrdinalIgnoreCase);
        }
        internal static float National(Weapon w, UniqueStat eastStat = UniqueStat.EfreitorReload, UniqueStat westStat = UniqueStat.UntarReload)
        {
            float east = Plugin.Effect(Perk.Efreitor), west = Plugin.Effect(Perk.Untar);
            if (east + west <= 0 || w == null) return 0;
            if (eastern == null || nato == null) Configure(Plugin.Support);
            return (eastern?.Contains(w.TemplateId) == true ? Plugin.Unique(eastStat, Perk.Efreitor) : 0) +
                (nato?.Contains(w.TemplateId) == true ? Plugin.Unique(westStat, Perk.Untar) : 0);
        }
        internal static float Lmg(Weapon w, UniqueStat stat = UniqueStat.GunnerReload) => w is MachineGun ? Plugin.Unique(stat, Perk.Gunner) : 0;
        internal static RaidWeaponContext SummaryContext(Weapon w)
        {
            if (w == null) return new RaidWeaponContext();
            if (eastern == null || nato == null) Configure(Plugin.Support);
            return new RaidWeaponContext { Held = true, Eastern = eastern.Contains(w.TemplateId), Nato = nato.Contains(w.TemplateId), Lmg = w is MachineGun };
        }
        internal static bool Held(Player.FirearmController fc) => fc != null && ReferenceEquals(Plugin.Local?.HandsController, fc);
    }

    [HarmonyPatch(typeof(Player.FirearmController), "get_TotalErgonomics")]
    internal static class Ergonomics
    {
        private static void Postfix(Player.FirearmController __instance, ref float __result)
        {
            if (WeaponGroups.Held(__instance)) __result *= 1 + Plugin.Effect(Perk.Ergonomics) + WeaponGroups.National(__instance.Item, UniqueStat.EfreitorErgonomics, UniqueStat.UntarErgonomics);
        }
    }

    [HarmonyPatch(typeof(SkillManager), "GetWeaponInfo")]
    internal static class Reload
    {
        private static void Postfix(SkillManager __instance, Item __0, SkillManager.WeaponBuffsInfo __result)
        {
            if (__0 is Weapon w && ReferenceEquals(__instance, Plugin.Local?.Skills))
                __result.ReloadSpeed *= 1 + WeaponGroups.National(w) + WeaponGroups.Lmg(w);
        }
    }

    [HarmonyPatch(typeof(NewRecoilShotEffect), "AddRecoilForce")]
    internal static class Recoil
    {
        private static void Prefix(Player.FirearmController ____firearmController, ref float __0)
        {
            if (!WeaponGroups.Held(____firearmController)) return;
            var w = ____firearmController.Item;
            __0 *= Modifiers.Recoil(Plugin.Effect(Perk.Recoil), WeaponGroups.National(w, UniqueStat.EfreitorRecoil, UniqueStat.UntarRecoil), WeaponGroups.Lmg(w, UniqueStat.GunnerRecoil));
        }
    }

    [HarmonyPatch(typeof(Weapon), "GetDurabilityLossOnShot")]
    internal static class ShotWear
    {
        private static void Postfix(Weapon __instance, ref float __result)
        {
            if (ReferenceEquals((Plugin.Local?.HandsController as Player.FirearmController)?.Item, __instance))
                __result *= 1 - Modifiers.GunWear(Plugin.Effect(Perk.WeaponSmith), Plugin.Effect(Perk.Mtf), Plugin.Settings);
        }
    }

    [HarmonyPatch(typeof(ArmorComponent), "ApplyDurabilityDamage")]
    internal static class ArmorWear
    {
        private static void Prefix(ArmorComponent __instance, ref float __0)
        {
            if (__0 > 0 && __instance.Item.Owner is InventoryController owner && owner.Profile?.Side != EPlayerSide.Savage)
                __0 *= 1 - Plugin.Peer(owner.Profile?.ProfileId, false);
        }
    }

    [HarmonyPatch(typeof(Shot), "Create")]
    internal static class BulletDamage
    {
        private static void Prefix(string player, Shot parent, Item weapon, ref float damage)
        {
            if (parent == null && weapon is Weapon && Plugin.Local?.ProfileId == player)
                damage *= 1 + Plugin.Unique(UniqueStat.GladiatorBullet, Perk.Gladiator);
        }
    }

    [HarmonyPatch(typeof(GameWorld), "HackShot")]
    internal static class MeleeDamage
    {
        private static void Prefix(ref DamageInfo __0)
        {
            if (__0.DamageType == EDamageType.Melee && ReferenceEquals(__0.Player?.iPlayer, Plugin.Local))
                __0.Damage *= 1 + Plugin.Unique(UniqueStat.GladiatorMelee, Perk.Gladiator);
        }
    }

    [HarmonyPatch(typeof(ActiveHealthController), nameof(ActiveHealthController.ApplyDamage))]
    internal static class Damage
    {
        [ThreadStatic] internal static bool Applying;
        private static void Prefix(ActiveHealthController __instance, ref float __1, out bool __state)
        {
            __state = Applying;
            Applying = Plugin.Own(__instance);
            if (Applying && __1 > 0) __1 *= Modifiers.Incoming(Plugin.Effect(Perk.Damage), Plugin.Effect(Perk.Mtf), Plugin.Settings);
        }
        private static Exception Finalizer(Exception __exception, bool __state) { Applying = __state; return __exception; }
    }

    [HarmonyPatch(typeof(ActiveHealthController), "ChangeHealth")]
    internal static class DirectHpLoss
    {
        private static void Prefix(ActiveHealthController __instance, ref float __1)
        {
            if (!Damage.Applying && __1 < 0 && Plugin.Own(__instance))
                __1 *= Modifiers.Incoming(Plugin.Effect(Perk.Damage), Plugin.Effect(Perk.Mtf), Plugin.Settings);
        }
    }
}
