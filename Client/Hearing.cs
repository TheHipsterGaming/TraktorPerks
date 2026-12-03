using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT;
using HarmonyLib;

namespace TraktorPerks.Client
{
    [HarmonyPatch(typeof(GameWorld), "RegisterPlayer")]
    internal static class NewRaidMember
    {
        static void Postfix(IPlayer __0) { if (__0 != null && !__0.IsAI) Plugin.RefreshRoster(); }
    }

    internal static class NoiseSource
    {
        [ThreadStatic] internal static float Reduction;
        internal static float Enter(IPlayer actor)
        {
            float old = Reduction;
            Reduction = actor != null && !actor.IsAI && actor.Side != EPlayerSide.Savage ? Plugin.Peer(actor.ProfileId, true) : 0;
            return old;
        }
    }

    [HarmonyPatch(typeof(GlobalEventDispatcher), "PlaySound")]
    internal static class BotHearing
    {
        static void Prefix(IPlayer __0, ref float __2)
        {
            if (__0 != null && !__0.IsAI) __2 *= 1 - Plugin.Peer(__0.ProfileId, true);
        }
    }

    [HarmonyPatch]
    internal static class PlayerAudio
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            var names = new HashSet<string> { "PlayStepSound", "PlayGroundedSound", "PlayGearSound", "PlayTurnSound",
                "PlaySoundBank", "PlaySpeechFromTime", "PlayInteractionSound", "PlayTripwireInteractionSound",
                "PlayToggleSound", "PlayDeathSound", "DefaultPlay", "BackpackDropEventHandler" };
            foreach (var m in AccessTools.GetDeclaredMethods(typeof(Player)).Where(m => names.Contains(m.Name))) yield return m;
            var observed = AccessTools.TypeByName("Fika.Core.Main.Players.ObservedPlayer");
            if (observed != null) yield return AccessTools.DeclaredMethod(observed, "PlayGroundedSound");
        }
        static void Prefix(Player __instance, out float __state) => __state = NoiseSource.Enter(__instance);
        static Exception Finalizer(Exception __exception, float __state) { NoiseSource.Reduction = __state; return __exception; }
    }

    [HarmonyPatch]
    internal static class WeaponAudio
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(BaseSoundPlayer), "PlayClipInternal");
            foreach (var name in new[] { "FireBullet", "FireSonicSound", "StopFiringLoop", "PlayAimingSound", "PlayMountSound" })
                yield return AccessTools.Method(typeof(WeaponSoundPlayer), name);
        }
        static void Prefix(BaseSoundPlayer.IObserverToPlayerBridge ___playersBridge, out float __state) =>
            __state = NoiseSource.Enter(___playersBridge?.iPlayer);
        static Exception Finalizer(Exception __exception, float __state) { NoiseSource.Reduction = __state; return __exception; }
    }

    [HarmonyPatch]
    internal static class PlaybackVolume
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(SimpleSource), "Play");
            yield return AccessTools.DeclaredMethod(typeof(SuperSource), "Play");
            yield return AccessTools.DeclaredMethod(typeof(SuperBetterAudioQueue), "Enqueue");
        }
        static void Prefix(ref float volume) => volume *= 1 - NoiseSource.Reduction;
    }

    internal static class SainHearing
    {
        private static PropertyInfo profile;
        internal static void Install(Harmony harmony)
        {
            var type = AccessTools.TypeByName("SAIN.Components.PlayerComponentSpace.PlayerComponent");
            if (type == null) return;
            profile = AccessTools.Property(type, "ProfileId");
            var target = AccessTools.Method(type, "AddCachedAISoundEvent");
            if (target == null || profile == null)
            {
                UnityEngine.Debug.LogWarning("Traktor Perks: installed SAIN hearing API is unsupported.");
                return;
            }
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(SainHearing), nameof(Prefix)));
        }
        private static void Prefix(object __instance, ref float __3) => __3 *= 1 - Plugin.Peer((string)profile.GetValue(__instance), true);
    }
}
