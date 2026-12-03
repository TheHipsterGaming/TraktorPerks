# Traktor Perks 0.5.0

Standalone perk mod for SPT 4.1 and Fika. Client: .NET Framework 4.7.2. Backend: .NET 10. The original Tarky Menu is a separate mod.

## 0.5.0 weapon lists and optional mod detection

**Mod Pages > Traktor Perks** now includes **RESET UNIQUE DEFAULTS**, which restores all 21 unique percentages in the draft while preserving caps, weapon lists and both prestige choices. Click **Save settings** to apply any reset or weapon-list edit.

The **UNTAR CPL WEAPONS** and **RUAF EFREITOR WEAPONS** tabs show registered weapon templates by readable name and ID, with search, selection checkboxes and a selected-only filter. Lists control each perk's reload, ergonomics and recoil bonuses independently. They work without Skills Extended. When Skills Extended is loaded, **IMPORT SKILLS EXTENDED LIST** reads its active server `NatoWeapons.Weapons` or `EasternWeapons.Weapons` configuration, including runtime edits, and merges it into the current draft. It does not modify Skills Extended. Existing configurations with null weapon lists continue following Skills Extended until a weapon list is edited or imported; an explicit empty list disables that manual group. Removed or unknown template IDs remain in saved configuration for future reinstalls but are excluded from effective eligibility. The clients receive the effective lists from the backend and cache them as hash sets.

When Aishi is loaded, registered weapons from its `db/CustomItems` and `db/CustomWeaponPresets` are automatically included in UNTAR and marked **AISHI / AUTOMATIC**. Attachments and unregistered items are excluded. Automatic entries cannot be unchecked while Aishi is present. Presets that reuse a vanilla root template make every weapon using that template eligible. The same template can appear in both national groups; their equipped bonuses add.

Loaded Lotus and Aishi server assemblies are detected independently of their folder names. Without Lotus, **Simp** is hidden; without Aishi, **MTF Operator** is hidden. Missing Lotus/Aishi slot milestones are excluded from available slots; the last unavailable ring positions show an X and **Install Lotus mod** / **Install Aishi mod** instructions. Other milestones keep working. Existing quest unlocks, bonus reward history, saved loadout and allocated points are retained. The backend disables unsupported perks and slots and rejects newly submitted unsupported loadouts. The client removes unsupported entries from its editable draft; saving commits those removals. Reinstalling an optional mod restores retained progression.

If an old saved loadout has expanded pockets after Lotus is removed, that expansion is preserved until it can be safely removed. The menu hides the unavailable perk and explains that pockets must be emptied before saving/relaunching. This prevents unsafe inventory shrinkage and login/relaunch loops. Other unavailable perk effects stop immediately on the next accepted snapshot.

Update the backend and all human/headless clients to **0.5.0**, preserving `config.json` and `data`. No external mod is a required dependency. Installing/removing content mods requires the usual backend/game restart; settings/list edits propagate on the normal refresh without restarting. Mod-source weapon discovery and database catalogs are cached, and no per-frame item scans or extra network polling were added. If an external skill API is not ready, the menu reports that its weapon data needs configuration instead of blocking the other perks.

## 0.4.2 out-of-raid save fix

Fika can keep a hosted match running after its host or another participant returns to the menu. The previous backend treated that match's `IN_GAME` status as proof that the requesting player was still in raid, and a missed native end callback could also leave a cached raid flag set. This incorrectly rejected out-of-raid loadout saves.

Raid checks now require the requesting profile's PMC or scav to belong to the active Fika match. A known Fika raid's stale native flag is cleared when that player leaves or the match completes. A native/solo raid without Fika membership keeps its native protection; an absent Fika match alone does not unlock it. Start/end hooks capture raid generations before other overrides, clear synchronous/asynchronous start failures, and prevent an older end callback from unlocking a newer raid. Headless host peer lookups retain their match fallback for armor/noise replication.

