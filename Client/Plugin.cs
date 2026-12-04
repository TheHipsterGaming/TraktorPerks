using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using HarmonyLib;
using Newtonsoft.Json;
using SPT.Common.Http;
using UnityEngine;

namespace TraktorPerks.Client
{
    [BepInPlugin(ModIdentity.Guid, "Traktor Perks", "1.0.0")]
    [BepInDependency("com.fika.core", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.cj.skillsextended", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("me.sol.sain", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        internal static Plugin Instance;
        private ConfigEntry<KeyboardShortcut> key;
        private Harmony harmony;
        private PerkView view;
        private PerkState draft;
        private bool busy, dirty, open, oldVisible, confirmRelog;
        private CursorLockMode oldLock;
        private GameWorld lastWorld;
        private Player lastPlayer;
        private float nextFetch, validUntil, tick, foodTime, drinkTime, peerExpiry;
        private bool syncingPeers, headless, needsRelog, requestFailed;
        private float nextPeerFetch;
        private Dictionary<string, PeerEffects> peers = new Dictionary<string, PeerEffects>();
        private string message = "";
        private static readonly EBodyPart[] Parts = { EBodyPart.Head, EBodyPart.Chest, EBodyPart.Stomach, EBodyPart.LeftArm, EBodyPart.RightArm, EBodyPart.LeftLeg, EBodyPart.RightLeg };
        internal static GameWorld World => Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
        internal static bool InRaid => World != null && !(World is HideoutGameWorld) ||
            Singleton<AbstractGame>.Instantiated && !(Singleton<AbstractGame>.Instance is HideoutGame) && Singleton<AbstractGame>.Instance.InRaid;
        internal static Player Local
        {
            get
            {
                var player = World?.MainPlayer;
                return Instance != null && !Instance.headless && player != null && player.IsYourPlayer && player.ActiveHealthController != null && player.Side != EPlayerSide.Savage ? player : null;
            }
        }
        internal static bool Own(object health) => Local != null && ReferenceEquals(Local.ActiveHealthController, health);
        internal static float Effect(Perk perk)
        {
            var x = Instance;
            var p = Local;
            return p != null && x != null && x.enabled && x.view != null && x.view.PmcId == p.ProfileId && x.view.Ok &&
                Time.realtimeSinceStartup < x.validUntil ? x.view.Effects[(int)perk] : 0f;
        }
        private static readonly PerkSettings DefaultSettings = new PerkSettings();
        internal static PerkSettings Settings => Instance?.view?.Settings ?? DefaultSettings;
        private static readonly ModSupport DefaultSupport = new ModSupport();
        internal static ModSupport Support => Instance?.view?.Support ?? DefaultSupport;
        internal static float Unique(UniqueStat stat, Perk perk) => UniqueBonuses.Bonus(stat, Effect(perk), Settings);
        internal static float Peer(string id, bool noise)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            if (Local?.ProfileId == id)
                return noise ? Unique(UniqueStat.HoodedNoise, Perk.Hooded) : Modifiers.Armor(Effect(Perk.Model), Effect(Perk.Mtf), Settings);
            var x = Instance;
            return x != null && Time.realtimeSinceStartup < x.peerExpiry && x.peers.TryGetValue(id, out var peer) ?
                (noise ? peer.Noise : peer.Armor) : 0;
        }
        private void Awake()
        {
            Instance = this;
            try
            {
                if (ClientConfigMigration.CopyLegacy(Config.ConfigFilePath))
                {
                    Config.Reload();
                    Logger.LogInfo("Existing Traktor Perks client settings migrated to " + ModIdentity.Guid + ".cfg.");
                }
            }
            catch (Exception error) { Logger.LogWarning("Could not migrate the previous client config: " + error.Message); }
            key = Config.Bind("UI", "Open Perks", new KeyboardShortcut(KeyCode.F11));
            harmony = new Harmony(ModIdentity.Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
            SainHearing.Install(harmony);
            var fika = AccessTools.TypeByName("Fika.Core.Main.Utils.FikaBackendUtils");
            headless = fika != null && (bool)(AccessTools.Property(fika, "IsHeadless")?.GetValue(null) ?? false);
        }

        private static PerkState Copy(PerkState x) => JsonConvert.DeserializeObject<PerkState>(JsonConvert.SerializeObject(x));
        private async Task Fetch(bool save)
        {
            if (busy || needsRelog || (save && (!open || InRaid))) return;
            busy = true;
            requestFailed = false;
            try
            {
                string json = save ? await RequestHandler.PostJsonAsync("/traktor/perks/save", JsonConvert.SerializeObject(new { Loadout = draft })) :
                    await RequestHandler.GetJsonAsync("/traktor/perks/state");
                var result = JsonConvert.DeserializeObject<PerkView>(json);
                if (result?.RelogRequired == true)
                {
                    CloseRaidSummary();
                    needsRelog = true;
                    message = result.Error.Length > 0 ? result.Error : "Restart your game to load your updated pockets.";
                    Logger.LogWarning(message);
                    if (save && confirmRelog && result.Ok) Application.Quit();
                    else if (!open && !InRaid && !headless) Open();
                    return;
                }
                if (result?.Ok != true || result.State?.Schema != Rules.Schema || result.Effects?.Length != Rules.Catalog.Length)
                {
                    requestFailed = true;
                    message = result?.Error ?? "Install the matching backend version.";
                    return;
                }
                bool profileChanged = view?.State.Profile != result.State.Profile;
                bool authoritativeChanged = view != null && (view.State.Revision != result.State.Revision || view.SettingsRevision != result.SettingsRevision);
                view = result;
                WeaponGroups.Configure(view.Support);
                validUntil = Time.realtimeSinceStartup + 90;
                if (!dirty || save || draft == null || profileChanged || authoritativeChanged) { draft = Copy(view.State); dirty = false; }
                if (view.Support.SanitizeDraft(draft,view.State)) dirty = true;
                if (selectedPerk >= 0 && !view.Support.PerkAvailable(selectedPerk)) selectedPerk = -1;
                message = view.Notice.Length > 0 ? view.Notice : dirty ? "Loadout edited. Save to apply." : save ? "Loadout saved." : "Profile refreshed.";

            }
            catch (Exception e) { requestFailed = true; message = "Server unavailable: " + e.Message; Logger.LogWarning(message); }
            finally { busy = false; nextFetch = Time.realtimeSinceStartup + 15; }
        }

        internal static void RefreshRoster() { if (Instance != null) Instance.nextPeerFetch = Math.Min(Instance.nextPeerFetch, Time.realtimeSinceStartup + 0.25f); }

        private async Task FetchPeers(GameWorld world)
        {
            if (syncingPeers) return;
            syncingPeers = true;
            try
            {
                var response = await RequestHandler.GetJsonAsync("/traktor/perks/peers");
                var result = JsonConvert.DeserializeObject<Dictionary<string, PeerEffects>>(response);
                if (World == world && result != null) { peers = result; peerExpiry = Time.realtimeSinceStartup + 90; }
            }
            catch (Exception e) { Logger.LogWarning("Raid effects unavailable: " + e.Message); }
            finally { syncingPeers = false; }
        }

        private void Update()
        {
            var world = World;
            if (world != lastWorld)
            {
                lastWorld = world;
                nextFetch = nextPeerFetch = 0;
                peerExpiry = 0;
                peers.Clear();
            }
            if (open && InRaid) Close();
            if (raidOpen && (!InRaid || Local == null || !Local.HealthController.IsAlive || !Application.isFocused)) CloseRaidSummary();
            bool escape = (open || raidOpen) && Input.GetKeyDown(KeyCode.Escape);
            bool cancelledDrag = open && escape && CancelMenuDrag();
            if (open && !Application.isFocused) CancelMenuDrag();
            if (!headless && !needsRelog && !cancelledDrag && (escape || key.Value.IsDown()))
            {
                if (open) Close();
                else if (raidOpen) CloseRaidSummary();
                else if (InRaid && Local != null && Local.HealthController.IsAlive) OpenRaidSummary();
                else if (!InRaid) Open();
            }
            if (raidOpen && Time.realtimeSinceStartup >= nextRaidSummary) RefreshRaidSummary();
            if (!headless && !busy && !needsRelog && Time.realtimeSinceStartup >= nextFetch)
            {
                nextFetch = Time.realtimeSinceStartup + 15;
                _ = Fetch(false);
            }
            if (world != null && !(world is HideoutGameWorld) && !syncingPeers && Time.realtimeSinceStartup >= nextPeerFetch)
            {
                nextPeerFetch = Time.realtimeSinceStartup + 15;
                _ = FetchPeers(world);
            }
            var p = Local;
            if (p != lastPlayer)
            {
                lastPlayer = p;
                tick = foodTime = drinkTime = 0;
                WeaponGroups.Reset();
                cachedFirearm = null;
                cachedCarry = float.NaN;
            }
            if (p == null || !p.HealthController.IsAlive) { tick = foodTime = drinkTime = 0; return; }
            RefreshCachedStats(p);
            tick += Time.deltaTime;
            if (tick < 1f) return;
            float seconds = tick;
            tick = 0;
            if (Effect(Perk.WellFed) > 0)
            {
                if (foodTime > 0) p.ActiveHealthController.ChangeEnergy(.5f * Math.Min(seconds, foodTime));
                if (drinkTime > 0) p.ActiveHealthController.ChangeHydration(.5f * Math.Min(seconds, drinkTime));
            }
            foodTime = Math.Max(0, foodTime - seconds);
            drinkTime = Math.Max(0, drinkTime - seconds);
            float healing = Effect(Perk.Healing);
            if (healing <= 0) return;
            foreach (var part in Parts)
            {
                var hp = p.ActiveHealthController.GetBodyPartHealth(part);
                if (hp.Current > 0 && hp.Current < hp.Maximum)
                    p.ActiveHealthController.ChangeHealth(part, Math.Min(hp.Maximum - hp.Current, hp.Maximum * healing * seconds / 60f), default);
            }
        }

        internal static void Consumed(string template)
        {
            if (Effect(Perk.WellFed) <= 0) return;
            if (template == "635a758bfefc88a93f021b8a") Instance.foodTime = 300;
            if (template == "62a09f32621468534a797acb") Instance.drinkTime = 300;
        }

        private void Open()
        {
            CloseRaidSummary();
            open = true;
            BlockUnderlyingMenu();
            oldLock = Cursor.lockState;
            oldVisible = Cursor.visible;
            _ = Fetch(false);
        }
        private void Close()
        {
            CloseRaidSummary();
            if (!open) return;
            CancelMenuDrag();
            GUIUtility.keyboardControl = 0;
            ReleaseUnderlyingMenu();
            open = confirmRelog = false;
            Cursor.lockState = oldLock;
            Cursor.visible = oldVisible;
        }
        private void LateUpdate() { if (open) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } }
        private void OnDisable() => Close();
        private void OnDestroy() { Close(); art?.Dispose(); harmony?.UnpatchSelf(); if (Instance == this) Instance = null; }
    }
}
