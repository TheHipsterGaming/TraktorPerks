# Traktor Perks

A configurable PMC perk system for **SPT 4.1.x**, with client and server components, **Fika co-op**, and **headless host support**.

Build your PMC around damage resistance, recovery, weapon handling, and skill progression. Choose from **27 perks**, start with **one slot**, and unlock up to **seven slots** through quests. Earn upgrade points from your PMC level, prestige, and completed quests, then redistribute them to suit your loadout.

**Current release: 1.0.0**

**F11** opens the loadout editor outside raid and a read-only perk overview during a PMC raid. Server administrators configure progression and weapon lists through **Mod Pages > Traktor Perks**.

![Traktor Perks loadout menu](Preview/PerkMenu-Preview.png)

*Layout preview using sample values. Available perks, slots, and bonuses depend on your profile, installed mods, and server settings.*

## Contents

- [Quick start](#quick-start)
- [Features](#features)
- [Requirements and dependencies](#requirements-and-dependencies)
- [Installation](#installation)
- [Getting started](#getting-started)
- [Progression](#progression)
- [Perks](#perks)
- [Server configuration](#server-configuration)
- [Skills Extended list transfers](#skills-extended-list-transfers)
- [Explicit weapon assignments](#explicit-weapon-assignments)
- [Optional mod integrations](#optional-mod-integrations)
- [Updating and uninstalling](#updating-and-uninstalling)
- [Troubleshooting and limitations](#troubleshooting-and-limitations)
- [Building from source](#building-from-source)

## Quick start

1. Download **`TraktorPerks-1.0.0.zip`** from the project's releases.
2. With the backend and game closed, copy **`BepInEx`** into each human client's game folder. Copy it into the headless game folder too, if used.
3. Copy **`user`** into the backend folder containing **`SPT.Server.exe`**, normally **`SPT_Runtime`**.
4. Start the backend, then the game clients. Press **F11**, equip a perk, and click **Save loadout**.

Use the same release on the backend, all human clients, and any headless host. For full paths, see [Installation](#installation). For an existing installation, see [Updating](#updating) before replacing files.

## Features

- **Up to seven perk slots**, displayed as hexagons around the loadout ring.
- **Drag-and-drop loadouts** with swapping, right-click removal, search, and separate generic/quest perk catalogs.
- **Read-only raid overview** on the assigned menu key: active perks on the left and combined bonuses on the right, with overlapping effects added together.
- **14 generic perks** with configurable caps and point costs per percentage point.
- **13 quest perks**, subject to their quests and optional content mods being available.
- **Level and prestige progression**, with a configurable point bonus per prestige and permanent quest bonus points.
- **Free point redistribution** without an in-game currency cost.
- **Separate prestige settings** for retaining unlocked slots and retaining quest perks.
- **Built-in Mod Pages configuration**, including resets for generic caps, point costs and unique perk percentages.
- **21 configurable unique-perk percentages**, with separate controls for individual bonuses.
- **Automatic UNTAR and RUAF weapon detection** for Base Game, WTT Content Backport, WTT Armory and Aishi, plus custom lists and separate Skills Extended Import/Export Add and Override actions.
- **Automatic Lotus and Aishi detection**, with hidden unavailable perks and X-marked slots explaining which mod is needed.
- **Server-validated loadouts** and per-profile progression saves.
- **Fika headless support** for effects that must be applied by the raid host.

The loadout editor is available in the **main menu and hideout** and closes when a raid loads. During a living PMC raid, the assigned key opens a **read-only active-perk overview**. Loadout editing and saving remain unavailable in raid. Scavs and headless hosts do not display the raid overview.

## Requirements and dependencies

Use the release built for your SPT version. The current project targets **SPT 4.1.x**; it is not intended for SPT 4.0 or the live Escape from Tarkov client.

### Required

| Component | Requirement |
| --- | --- |
| SPT | A compatible SPT 4.1 installation, including its normal BepInEx/client components |
| Traktor Perks server component | Installed on the SPT backend, including for solo play |
| Traktor Perks client component | Installed on every human game client using the mod |
| Headless companion | Install the same client DLL on the Fika headless game instance when using a headless host |

**Traktor Perks is standalone.** No separate Mod Pages plugin is needed.

### Optional integrations

| Mod | What it enables |
| --- | --- |
| Fika | Co-op and headless hosting. Use compatible Fika client/server versions for your SPT release. |
| Skills Extended | Imports or exports its NATO and Eastern weapon lists, with separate Add and Override modes. Exports use its save API. Built-in automatic detection and manual Traktor lists work without it. |
| WTT Content Backport / WTT Armory | Automatic detection of registered weapons from each pack, with separate NATO and Eastern grouping |
| Lotus | The Quiet Days In Norvinsk slot milestone and the Simp perk |
| Aishi | The ISB Elite Agent slot milestone, availability of the Aishi-dependent MTF perk, and automatic UNTAR eligibility for Aishi weapons, with the explicit RUAF exceptions listed below |
| BepInEx ConfigurationManager | Optional F12 interface for changing the menu key; F11 works without it |
| Additional quest content | Required wherever it supplies a listed unlock quest. MTF Operator also needs the quest content providing **[CONTAINMENT BREACH] Targeting Leadership**. |
| SAIN | Integration with its AI hearing API where supported; SAIN is not required for the perk system |

Install optional mods according to their own instructions, including their dependencies. Having a mod installed does not automatically complete its quests.

## Installation

Download **`TraktorPerks-1.0.0.zip`**, rather than GitHub's **Code > Download ZIP** source archive. Close the backend, game clients, and headless instance before copying the files.

### 1. Install the client component

Copy the release archive's **`BepInEx` folder** into each human player's game folder—the folder containing `EscapeFromTarkov.exe`.

The resulting DLL path should be:

```text
<game folder>/BepInEx/plugins/TraktorPerks/TraktorPerks.Client.dll
```

If you use a **Fika headless host**, copy the same `BepInEx` folder into that host's game folder too. The plugin detects headless mode and does not open a perk menu for the host's dummy player.

### 2. Install the server component

Copy the release archive's **`user` folder** into the backend folder containing `SPT.Server.exe`. In a standard SPT 4.1 layout, this is **`SPT_Runtime`**.

The resulting server files should be:

```text
<backend folder>/user/mods/TraktorPerks/
├── TraktorPerks.Server.dll
└── config.json                 # installation defaults
```

Do not place the archive's `user` folder in the game root when your backend is inside `SPT_Runtime`.

For a combined game/backend installation, the layout is typically:

```text
<game folder>/
├── EscapeFromTarkov.exe
├── BepInEx/
│   └── plugins/TraktorPerks/TraktorPerks.Client.dll
└── SPT_Runtime/
    ├── SPT.Server.exe
    └── user/mods/TraktorPerks/
        ├── TraktorPerks.Server.dll
        └── config.json
```

For a remote backend, install the server files on that machine. Each human client and headless game instance still needs the client DLL.

### 3. Start the mod

1. Start the backend first.
2. Launch the human clients and headless instance, if used.
3. Load your PMC profile and press **F11** outside a raid.

Use matching **1.0.0** server, client, and headless files. For an existing installation, follow [Updating](#updating) to preserve your settings and progression. Existing key bindings are retained; updating does not replace a previously saved F6 or custom binding with F11.

After startup, live settings and progression are stored separately from the replaceable mod files:

```text
<backend folder>/user/TraktorPerks/
├── config.json                 # active server settings
└── data/                       # per-profile progression and recovery journals
```

## Getting started

1. Press **F11** in the main menu or hideout (or your saved F12 binding).
2. Select a perk to read its effect and unlock requirement.
3. Drag an unlocked perk from the catalog into an available hexagonal slot.
4. Use **−**, **+**, and **+10** to adjust generic perk upgrades.
5. Click **Save loadout** to apply your changes.

Drag between occupied slots to swap perks. Right-click a slot, or drag its perk back into the catalog, to unequip it. **Discard / Refresh** restores the accepted loadout. **Refund points** makes allocated points available for redistribution.

Unequipping a generic perk does **not** automatically refund its allocated points. Refund or reduce its allocation to spend those points elsewhere.

### Controls

| Control | Action |
| --- | --- |
| **F11**, or your assigned key | Open/close the loadout editor outside raid; toggle the read-only overview while alive as a PMC in raid |
| Drag a perk into an unlocked hexagon | Equip it; dragging between occupied slots swaps their perks |
| Right-click an equipped slot | Unequip the perk; allocated upgrades remain until refunded |
| **− / + / +10** | Change a generic perk's allocation |
| **Refund points** | Clear generic allocations in the draft; save to apply the refund |
| **Save loadout** | Apply the edited loadout outside raid |

With BepInEx ConfigurationManager installed, change the opening key under **F12 > Traktor Perks > UI > Open Perks**. Otherwise, close the game and edit the **UI / Open Perks** entry in `BepInEx/config/com.traktor.perks.client.cfg` after the plugin's first launch.

### Viewing active perks in raid

Press the assigned menu key (**F11** by default) while alive in a PMC raid to toggle the active-perk overview. The left panel lists the perks currently providing effects from your saved loadout. The right panel combines matching bonuses: for example, 35% generic damage reduction plus 5% from MTF Operator displays **40% incoming damage reduction**. Reductions stop at 100%, matching the gameplay modifiers.

Reload speed, ergonomics, recoil and weapon-wear totals follow your **held firearm**. Only matching UNTAR, RUAF and LMG bonuses are included; a weapon in both national lists receives both equipped bonuses. Switching weapons refreshes the display within approximately a quarter second. Without a firearm, those weapon totals are omitted while the equipped perks remain listed.

Stim chance changes are labeled relative to the existing chance. Health regeneration is labeled as maximum HP per minute. Well Fed shows its separate energy/hydration timers when triggered, or its activation condition while waiting. The overview includes Traktor Perks bonuses; native skills, equipment and other mods are not included in its totals.

The raid overview has no editing, saving, dragging or refund controls. It does not unlock the cursor or intercept gameplay input, and **the raid continues while it is visible**. Press the assigned key again or Escape to close it. It also closes on death, raid exit, or loss of application focus. If the cached profile expires without a successful refresh, inactive effects disappear from the overview.

For **UNTAR CPL** and **RUAF Efreitor**, configure eligible weapons in the server's Mod Pages weapon tabs. Automatic mode detects supported weapons independently of Skills Extended and merges its list when available. You can also edit lists manually or use the Skills Extended transfer buttons. Explicitly saved empty lists stay empty apart from required Aishi UNTAR eligibility.

## Progression

### Perk slots

You start with **one slot**. Each of these turned-in quests unlocks one additional slot:

| Quest | Content requirement |
| --- | --- |
| The Punisher - Part 6 | Base quest content |
| Collector | Base quest content |
| Quiet Days In Norvinsk | Lotus |
| Crisis | Base quest content |
| ISB Elite Agent | Aishi |
| Trouble in the Big City | Base quest content |

Quests must be **completed and turned in**. Starting a quest or completing its objectives without turning it in is insufficient.

Without Lotus or Aishi, the corresponding milestone cannot grant a slot. Its unavailable position displays an **X** with an instruction to install the missing mod. The other milestones remain usable.

### Perk points

```text
Point budget = PMC level × (1 + prestige level × prestige point bonus) + earned quest bonus points
```

The prestige point bonus defaults to **1**. For example, level 20 at prestige 2 provides **60 level-based points**, plus earned quest bonus points. With the bonus set to **2**, that same profile has **100 level-based points**. A bonus of **0** disables the prestige increase while keeping one point per PMC level.

- Generic perks have a free **1% baseline** when equipped.
- Each upgrade adds **one percentage point**, up to the configured cap.
- By default, damage reduction, healing and carry capacity cost **two points per upgrade**. Other generic perks cost one. Each generic perk's cost is separately configurable from **1 to 1000 points per extra 1%**.
- One spare point cannot purchase half of a two-point upgrade.
- Quest perks use a slot but cost no upgrade points.
- Quest bonus points are awarded once when their quests are turned in, even if the associated perk is never equipped.
- Quest bonus points are permanent and are **not multiplied by prestige**.

For example, **5% damage reduction costs 8 points**: the first 1% is free, followed by four upgrades at two points each. Its default 35% cap includes that free baseline.

Both prestige retention options default to enabled. Server administrators can independently reset unlocked slots or quest-perk access on the **next prestige**. Permanent quest bonus rewards remain earned once, regardless of either option.

Previously erased quest history cannot be reconstructed if it was lost before Traktor Perks first recorded it.

## Perks

All values below are **defaults**. Server settings can change generic caps, point costs and the percentage bonuses on unique perks.

### Generic perks

| Perk | Effect | Default cap | Points per +1% |
| --- | --- | ---: | ---: |
| Damage reduction | Reduces incoming damage | 35% | 2 |
| Stamina regeneration | Increases body and arm stamina recovery | 100% | 1 |
| Passive health regeneration | Restores a percentage of each living body part's maximum HP per minute | 10%/minute | 2 |
| Metabolism reduction | Reduces energy and hydration drain | 25% | 1 |
| Recoil reduction | Reduces weapon recoil | 10% | 1 |
| Ergonomics | Increases weapon ergonomics | 15% | 1 |
| Medkit usage speed | Speeds up medkit use | 30% | 1 |
| Carry capacity | Increases carried-weight thresholds | 50% | 2 |
| Combat skill XP | Increases earned combat skill experience | 200% | 1 |
| Weapon mastery XP | Increases earned weapon mastery experience | 200% | 1 |
| Weapon skill XP | Increases earned weapon skill experience | 200% | 1 |
| Physical skill XP | Increases earned physical skill experience | 200% | 1 |
| Mental skill XP | Increases earned mental skill experience | 200% | 1 |
| Practical skill XP | Increases earned practical skill experience | 200% | 1 |

Caps include the free baseline. **+200% XP means 3× XP**, before any additional changes from other mods. XP perks affect earned action experience, not profile loading or direct assignments of absolute XP totals.

Healing does not restore destroyed body parts or remove bleeding. Carry capacity changes weight thresholds rather than item weights. Medkit speed does not extend to surgery or food/drink use.

### Quest perks

| Perk | Unlock quest | Bonus points | Default effect |
| --- | --- | ---: | --- |
| RUAF Efreitor | The Art of Explosion | 5 | Eligible Eastern weapons: +10% reload speed, +10% ergonomics, −10% recoil |
| Attending | Health Care Privacy - Part 6 | 3 | Positive stim chances +10%; negative chances −10%, relative to their existing chances |
| Free Spirit | Is This a Reference? | 8 | +10% movement speed |
| Addict | Pyramid Scheme | 2 | +15% positive stim duration |
| UNTAR CPL | Peacekeeping Mission | 3 | Eligible NATO weapons: +10% reload speed, +10% ergonomics, −10% recoil |
| WeaponSmith | Gunsmith - Part 25 | 10 | −25% weapon wear from shooting |
| Model | Booze | 5 | −25% armor wear |
| Well Fed | Swift One | 15 | Salty Dog sausage grants 0.5 energy/second for 300 seconds; Pevko grants 0.5 hydration/second for 300 seconds |
| Gladiator | Against the Conscience - Part 2 [PVE ZONE] | 2 | +10% bullet damage; +100% melee damage |
| Simp | Light Of The Lotus - Part 20 | 6 | Pocket 2 and pocket 3 each gain one column |
| MTF Operator | [CONTAINMENT BREACH] Targeting Leadership | 15 | −5% incoming damage, −25% armor wear, −10% shooting wear, +5% positive stim duration |
| Gunner | Discombobulate | 2 | LMGs: +20% reload speed, −20% recoil |
| Hooded Man | Snatch | 4 | −30% identifiable PMC action noise |

Compatible bonuses within Traktor Perks add together. At their defaults, Model + MTF gives **50% armor wear reduction**, while WeaponSmith + MTF gives **35% shooting wear reduction**. Combined reductions stop at 100%.

Attending changes existing probabilities: a 50% positive chance becomes 55% at its default bonus. Duration bonuses affect positive stim effects only. Well Fed's two timers refresh independently when the relevant item is consumed; they do not stack with themselves or persist between raids.

Simp and Well Fed have no percentage bonuses, so their pocket layout and fixed recovery behavior are not changed by the unique percentage settings.

## Server configuration

Open the SPT backend web panel, sign in as an **administrator**, then select **Mod Pages > Traktor Perks**. The page route is `/traktor-perks`.

### Perks / Prestige

- Set caps for all 14 generic perks.
- Set the **points per extra 1%** separately for all 14 generic perks. The free 1% when equipped remains free.
- Set **Extra points per PMC level for each prestige** from 0 to 1000. The page shows an example of the resulting budget. This setting changes the point budget immediately on player refresh; it does not wait for the next prestige.
- Change all 21 unique-perk percentage bonuses, including individual bonuses within multi-effect perks.
- Independently enable **Keep unlocked perk slots through prestige** and **Keep unlocked quest perks through prestige**.
- Use **Reset cap defaults**, **Reset cost defaults** or **Reset unique defaults** to restore those values in the draft.

Click **Save settings** to apply edits or resets. **Discard / Reload** cancels unsaved changes. Each reset preserves the other settings, weapon lists, and prestige choices.

Lowering a generic cap refunds excess upgrades. Raising a cap permits more upgrades without granting free points. Changing authoritative settings or progression can refresh the player's unsaved loadout draft to keep it consistent with the server.

Changing point costs reprices existing upgrades without changing their percentages. If increased costs or a reduced prestige bonus put an allocation over budget, all generic upgrades are refunded for redistribution; equipped perks keep their free baseline, and earned quest rewards are preserved. Old config files inherit the current defaults when new settings are absent.

Damage reduction's default price is **2 points per extra 1%**. Missing costs and untouched older default price sets adopt this price. Customized price sets are preserved; use **Reset cost defaults** to apply current defaults to them. Deliberate overrides, including a cost of 1, remain configurable and survive restarts.

### Weapon tabs

The **UNTAR CPL Weapons** and **RUAF Efreitor Weapons** tabs let administrators search registered weapons by name or template ID and select eligible templates.

Automatic mode works without Skills Extended and detects four sources: **Base Game**, **WTT Content Backport**, **WTT Armory** and **Aishi**. Each source card shows installed status and the number of registered/matching weapons. Use **Add detected** to merge a source's matching group into a manual list, or **Use automatic detection** to restore automatic selection for that perk. Filter by source to inspect its individual weapons. Changes remain in the draft until **Save settings**.

Detection uses built-in SPT 4.1 proficiency defaults, actual weapon identities and clone relationships from loaded content. Western and Eastern weapons are classified separately; the clone donor does not override a recognized weapon identity. Only registered weapon templates are selected. Attachments are excluded even when their mod used a firearm as a cloning donor. Unclassified templates remain available for manual selection. Aishi's general rule makes its registered custom weapons and preset-root templates eligible for UNTAR, except templates with an explicit RUAF-only assignment.

### Explicit weapon assignments

Some templates have explicit perk-group assignments independent of manufacturer. These take priority over automatic classification, imported Skills Extended group labels and general Aishi eligibility. The opposite weapon tab marks them **UNTAR ONLY** or **RUAF ONLY** and prevents selection there. These are eligibility assignments; a perk still needs to be unlocked and equipped to provide its bonus.

<details>
<summary>View the five UNTAR-only and seven RUAF-only template IDs</summary>

| Group | Explicitly assigned template IDs |
| --- | --- |
| UNTAR | `676bf44c5539167c3603e869`, `67748ec2e6a045dc97e2f978`, `6661012d16fbd2fb75408f87`, `602a9740da11d6478d5a06dc`, `62e14904c2699c0ec93adc47` |
| RUAF | `5bfea6e90db834001b7347f3`, `628b9c37a733087d0d7fe84b`, `628b5638ad252a16da6dd245`, `628a60ae6b1d481ff772e9c8`, `65fb023261d5829b2d090755`, `661ceb1b9311543c7104149b`, `661cec09b2c6356b4d0c7a36` |

</details>

Existing manual selections for these templates move to the correct group when settings load, and the next **Save settings** persists the corrected lists. Automatic mode stays automatic; this does not force all corrected weapons into intentionally empty manual lists. Import Add and Import Override also correct these entries when an older Skills Extended config lists them in the opposite group. Export Override can write the corrected effective selection back to Skills Extended; Export Add continues to preserve existing external entries.

A missing weapon-list setting (`null`) enables automatic mode and, if available, merges the active Skills Extended list. An explicit list preserves manual choices; an explicit empty list disables that perk's manual weapon eligibility, apart from forced Aishi UNTAR eligibility. If an older configuration saved an empty list, click **Use automatic detection**, then **Save settings**, in each weapon tab. An unavailable Skills Extended API reports a warning while built-in detection remains active.

### Skills Extended list transfers

When Skills Extended is present, each weapon tab provides four transfer actions. UNTAR corresponds to its **NATO** list; RUAF corresponds to its **Eastern** list.

| Action | Result |
| --- | --- |
| **Import Add** | Merge Skills Extended's registered weapon entries into the editable Traktor draft, keeping current choices. |
| **Import Override** | Replace the editable Traktor draft list with Skills Extended's registered weapon entries. An empty source creates an explicit empty manual list. |
| **Export Add** | Merge the current effective Traktor selection into Skills Extended's matching list. Preserve its existing entries, including currently unavailable templates. An empty selection makes no changes. |
| **Export Override** | Replace Skills Extended's matching list with the current effective Traktor selection. Entries not selected are removed, including currently unavailable templates. An empty effective selection clears that list. |

Imports do not change Skills Extended's config and require **Save settings** to apply the Traktor draft. Both import modes respect [explicit weapon assignments](#explicit-weapon-assignments), correcting entries that an older Skills Extended config puts in the opposite group. Automatic Aishi UNTAR eligibility still applies except to the RUAF-only templates.

Both exports use the current effective selection, including automatic Aishi UNTAR selections. They preserve the other Skills Extended proficiency group and unrelated settings, and avoid rewriting an already matching list. The export result reports additions and, for Override, removals. **Export Add preserves existing Skills Extended entries even if they conflict with the corrected Traktor assignments; use Export Override in both tabs to synchronize those lists.**

Export saves Skills Extended's config **immediately**; it does not save the Traktor draft, which still needs **Save settings**. Export is restricted to signed-in administrators. It uses Skills Extended's configuration save API, including its conflict checks and server-side refresh. **Restart connected game clients** to load the updated Skills Extended settings; no backend restart is needed. Other open Skills Extended editors may need to reload after export. Versions without a compatible save API show an explanation instead of writing config files directly. Import/export buttons are hidden when Skills Extended is absent.

Eligibility uses **weapon template IDs**. All copies using a selected template are affected. Weapons without an explicit group restriction can belong to both groups; equipped bonuses from both perks add together.

Settings are stored in:

```text
<backend folder>/user/TraktorPerks/config.json
```

Saved changes normally reach local clients within approximately **15 seconds**. Remote armor/noise effects follow the next peer refresh. Settings edits do not require a backend restart.

The `config.json` shipped inside the mod folder is used to initialize or migrate settings. Once the persistent config above exists, replacing package defaults does not overwrite it. Use Mod Pages for live changes; manual edits to the persistent file require a backend restart.

## Optional mod integrations

### Lotus and Aishi

Detection uses loaded server mods rather than their folder names.

- Without **Lotus**, Simp is hidden and the Lotus slot milestone is unavailable.
- Without **Aishi**, MTF Operator is hidden and the Aishi slot milestone is unavailable.
- Unavailable slots show an **X** and an installation instruction.
- Earned quest progress, permanent bonus rewards, and saved allocations are retained when a mod is absent.
- Unsupported perks and slots stop applying effects. The editable loadout draft removes unsupported entries; saving commits those removals.

Reinstalling an optional mod restores retained progression. Installing or removing content mods requires the usual backend/game restart.

### Automatic Aishi weapon eligibility

Registered Aishi weapons are automatically included in UNTAR and marked **Aishi / Automatic** in its weapon tab, except explicit RUAF-only templates. General automatic UNTAR entries cannot be unchecked while Aishi is installed. A RUAF-only template keeps its Aishi source label but is eligible only in the RUAF group. Attachments and unregistered items are excluded.

Some Aishi presets reuse a vanilla root template. In those cases, every weapon using that template becomes eligible, including copies obtained elsewhere.

### Simp pocket changes

**Empty all pockets, including special slots, before equipping or removing Simp.** Use the menu's **Save and quit** action, then relaunch the game to load the updated pocket layout. A backend restart is not needed for each change.

Pocket changes preserve existing inventory item IDs and use a separate template for the profile. Unsupported layouts are rejected. Interrupted changes are recovered during profile loading.

If Lotus is removed while expanded pockets still contain items, Traktor Perks preserves that expansion until it can be removed safely. Empty the pockets, then save and relaunch as instructed by the menu.

If an update deleted the old perk data while the profile still has recognized expanded pockets, the menu now opens in a recovery state. Login and background refreshes preserve the pocket template, item IDs, and contents. Empty every pocket and use **Save and quit** to remove the expansion, or re-equip the pocket perk if it is unlocked and available to keep the existing layout. A lost loadout is reconstructed only from current profile progression; deleted point allocations and erased historical quest rewards cannot be recovered without a backup. Existing corrupt saves are reported rather than silently reset.

### Fika and headless hosting

Each human client applies its own perks. The headless companion handles host-side effects such as armor wear and other players' sound effects. Its dummy player receives no perks and opens no menu.

Keep the backend, human clients, and headless installation on matching releases. Weapon catalogs and mod-source discovery are cached; runtime weapon eligibility uses cached template-ID sets rather than per-frame item scans.

## Updating and uninstalling

### Updating

1. Stop the backend and all game/headless instances.
2. Back up your SPT profile and **`user/TraktorPerks`** folder together.
3. Replace the mod files with the matching release files. Keep **`user/TraktorPerks`**: it contains live settings, progression, backups, and pending pocket recovery.
4. Start the backend, then relaunch the game clients and headless instance.

Per-profile progression is stored under:

```text
<backend folder>/user/TraktorPerks/data/
```

**Upgrading a legacy installation that stored data inside the mod folder:** preserve `user/mods/TraktorPerks/data` and its `config.json` through the first backend startup with **1.0.0**. The current release migrates existing saves, backups, and pocket recovery journals automatically, including profiles that have not logged in. An intermediate release is not required. Old files remain as fallback backups. After migration, replacing the installed mod folders no longer deletes live progression or settings.

If the old files were deleted before migration, their exact contents cannot be restored automatically. Pocket recovery still keeps recognized expanded inventories usable and safe.

When upgrading from **Winters Perks**, remove its old client/server DLLs so both mods are not loaded together. Preserve `user/mods/WintersPerks/data` through the first backend startup; those saves are also migrated automatically. Existing persistent saves take precedence over old copies. Older mod versions do not read the new storage location, so back up before downgrading.

### Uninstalling

**Unequip Simp, empty pockets as required, save, and relaunch before removing Traktor Perks.** This lets the backend restore a normal pocket template before its custom template is removed.

Then stop all instances and remove the Traktor Perks DLLs. Keep a backup of your profile, config, and progression data if you may reinstall later.

## Troubleshooting and limitations

| Problem | Check |
| --- | --- |
| F11 does not open the menu | Confirm the client DLL is installed and check its F12 key setting. Outside raid it opens the editor; while alive as a PMC in raid it opens a read-only overview. Existing saved bindings, including F6, are retained. Scavs and headless instances do not display the raid overview. |
| A quest perk is missing | Check whether its required content mod is loaded. Simp and MTF Operator are hidden without Lotus and Aishi respectively. |
| A perk will not unlock | The listed quest must exist in the installed content and be turned in. Missing quest definitions are reported rather than guessed. |
| UNTAR/RUAF does not affect a weapon | Check its template in the corresponding Mod Pages list and save the settings. Skills Extended is optional. Restore automatic detection, add a detected source, import a list, or select the weapon manually as needed. |
| A weapon checkbox is disabled | **UNTAR ONLY / RUAF ONLY** marks an explicit group assignment. **Aishi / Automatic** marks a required UNTAR entry while Aishi is installed. |
| Weapon lists are empty without Skills Extended | Use **Use automatic detection > Save settings** in each weapon tab. Built-in detection works without Skills Extended; a saved empty manual list intentionally stays empty. |
| Skills Extended transfer buttons are missing | Skills Extended must be loaded on the backend. Export also needs its compatible configuration save API. |
| An export did not change the in-game proficiency bonuses | Restart connected game clients to reload Skills Extended's settings. Export saves immediately; importing into Traktor still requires **Save settings**. |
| Reload bonuses are cancelled | Another mod may overwrite the game's reload speed and cancel perk bonuses. Disable competing reload overrides when testing, or configure them to multiply the incoming speed. |
| A pocket change is rejected | Empty normal pockets and special slots. Follow the save-and-relaunch prompt. Preserve any pending recovery files. |
| The mod folder was deleted with the pocket perk equipped | Install the update and restart the backend/game. Recognized expanded pockets are preserved; the menu lets you safely remove the expansion with empty pockets or re-equip an available perk. Already-deleted progression needs a backup to restore exactly. |
| Saving says the player is still in raid | Traktor Perks checks native raid state and Fika membership. A crashed/disconnected client can remain registered until Fika cleans up; logging in alone does not bypass that lock. |

Hooded Man affects sounds whose PMC owner can be identified. Detached door/object impacts, later explosions, and new sound emitters from other mods can fall outside that coverage. Damage reduction does not prevent scripted death or resurrect the PMC.

The **1.0.0** build passed **721 automated checks**, covering progression, configuration, permissions, pocket recovery, weapon assignments, list transfers, native hook compatibility, and synthetic Fika lifecycle cases. Additional installed-content verification checked all twelve explicit weapon assignments. Skills Extended's add/override save API was verified with temporary config copies. These checks do not replace live multiplayer testing across different mod combinations.

For a bug report, include your SPT/Fika/Traktor Perks versions, whether a headless host is involved, reproduction steps, and the relevant client/server log errors. Client logs are normally available at `BepInEx/LogOutput.log`.

## Building from source

The client targets **.NET Framework 4.7.2** and the server targets **.NET 10** with SPT's built-in Blazor integration.

1. Install the .NET 10 SDK and the build/reference assemblies needed for the client target.
2. Point project `HintPath` references at your compatible SPT installation. The current references use `D:\SPT`.
3. Update the installed-game path used by `Tests/CheckClientHooks.ps1` if necessary. Fika regression tests also reference the installed Fika server DLL.
4. Run from the repository root:

```powershell
./build.ps1
```

The script builds both components, checks installed client hooks, runs the automated regressions against synthetic profiles, and produces **`dist/`** and **`TraktorPerks-1.0.0.zip`**. It does not install the mod into a live game/backend folder.

An optional read-only verification against the installed base game, WTT Content Backport, WTT Armory and Aishi metadata is available with `dotnet run --project Tests/TraktorPerks.Tests.csproj -- --verify-installed-weapons`. Its fixture path currently uses `D:\SPT\SPT_Runtime`. It constructs a test registry without starting the server or writing to live profiles.

The `Preview` directory contains menu previews and the perk icon sheet. High-resolution icon sources and generation prompts are available under `Artwork/v2`.