For this fix, replace only the backend `user/mods/TraktorPerks/TraktorPerks.Server.dll` and restart the backend once. Existing 0.4.1 human and headless clients are compatible. Preserve `data` and `config.json`. The full package also includes a 0.4.2 client with unchanged gameplay. Automated regression uses the installed Fika match lookup methods and real native Harmony hooks with synthetic profiles; live multiplayer testing remains necessary.

## 0.4.1 expanded Mod Pages settings

**MOD PAGES > Traktor Perks** now has two independent prestige options: **Keep unlocked perk slots through prestige** and **Keep unlocked quest perks through prestige**. Both default to enabled. A disabled option resets only its own unlocks on the next prestige. Existing 0.4.0 combined settings migrate to both options with the same value; explicit new choices take precedence. Permanent quest bonus points remain earned once regardless of either checkbox.

**RESET CAP DEFAULTS** restores all 14 generic caps in the page draft. It preserves unique percentages and both prestige choices. Click **SAVE SETTINGS** to apply the reset, or **DISCARD / RELOAD** to cancel it.

The **UNIQUE PERK PERCENTAGES** section exposes all 21 percentage bonuses independently, with fractional percentages supported. This includes each national weapon reload/ergonomics/recoil bonus, both Attending chance adjustments, movement speed, stim durations, weapon/armor wear, bullet/melee damage, all four MTF bonuses, LMG reload/recoil, and Hooded Man noise. The client descriptions display configured values. Simp's pocket layout and Well Fed's fixed recovery rate/duration remain unchanged because neither has a percentage bonus. Zero disables an individual bonus while retaining the perk's other effects. Reductions accept 0–100%; positive bonuses accept 0–10,000%. Combined reductions stop at 100% to avoid reversing damage/wear. Chance adjustments remain relative to existing probability, and duration bonuses still affect positive effects only.

Server settings are sent to human clients and used for Fika peer armor/noise values. Matching 0.4.1 backend, human client and headless files are required; restart once after installation. Keep your existing `data` and `config.json` when updating. Later edits need no restart: local effects update on the normal approximately 15-second refresh, with remote peer effects following the next peer refresh. No new per-frame searches or network polling were added. Historical notes below describe their respective earlier versions.

## 0.4.0 Mod Pages settings

Open the SPT backend web panel, sign in as an administrator, then choose **MOD PAGES > Traktor Perks** (route `/traktor-perks`). The page provides all 14 generic perk caps and **Keep unlocked perk slots and quest perks through prestige**. Save settings applies them immediately and persists `user/mods/TraktorPerks/config.json`; clients receive the settings on their next normal refresh, within about 15 seconds. No backend restart is needed after a settings save. New page access and saves require SPT's `Administrator` policy.

Caps include the free 1% baseline and use whole percentages. Damage, metabolism and recoil reductions allow 1–100%; other caps allow 1–10,000%. Quest perks retain their fixed effects. Lowering a cap refunds only excess upgrades, preserving other allocations unless the overall point budget is insufficient. Raising a cap lets players spend points above the previous limit; it does not grant free upgrades. When authoritative settings or saved progression change, the client refreshes its draft to prevent editing obsolete allocations. Changes affect all profiles on this backend, including players currently in raid on their next refresh.

Prestige persistence defaults to checked, matching previous releases. Unchecking applies to the **next prestige**, not current progress: extra unlocked slots and quest-perk equip eligibility reset, and invalid equipped perks are removed. Turning it on later does not restore previously reset unlocks. Previously earned quest bonus points remain permanent, do not scale with prestige, and cannot be awarded twice when repeating quests. Old saves gain a prestige marker on first refresh without retroactively losing unlocks. A native prestige prefix records any quests completed since the last client poll before SPT resets them. Slot/quest access is distinct from the permanent reward history. Simp pocket safety and profile-load reconciliation still apply.

Install matching 0.4.0 backend, human client and headless files, then restart those processes once. Keep existing `data` and any edited `config.json` when updating. No extra Mod Pages plugin is required; the page uses SPT 4.1's built-in Blazor integration. Source: https://github.com/sp-tarkov/wiki/blob/main/SPT_41/Server_40_to_41.md#web-pages.

