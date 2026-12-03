using System;
using System.Collections.Generic;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace TraktorPerks.Client
{
    public sealed partial class Plugin
    {
        private Player.FirearmController cachedFirearm;
        private float cachedReload, cachedCarry = float.NaN;
        private static readonly FieldInfo BuffInfo = AccessTools.Field(typeof(Player.FirearmController), "_buffInfo");
        private static readonly FieldInfo FirearmAnimator = AccessTools.Field(typeof(Player.FirearmController), "_firearmsAnimator");
        private static readonly MethodInfo SyncSkills = AccessTools.Method(typeof(Player.FirearmController), "SyncWithCharacterSkills");

        private void RefreshCachedStats(Player player)
        {
            float carry = Effect(Perk.Carry);
            if (player.Physical != null && carry != cachedCarry)
            {
                player.Physical.UpdateWeightLimits();
                cachedCarry = carry;
            }
            var firearm = player.HandsController as Player.FirearmController;
            if (firearm == null) { cachedFirearm = null; return; }
            float reload = WeaponGroups.National(firearm.Item) + WeaponGroups.Lmg(firearm.Item);
            if ((firearm != cachedFirearm || reload != cachedReload) &&
                BuffInfo.GetValue(firearm) != null && FirearmAnimator.GetValue(firearm) != null)
            {
                SyncSkills.Invoke(firearm, null);
                cachedFirearm = firearm;
                cachedReload = reload;
            }
        }
    }

    [HarmonyPatch(typeof(Stamina), "Process")]
    internal static class StaminaRecovery
    {
        private static void Prefix(Stamina __instance, out float __state) => __state = __instance.Current;
        private static void Postfix(Stamina __instance, float __state)
        {
            var physical = Plugin.Local?.Physical;
            if (physical == null || (!ReferenceEquals(__instance, physical.Stamina) && !ReferenceEquals(__instance, physical.HandsStamina))) return;
            float gain = __instance.Current - __state;
            if (gain > 0) __instance.Current = Math.Min(__instance.TotalCapacity.Value, __instance.Current + gain * Plugin.Effect(Perk.Stamina));
        }
    }

    [HarmonyPatch(typeof(ActiveHealthController), "ManualUpdate")]
    internal static class MetabolismTick
    {
        [ThreadStatic] internal static bool Active;
        static void Prefix(ActiveHealthController __instance, out bool __state) { __state = Active; Active = Plugin.Own(__instance); }
        static Exception Finalizer(Exception __exception, bool __state) { Active = __state; return __exception; }
    }

    [HarmonyPatch]
    internal static class Metabolism
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ActiveHealthController), "ChangeEnergy");
            yield return AccessTools.Method(typeof(ActiveHealthController), "ChangeHydration");
        }
        static void Prefix(ActiveHealthController __instance, ref float __0)
        {
            if (MetabolismTick.Active && __0 < 0 && Plugin.Own(__instance)) __0 *= 1 - Plugin.Effect(Perk.Metabolism);
        }
    }

    [HarmonyPatch(typeof(SkillManager), "get_CarryingWeightRelativeModifier")]
    internal static class Capacity
    {
        static void Postfix(SkillManager __instance, ref float __result)
        {
            if (ReferenceEquals(__instance, Plugin.Local?.Skills)) __result *= 1 + Plugin.Effect(Perk.Carry);
        }
    }

    [HarmonyPatch(typeof(MovementState), "ApplyMotion")]
    internal static class Movement
    {
        static void Prefix(MovementState __instance, ref Vector3 __0)
        {
            if (!ReferenceEquals(__instance.MovementContext, Plugin.Local?.MovementContext)) return;
            float factor = 1 + Plugin.Unique(UniqueStat.FreeSpiritMovement, Perk.FreeSpirit);
            __0.x *= factor;
            __0.z *= factor;
        }
    }

    [HarmonyPatch(typeof(HealthEffectsComponent), "UseTimeFor")]
    internal static class MedkitUseTime
    {
        static void Postfix(HealthEffectsComponent __instance, ref float __result)
        {
            if (__instance.Item is MedKit && ReferenceEquals(__instance.Item.Owner, Plugin.Local?.InventoryController))
                __result /= 1 + Plugin.Effect(Perk.Medkit);
        }
    }

    [HarmonyPatch(typeof(Player.MedsController), "Spawn")]
    internal static class MedkitAnimation
    {
        static void Prefix(Player.MedsController __instance, ref float __0)
        {
            if (__instance.Item is MedKit && ReferenceEquals(__instance.Item.Owner, Plugin.Local?.InventoryController))
                __0 *= 1 + Plugin.Effect(Perk.Medkit);
        }
    }

    [HarmonyPatch]
    internal static class WellFed
    {
        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.Inner(typeof(ActiveHealthController), "MedEffect"), "Residue");
        private static readonly PropertyInfo Item = AccessTools.Property(AccessTools.Inner(typeof(ActiveHealthController), "MedEffect"), "MedItem");
        static void Prefix(object __instance, bool ____interrupted, float ____amount, out string __state)
        {
            __state = null;
            if (____interrupted || ____amount <= 0 || Plugin.Effect(Perk.WellFed) <= 0) return;
            // RegularUpdate has already consumed the resource; a fully eaten item has zero left.
            if (Item.GetValue(__instance) is FoodDrink food && ReferenceEquals(food.Owner, Plugin.Local?.InventoryController))
                __state = food.TemplateId;
        }
        static void Postfix(string __state) { if (__state != null) Plugin.Consumed(__state); }
    }

    // Only the settings clone created for this use is edited. Shared database templates and
    // synchronized network health objects retain their original settings.
    [HarmonyPatch]
    internal static class StimScope
    {
        [ThreadStatic] internal static bool Active;
        private static readonly Type Stim = AccessTools.Inner(typeof(ActiveHealthController), "Stimulator");
        private static readonly PropertyInfo Template = AccessTools.Property(Stim, "ItemTemplateId");
        private static readonly PropertyInfo Owner = AccessTools.Property(Stim, "HealthController");
        static MethodBase TargetMethod() => AccessTools.Method(Stim, "Added");
        static void Prefix(object __instance, out bool __state)
        {
            __state = Active;
            Active = false;
            if (!Plugin.Own(Owner.GetValue(__instance))) return;
            string template = Template.GetValue(__instance) as string;
            if (!string.IsNullOrEmpty(template) && Singleton<ItemFactory>.Instantiated &&
                Singleton<ItemFactory>.Instance.ItemTemplates.TryGetValue(template, out var item))
                Active = item is StimulatorTemplate;
        }
        static Exception Finalizer(Exception __exception, bool __state) { Active = __state; return __exception; }
    }

    [HarmonyPatch(typeof(EffectsSettings.StimulatorSettings), "GetPersonalBuffSettings")]
    internal static class Stims
    {
        static void Postfix(EffectsSettings.StimulatorSettings.StimulatorBuffSettings __result)
        {
            if (!StimScope.Active || __result == null) return;
            bool positive = __result.IsBuff;
            __result.Chance = Modifiers.Chance(__result.Chance, positive, Plugin.Effect(Perk.Attending), Plugin.Settings);
            __result.Duration = Modifiers.StimDuration(__result.Duration, positive, Plugin.Effect(Perk.Addict), Plugin.Effect(Perk.Mtf), Plugin.Settings);
        }
    }
}
