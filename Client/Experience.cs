using System;
using EFT;
using HarmonyLib;

namespace TraktorPerks.Client
{
    // EFT.Skill.OnTrigger applies fatigue, level and hideout modifiers before calling this base method.
    // Mastering uses the same base method from WeaponShotAction. Absolute setters also serve profile loads.
    [HarmonyPatch(typeof(BaseSkill), "OnTrigger")]
    internal static class Experience
    {
        static void Prefix(BaseSkill __instance, ref float __1)
        {
            var skills = Plugin.Local?.Skills;
            if (skills == null || __1 <= 0) return;
            if (__instance is Mastering mastery)
            {
                if (skills.Mastering.TryGetValue(mastery.MasteringGroup.Id, out var owned) && ReferenceEquals(owned, mastery))
                    __1 *= 1 + Plugin.Effect(Perk.MasteryXp);
                return;
            }
            if (!(__instance is Skill skill) || !ReferenceEquals(skill.SkillManager, skills)) return;
            Perk group;
            switch (skill.Id)
            {
                case ESkillId.Throwing: case ESkillId.RecoilControl: case ESkillId.AimDrills: case ESkillId.TroubleShooting:
                    group = Perk.CombatXp; break;
                case ESkillId.Pistol: case ESkillId.Revolver: case ESkillId.SMG: case ESkillId.Assault: case ESkillId.Shotgun:
                case ESkillId.Sniper: case ESkillId.LMG: case ESkillId.Melee: case ESkillId.DMR:
                    group = Perk.WeaponXp; break;
                case ESkillId.Endurance: case ESkillId.Strength: case ESkillId.Vitality: case ESkillId.Health:
                case ESkillId.Metabolism: case ESkillId.StressResistance: case ESkillId.Immunity:
                    group = Perk.PhysicalXp; break;
                case ESkillId.Perception: case ESkillId.Intellect: case ESkillId.Attention: case ESkillId.Charisma:
                    group = Perk.MentalXp; break;
                case ESkillId.CovertMovement: case ESkillId.Surgery: case ESkillId.Search: case ESkillId.MagDrills:
                case ESkillId.LightVests: case ESkillId.HeavyVests: case ESkillId.WeaponTreatment:
                    group = Perk.PracticalXp; break;
                default: return;
            }
            __1 *= 1 + Plugin.Effect(group);
        }
    }
}