## 0.3.4 Traktor Perks rename

The standalone source project now lives in `C:\Projects\Traktor Perks`. Solution, projects, namespaces, assemblies, resources, plugin identities, API routes, menu branding and release paths use Traktor Perks / `TraktorPerks`.

When upgrading an installation, stop the backend and all game clients. Remove the old Winters Perks DLLs from the backend, human clients and headless host before installing the matching Traktor Perks files; running both would apply effects twice. Keep the old `user/mods/WintersPerks/data` folder: established profiles automatically continue using their existing saves, backups and recovery journals. New profiles save under `user/mods/TraktorPerks/data`. To relocate existing saves too, move the entire old data folder into the new mod folder while the backend is stopped, preserving all files. Existing pocket template IDs are deliberately unchanged. Reapply any custom F12 opening key under Traktor Perks because the plugin identity has changed.

Historical notes below describe their respective older releases; the rename release requires matching backend and client/headless updates.

## 0.3.3 generated perk artwork

All 27 perk icons now use detailed monochrome generated artwork, keeping the military engraving style and ivory/gold menu tint. Updated symbols include the sprinting man with speed lines, lightning bolt, TacSac accessory, dogtag, bicep, Kalashnikov with a star, stethoscope, palm tree, two corporal chevrons, and Simp's pockets above a clothed man on hands and knees.

The original high-resolution transparent images and prompt manifest are in `Artwork/v2/source` and `Artwork/v2/prompts.json`. Shipped icons are 256 x 256 RGBA and remain embedded and cached once when a human client first opens the menu. The 27 decoded textures total about 6.75 MiB; no per-frame image loading or extra gameplay hooks were added. `Tools/ImportGeneratedIcons.ps1` performs the alpha-preserving size conversion; the legacy sketch generator now writes only to `Artwork/legacy-generated`.

For this artwork update, replace only the human client's `BepInEx/plugins/TraktorPerks/TraktorPerks.Client.dll` and relaunch the game. Existing 0.3.2 backend and headless files remain compatible; no backend restart is needed for these icons. The full package retains the 0.3.2 backend fixes described below. Preview images are design renders using sample data.

## 0.3.2 repeated relaunch fix

The installed SVM mod normalizes PMC pockets during `PrestigeController.GetPrestige`, which the game calls when logging in, even without performing a prestige reset. That replaced the equipped Simp template; Traktor Perks' old background refresh restored it and requested another relaunch on every login.

Traktor Perks now preserves an already-expanded PMC pocket item around that read operation, including exception paths. Saved pocket changes and pending recovery are reconciled during native profile delivery, before the client receives its inventory. Ordinary perk refreshes no longer resize pockets or trigger repeated reload prompts. Restoring an existing equipped perk may safely widen occupied pockets at profile load; interactive equip/unequip and every shrink still require empty pockets. Item IDs and contents are preserved.

Update the backend `TraktorPerks.Server.dll`, restart the backend once to load the fix, then relaunch the game. Existing 0.3.1 clients are compatible. No backend restart is needed on subsequent Simp changes: Save and quit still requires one client relaunch for equip/unequip. Keep existing profile and perk data. The automated login regression exercises real Harmony hooks on the installed native methods with an isolated SVM-behaviour fixture; live game login remains a separate validation step.

## 0.3.1 SVM pocket compatibility

Simp variants now register at the **end of preload**, after SVM creates its custom pockets and applies its layout, while still running before game callbacks and profile loading. Previously Traktor Perks scanned at the start of preload, missed SVM's custom PMC pocket template, and rejected Save and quit as unsupported. Existing SVM dimensions and special-slot names/filters are preserved; only pocket2 and pocket3 gain one column. Special slots receive unique clone IDs and the correct variant parent.

Replace the backend's `user/mods/TraktorPerks/TraktorPerks.Server.dll`, restart the backend, then relaunch all human game clients and the headless host to load the newly registered template. The 0.3.0 client is compatible; replacing its DLL is optional for this fix. The 0.3.1 client also displays save errors directly in the Save and quit dialog. Keep your existing perk `data` folder. Empty pockets and special slots before retrying Simp's Save and quit.

## 0.3.0 menu redesign

The F6 menu now uses a dark military-style interface, seven hexagonal slots in a ring, padlocks on unavailable slots, and 27 original perk emblems in a searchable catalog on the right. Generic and quest perks have separate tabs. Select a perk to see its description, unlock quest and upgrade controls.

- Drag an unlocked catalog perk onto a slot to equip it. A new perk replaces the destination perk.
- Drag an equipped perk onto another occupied slot to swap them. Dragging its catalog entry also moves the existing perk instead of duplicating it.
- Drag a slot's perk back onto the catalog to unequip, or right-click its slot. Existing allocated points remain reserved until refunded.
- A drop onto a locked slot is rejected without changing the loadout. Select/hover a locked slot for an outstanding unlock milestone.
- Use the minus, plus and +10 controls below the ring to adjust the selected generic perk. Save applies edits; Discard restores the accepted loadout. Escape cancels an active drag before closing the menu.
- The layout scales to the screen, and a temporary transparent input blocker prevents clicks reaching the game's menu beneath it. The blocker is removed when the menu closes or a raid begins. Icons/styles are cached once, and headless hosts do not load menu assets.

This UI update remains compatible with the 0.2.1 backend and headless plugin. Existing installations can update only the human clients' `TraktorPerks.Client.dll`. The full package also includes the backend startup fix. `Preview/PerkMenu-Preview.png` is a design render using sample numbers, not an in-game screenshot or a live profile.

## 0.2.1 startup fix

Pocket templates now register during `OnLoadOrder.Preload`, before SPT loads profiles and records the item database. Version 0.2.0 registered them too late during `PostLoad`, causing the startup error about items added after profiles loaded. Pocket IDs and the save format are unchanged. Updating only `user/mods/TraktorPerks/TraktorPerks.Server.dll` and restarting the backend fixes this issue; the 0.2.0 client remains compatible. Preserve the existing `data` folder.

## Install

Use the matching files from `TraktorPerks-0.5.0.zip` or `dist`:

- Copy `BepInEx` into each human player's game folder.
- Copy the same `BepInEx` folder into the Fika headless game folder. This is the companion needed for armor wear and other players' sound effects; it detects headless mode and does not open a menu or give the host dummy player perks.
- Copy `user` into the backend folder containing `SPT.Server.exe`. In this setup that is `D:\SPT\SPT_Runtime`.
- Start the backend before launching or restarting all game clients and the headless host. New pocket templates must be loaded by every participant.
- Press **F6** outside a raid to open the perk menu. Change the key in **F12 > Traktor Perks > UI > Open Perks**.

The menu is available in the main menu and hideout. It closes when a raid loads, cannot open during raids or scav raids, and the backend rejects raid saves. The prestige button reported earlier belongs to another mod and was not changed.

## Slots and points

One slot is available immediately. Each of these turned-in quests grants one more, for **seven slots** total:

- The Punisher - Part 6
- Crisis
- Collector
- Quiet Days In Norvinsk (Lotus)
- ISB Elite Agent (Aishi)
- Trouble in the Big City (Lightkeeper)

Point budget = **saved PMC level × (prestige + 1) + earned quest point rewards**. Quest rewards are permanent, awarded once when the quest is turned in, independent of equipping its perk, and never multiplied by prestige. Already completed quests count on first use. All unique quests together grant 80 bonus points.

Generic perks start at 1% when equipped. Each upgrade adds one whole percentage point. Healing and carry capacity cost two points per upgrade; all others cost one. One spare point cannot buy half an upgrade. Caps include the free 1% baseline. Redistribution is free. Unique perks have fixed effects, cost no upgrade points, and use the same slots. Duplicate perks are prohibited.

Drag a generic or quest perk into an unlocked hexagonal slot, allocate upgrades in its details panel, then **Save loadout**. Unsaved edits do not affect gameplay. Unused generic allocations remain reserved if their perk is unequipped; refund them to reuse those points.

Unlocks observed by this mod persist through prestige. Past completions erased before first installation cannot be reconstructed. If a level/prestige change reduces the budget below spending, points are refunded. Existing 0.1.0 saves migrate with old perk IDs and milestone positions preserved; points beyond the new caps and odd points from the new healing cost become unspent.

## Generic perks

| Perk | Points per 1% | Maximum bonus |
| --- | ---: | ---: |
| Damage reduction | 1 | 35% |
| Stamina regeneration | 1 | 100% |
| Passive health regeneration | 2 | 10% max HP per minute |
| Metabolism reduction | 1 | 25% |
| Recoil reduction | 1 | 10% |
| Ergonomics | 1 | 15% |
| Medkit usage speed | 1 | 30% |
| Carry capacity | 2 | 50% |
| Combat skill XP | 1 | 200% |
| Weapon mastery XP | 1 | 200% |
| Weapon skill XP | 1 | 200% |
| Physical skill XP | 1 | 200% |
| Mental skill XP | 1 | 200% |
| Practical skill XP | 1 | 200% |

- Damage reduction applies to incoming hits and direct HP loss, including environmental/effect damage. It does not prevent scripted death or resurrect the PMC.
- Stamina increases positive natural body and arm stamina regeneration. It does not reduce costs or refill oxygen.
- Healing restores each living body part by its maximum HP percentage per minute. Destroyed parts remain destroyed; bleeding and other effects are not removed.
- Metabolism reduces negative energy/hydration changes processed during the health update. Food and drink gains are unchanged.
- Carry capacity increases weight thresholds; item weights stay unchanged.
- Medkit speed affects medkit duration and animation, not surgery or food/drink use.
- XP bonuses apply to earned action XP, after the game's normal modifiers. Loading profiles or assigning absolute XP totals is not multiplied. +200% means 3x XP. Other mods may apply additional modifiers.

XP groups:

| Group | Included skills |
| --- | --- |
| Combat | Throwing, Recoil Control, Aim Drills, Troubleshooting |
| Weapon | Pistol, Revolver, SMG, Assault, Shotgun, Sniper, LMG, Melee, DMR |
| Physical | Endurance, Strength, Vitality, Health, Metabolism, Stress Resistance, Immunity |
| Mental | Perception, Intellect, Attention, Charisma |
| Practical | Covert Movement, Surgery, Search, Mag Drills, Light Armor, Heavy Armor, Weapon Maintenance |
| Mastery | Weapon mastery from weapon use |

## Unique perks

| Perk | Quest | Bonus points | Fixed effect |
| --- | --- | ---: | --- |
| RUAF Efreitor | The Art of Explosion | 5 | Eastern weapons: +10% reload speed and ergonomics, -10% recoil |
| Attending | Health Care Privacy - Part 6 | 3 | Positive stim chance ×1.10; negative chance ×0.90, bounded to 0–100% |
| Free Spirit | Is This a Reference? | 8 | +10% movement speed |
| Addict | Pyramid Scheme | 2 | +15% positive stim duration |
| UNTAR CPL | Peacekeeping Mission | 3 | NATO weapons: +10% reload speed and ergonomics, -10% recoil |
| WeaponSmith | Gunsmith - Part 25 | 10 | -25% weapon wear from shooting |
| Model | Booze | 5 | -25% armor wear |
| Well Fed | Swift One | 15 | Salty Dog sausage grants 0.5 energy/sec for 300 sec; Pevko grants 0.5 hydration/sec for 300 sec |
| Gladiator | Against the Conscience - Part 2 [PVE ZONE] | 2 | +10% bullet damage; +100% melee damage |
| Simp | Light Of The Lotus - Part 20 | 6 | Pocket 2 and pocket 3 each gain one column |
| MTF Operator | [CONTAINMENT BREACH] Targeting Leadership | 15 | -5% incoming damage, -25% armor wear, -10% shooting wear, +5% positive stim duration |
| Gunner | Discombobulate | 2 | LMGs: +20% reload speed, -20% recoil |
| Hooded Man | Snatch | 4 | -30% identifiable PMC action sound volume and AI sound strength |

Bonuses within this mod add together. Model + MTF gives 50% armor wear reduction; WeaponSmith + MTF gives 35% shooting wear reduction; Addict + MTF gives 20% positive stim duration. Negative stim durations are unchanged. Generic damage reduction at its cap plus MTF gives 40% total damage reduction.

Eastern and NATO classification comes directly from **Skills Extended's live weapon lists**, including its modded weapons. Install Skills Extended on human clients for those perks. If those lists are unavailable, national weapon bonuses remain inactive and a warning is logged. Gunner uses the game's MachineGun/LMG weapon classification. Well Fed refreshes its energy/hydration timer on another completed consumption of the relevant item; the two timers are independent and do not stack with themselves. Timers end on leaving the player instance and do not persist between raids.

### Simp safeguards

Empty **all pockets, including special slots**, before equipping or removing Simp. The menu asks you to **Save and quit**, then relaunch the game. Existing pocket item IDs and inventory children are preserved; the backend selects a separate expanded template for that profile. Original pocket templates are never resized globally. Unsupported pocket layouts are rejected.

A pending pocket change is journaled before profile saving and recovered before inventory delivery on the next login. Recovery refuses to shrink occupied pockets. If interrupted, relog and reopen the menu; if instructed, empty pockets first. Back up the entire profile and perk data together. **Unequip Simp and relog before uninstalling this mod**, so the profile no longer references its custom pocket template.

### Hooded Man coverage

Covers identifiable player footsteps/prone movement, landing, equipment/interaction/healing sounds, voiced phrases, guns and tails, vanilla AI hearing, and the installed SAIN hearing API. Detached door/object impacts, later explosions and other world sounds can lose their originating PMC; these are left unchanged when ownership is unavailable. New sound emitters introduced by other mods may need an additional integration. This is the limitation agreed for this prototype.

## Backend and Fika behavior

The backend derives level, prestige, turned-in quests and allowed loadouts from the requesting profile. It validates revisions, budgets, caps, slot limits and unlocks. Quest IDs are fixed to the installed game/custom quest versions used for this implementation; missing quest definitions are shown in the menu instead of guessed matches.

Per-profile state is stored in `user/mods/TraktorPerks/data/<session-id>.json`, alongside previous `.bak` saves and any pending pocket recovery intent. Preserve this directory when updating. Client-submitted unlocks and reward flags are not trusted. This is not an anti-cheat system: other client mods can alter gameplay independently.

Each human client applies its own gameplay effects. Armor wear is adjusted where Fika calculates it, before native durability replication; this requires the companion on the headless host and matching client plugins. Other players' armor/noise effects are fetched only for members of the backend's Fika match. Cache misses use saved profile progression. The dummy headless player receives no perks.

Normal refresh is every 15 seconds, with a 90-second snapshot expiry. Registration triggers an earlier roster refresh. Effects stop when their accepted snapshot expires. Health/food regeneration ticks once per second; there are no per-frame world-wide player/item searches. Cached carry/reload values refresh only on player, weapon or relevant bonus changes. Native game and optional mod hooks still add overhead; actual performance and synchronization require live testing.

## Build and verification

Run `./build.ps1` from this folder. It builds both DLLs, checks installed hook compatibility, runs rules/backend/pocket tests against synthetic profiles, and packages `dist` and the ZIP. Installed assembly references currently point to `D:\SPT`; adjust project HintPaths and the hook check parameter for another installation. Test saves are confined to the test output folder; they never modify live profiles.

Builds and automated checks do **not** establish live Fika compatibility. Live testing is still needed for two human players with different loadouts and the headless companion: confirm each perk's measured effect, sound attribution, armor durability on all peers, pocket relog round trips, extraction persistence, reconnect, transit and prestige. Test one effect at a time; the original menu's god mode, infinite stamina or XP multipliers can mask or compound the perk effects.

