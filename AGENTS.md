# Agent guide: Traktor Perks

This is the canonical guide for coding agents and developers working in this repository. It applies to the whole checkout. Resolve paths from the repository root; the owner's local checkout location is not a requirement for other contributors.

## Working rules

- **Do not edit `README.md` unless the user explicitly requests it.** This includes version-text changes and automatic documentation cleanup. A release build may package the existing README verbatim. Report documentation changes that need the owner's authorization.
- Read the affected source and relevant tests before editing. Preserve existing user changes; do not restore old copies from `Backups/`, `dist/`, or release ZIPs over current source.
- Keep ordinary development inside the checkout and temporary test directories. Reading installed game assemblies and mod metadata is expected. Deploying DLLs, changing live profiles/configs, exporting to an installed Skills Extended instance, starting a live backend, or publishing to Forge/GitHub requires the user's request for that action.
- Do not bump versions, change the public GUID, rename persistent identifiers, commit, push, or publish as an incidental part of another change.
- Follow the existing C# and Razor style around the edit. Avoid unrelated formatting changes, especially in the compact project files.
- Never edit generated binaries to implement a fix. Change source, build, and verify the resulting artifact.

## Project and runtime

Traktor Perks is an SPT 4.1.x PMC perk mod with separate client and server DLLs. Fika, Skills Extended, SAIN, Lotus, Aishi, and WTT integrations are optional at runtime. Server metadata defines the supported SPT range; inspect it rather than assuming compatibility with a different game build.

| Area | Entry points and responsibility |
| --- | --- |
| Identity and compatibility models | [Shared/ModIdentity.cs](Shared/ModIdentity.cs), [Shared/Rules.cs](Shared/Rules.cs), [Shared/PerkSettings.cs](Shared/PerkSettings.cs), [Shared/ModSupport.cs](Shared/ModSupport.cs) |
| Bonus math and summaries | [Shared/Modifiers.cs](Shared/Modifiers.cs), [Shared/UniqueBonuses.cs](Shared/UniqueBonuses.cs), [Shared/RaidSummary.cs](Shared/RaidSummary.cs) |
| Client lifecycle and effects | [Client/Plugin.cs](Client/Plugin.cs), [Client/Combat.cs](Client/Combat.cs), [Client/Recovery.cs](Client/Recovery.cs), [Client/Experience.cs](Client/Experience.cs), [Client/Hearing.cs](Client/Hearing.cs) |
| Client UI | [Client/Menu.cs](Client/Menu.cs), [Client/MenuArt.cs](Client/MenuArt.cs), [Client/RaidOverlay.cs](Client/RaidOverlay.cs), [Shared/LoadoutEditor.cs](Shared/LoadoutEditor.cs) |
| Server routes and authoritative state | [Server/Server.cs](Server/Server.cs), [Server/PerkService.cs](Server/PerkService.cs), [Server/MatchRoster.cs](Server/MatchRoster.cs) |
| Settings and persistence | [Server/PerkSettingsStore.cs](Server/PerkSettingsStore.cs), [Server/PerkStorage.cs](Server/PerkStorage.cs), [Server/config.json](Server/config.json) |
| Pocket layout transactions | [Server/PocketVariants.cs](Server/PocketVariants.cs), [Server/PocketCommit.cs](Server/PocketCommit.cs), [Server/PocketProfileCoordinator.cs](Server/PocketProfileCoordinator.cs) |
| Weapon groups and optional mod detection | [Server/IntegrationCatalog.cs](Server/IntegrationCatalog.cs), [Server/WeaponDetection.cs](Server/WeaponDetection.cs), [Server/WeaponAssignments.cs](Server/WeaponAssignments.cs), [Server/WeaponDefaults.json](Server/WeaponDefaults.json) |
| Web settings and external exports | [Server/Pages/PerksSettings.razor](Server/Pages/PerksSettings.razor), [Server/Pages/WeaponListEditor.razor](Server/Pages/WeaponListEditor.razor), [Server/SkillsExport.cs](Server/SkillsExport.cs) |
| Regression runner and release checks | [Tests/Program.cs](Tests/Program.cs), [Tests/CheckClientHooks.ps1](Tests/CheckClientHooks.ps1), [Tests/CheckModIdentity.ps1](Tests/CheckModIdentity.ps1), [build.ps1](build.ps1) |
| Artwork | Runtime textures: `Client/Assets/Icons/`; originals: `Artwork/`; documentation previews: `Preview/`; conversion helper: `Tools/ImportGeneratedIcons.ps1` |

`Shared/*.cs` is compiled into both DLLs. Keep it compatible with **.NET Framework 4.7.2**, even though the server targets **.NET 10**. Do not introduce server-only dependencies or .NET 10-only APIs into shared code.

## Local setup

Use Windows with PowerShell, the .NET 10 SDK, and .NET Framework 4.7.2 targeting/reference assemblies. The game DLLs are installation-specific references, not NuGet replacements.

**Ask the user to provide the directory containing their SPT installation before discovering game files or installed mods, unless they have already provided it in the current task.** Confirm whether the backend is in that installation or in a separate directory; use the supplied paths rather than assuming this checkout's `D:\SPT` references match their machine.

The current checkout expects:

- `D:\SPT\EscapeFromTarkov_Data\Managed` for EFT and Unity references.
- `D:\SPT\BepInEx\core` and `D:\SPT\BepInEx\plugins` for client dependencies.
- `D:\SPT\SPT_Runtime` for SPT server dependencies.
- The installed Fika server DLL for the **test project**. This development dependency does not make Fika mandatory for the released mod.

For another installation path, inspect the `HintPath` entries in all three `.csproj` files, the hook/identity script `GameRoot` parameters, and the hardcoded fixture/resolver paths in `Tests/`. Passing `-GameRoot` to a check script does not change project references or the test runner's paths. Keep machine-specific path changes separate from unrelated feature edits.

Inspect APIs in the matching installed assemblies when game classes or methods differ. Do not guess replacements from a different SPT version or bypass a failing hook check.

[Directory.Build.props](Directory.Build.props) disables optional SourceLink generation because the SDK's GitHub provider rejected this repository's SHA-256 commit IDs. It also keeps informational versions stable. Do not remove that workaround or change repository object format to resolve an unrelated build issue.

## Discovering SPT files, mods, and APIs

This is the workflow used to investigate this mod's integrations. Treat the paths and metadata names below as concrete examples from the development installation, and verify them against the user's installed versions. Finding a file, reproducing a fixture, and verifying a running backend are different levels of evidence.

### Locate the installation and inventory files

After obtaining the user's SPT directory, inspect project `HintPath` entries, `build.ps1`, and the test scripts/resolvers to see which installation the checkout currently references. Confirm the supplied location with `Test-Path` or `Get-Item`; do not search entire drives or silently substitute another installation.

For example, after the user confirms `D:\SPT` and its bundled backend:

```powershell
$gameRoot = 'D:\SPT' # Replace with the directory supplied by the user.
$backendRoot = Join-Path $gameRoot 'SPT_Runtime' # Use their separate backend path if applicable.
$modRoot = Join-Path $backendRoot 'user\mods'
Get-Item -LiteralPath (Join-Path $gameRoot 'EscapeFromTarkov_Data\Managed\Assembly-CSharp.dll')
Get-ChildItem -LiteralPath $modRoot -Directory | Select-Object -ExpandProperty Name
rg -n 'HintPath|GameRoot|D:\\SPT' Client Server Tests build.ps1 -g '*.csproj' -g '*.ps1' -g '*.cs'
```

| Location relative to the supplied roots | What was discovered there |
| --- | --- |
| `<game>/EscapeFromTarkov_Data/Managed/` | `Assembly-CSharp.dll`, Unity assemblies, and `AnimationSystem.Types.dll`; actual client types and hook signatures |
| `<game>/BepInEx/core/` | BepInEx, Harmony, and `Mono.Cecil.dll` for read-only assembly inspection |
| `<game>/BepInEx/plugins/spt/` | `spt-core.dll`, `spt-common.dll`, and `spt-reflection.dll` |
| `<game>/BepInEx/plugins/` | Installed client plugins and optional Fika dependencies |
| `<backend>/` | `SPT.Server.exe` and server references such as `SPTarkov.Server.Core.dll`, `SPTarkov.Common.dll`, `SPTarkov.DI.dll`, and `SPTarkov.Server.Web.dll` |
| `<backend>/SPT_Data/database/templates/items.json` | Base item templates before other mods alter the database |
| `<backend>/user/mods/` | Installed server mod DLLs, manifests, custom item definitions, and optional integration configs |

Inventory filenames before searching contents. Use `rg --files <known-mod-directory> -g '*.json'`, then inspect only the relevant files or parse them and print selected properties/IDs. For unknown matches use `rg -l` or limit long lines with `--max-columns`. Broad content searches across minified locale, quest, and profile JSON produced enormous unhelpful output during development; do not repeat that approach or dump whole player profiles.

### Distinguish installed mods from loaded integrations

A folder is a discovery hint, not proof the backend loaded that mod. Inspect its DLL metadata and, in production, use the loaded assembly catalog. `IntegrationCatalog.Detect` examines `AppDomain.CurrentDomain.GetAssemblies()` for these exact metadata types, then derives each mod's directory from `Assembly.Location`:

| Integration | Metadata type currently recognized |
| --- | --- |
| Aishi | `Aishi.ModMetadata` |
| Lotus | `LunnayalunaLotus.ModMetadata` |
| Skills Extended | `SkillsExtended.ModMetadata` |
| WTT Content Backport | `WTTContentBackport.ModMetadata` |
| WTT Armory | `WTTArmory.ModMetadata` |

This supports renamed installation folders and avoids treating stale data folders as loaded integrations. Recheck metadata names when supporting another mod version. Reuse `IntegrationCatalog` and its tests instead of introducing a second folder-name detector. Do not start a live server solely to inspect a mod's metadata.

### Inspect matching assemblies without running mod startup

When matching source was unavailable, Mono.Cecil supplied the actual types, properties, fields, method signatures, and IL from the installed DLLs. It reads metadata without instantiating the mod or executing its startup. Prefer this to loading arbitrary plugin assemblies into a diagnostic process with their full dependency graph. For example, after selecting an actual DLL from the inventory:

```powershell
Add-Type -Path (Join-Path $gameRoot 'BepInEx\core\Mono.Cecil.dll')
$dllPath = Join-Path $backendRoot 'SPTarkov.Server.Core.dll'
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($dllPath)
try {
    $type = $assembly.MainModule.Types |
        Where-Object Name -eq 'TemplateItem'
    $type | ForEach-Object {
        $_.FullName
        $_.Properties | ForEach-Object { $_.ToString() }
        $_.Methods | ForEach-Object { $_.FullName }
    }
} finally {
    $assembly.Dispose()
}
```

Dispose readers to release DLL handles. Recurse through `NestedTypes` when needed; `Tests/CheckClientHooks.ps1` demonstrates this with `Expand-Types`. Check inherited fields as well as fields on the immediate type. Before changing a Harmony patch, verify the full declaring type, overload, argument types/names, return type, and injected fields. A matching method name alone is insufficient.

For async methods, the visible wrapper often only creates a state machine. Inspect the corresponding nested `<MethodName>...` type's `MoveNext` method and relevant call/string instructions to understand actual save behavior. This is how Skills Extended's snapshot/save flow was checked when a decompiler was unavailable. Avoid dumping an entire assembly's IL.

A concrete result was discovering `SkillsExtended.Core.ConfigController`, its live `SkillsConfig` property, and its `GetSnapshotAsync()` / `SaveAsync(ConfigSnapshot)` API. The detached snapshot, revision checks, and save callbacks explain why exports use that API instead of changing the live property or writing installed JSON directly. Its NATO/Eastern groups expose `Weapons` collections. Consult `Server/SkillsExport.cs` and `Tests/SkillsExportChecks.cs` for the supported contract; inspect another installed version before assuming the same API. Temporary copied configurations were used for native API tests, not the user's installed settings.

### Trace custom items and verify weapon eligibility

The WTT and Aishi investigations combined base templates, `db/CustomItems/**/*.json`, and `db/CustomWeaponPresets/**/*.json` with the registered database:

- Custom item files commonly use template IDs as top-level keys, with `itemTplToClone`, `parentId`, `overrideProperties`, and locale names describing their origin. Inspect the actual shape before parsing; `parentId` can be a category enum label rather than a Mongo ID.
- Preset keys are preset IDs, not weapon template IDs. Inspect `_items` and take the root item's `_tpl`; attachment entries have a `parentId` and must not become eligible weapons.
- Cross-check candidate IDs against the final registered `TemplateTable`. A manifest can describe content that another mod disables or changes. The stock `items.json` alone does not represent the modded database.
- `IntegrationCatalog.IsWeapon` checks item type, `WeapClass`, and available category ancestry to weapon root `5422acb9af1c889c16000029`. Attachments can inherit firearm fields from a clone donor, so `weapClass` or donor identity alone is insufficient.
- Preserve source provenance separately from NATO/Eastern eligibility. Clone donors are hints: a QBZ can clone an HK, and a Browning can clone an Eastern shotgun. Explicit user assignments take priority. For example, Aishi's M60 FDE `661cec09b2c6356b4d0c7a36` retains Aishi provenance but is explicitly RUAF-only.

Use `WeaponDetection`, `WeaponAssignments`, and `WeaponDefaults.json` as the implementation references. Cache source discovery after database initialization; do not rescan directories or reflect over assemblies per frame/request. Base Game detection must still work without Skills Extended.

### Validate and record the evidence

Inspect the installed server's API and load-order definitions when changing database registration or profile hooks. The earlier startup failure came from adding pocket templates after profiles loaded; moving such work into request handlers would repeat it. Preserve the existing early registration phase and profile-delivery recovery flow.

Run the relevant checks described below. `--verify-installed-weapons` reconstructs an offline registry from installed files; it does not demonstrate the final state of a running backend. Hook checks verify signatures, and isolated native API tests verify their exercised contract; neither establishes live Fika behavior. Starting a live backend or writing installed configs/profiles still requires the user's request.

For each investigation, record the installed version, exact assembly/type/member signature or JSON path/keys, the relevant template IDs, and which checks actually ran. Compiled GUID validation belongs in `CheckModIdentity.ps1`, not just a source-text search. Keep optional integration failures explicit and useful. If matching local evidence is insufficient, consult the official project sources for the matching release rather than guessing APIs from old class mappings or unrelated versions.

## Build and verification

Run commands from the repository root. There is no required solution file; use the project files or build script.

For a complete release build:

```powershell
./build.ps1
```

The script builds both components, checks installed client hooks, verifies the **compiled** client/server GUIDs, runs regressions, and produces `dist/` plus `TraktorPerks-<version>.zip`. It does not deploy into a live SPT installation.

For focused development:

```powershell
dotnet build Server/TraktorPerks.Server.csproj -c Release -v:minimal
dotnet build Client/TraktorPerks.Client.csproj -v:minimal
./Tests/CheckClientHooks.ps1 -GameRoot 'D:\SPT'
./Tests/CheckModIdentity.ps1 -GameRoot 'D:\SPT'
dotnet run --project Tests/TraktorPerks.Tests.csproj
```

The client project currently writes to `Client/bin/Release/` even though its build command has no configuration switch. The hook/identity scripts inspect release outputs, so build those outputs first.

`Tests/Program.cs` is a custom executable runner, **not an xUnit test project**. Register a new check suite in its `Run()` method; adding a `.cs` file alone does not run it. `dotnet test` is not a substitute for the command above. Report the actual counts and any skipped fixtures from the current run rather than assuming a fixed baseline.

| Change | Relevant checks to inspect/extend |
| --- | --- |
| Point costs, caps, budgeting, prestige | `PointSettingsChecks`, `SettingsChecks`, `PrestigeChecks`, `UniqueSettingsChecks`, core checks in `Program` |
| Persistence, migration, pockets | `StorageChecks`, `PocketChecks`, `LoginChecks`, `DeletedDataChecks` |
| Raid lifecycle or Fika membership | `RaidChecks`, installed hook compatibility checks |
| Weapon classification or optional mod detection | `WeaponDetectionChecks`, `WeaponAssignmentsChecks`, `IntegrationChecks` |
| Web controls or Skills Extended transfer | `WebChecks`, `SkillsExportChecks`, `IntegrationChecks` |
| Loadout interaction or raid totals | `MenuChecks`, `RaidSummaryChecks` |
| Public GUID or config migration | `ModIdentityChecks`, compiled `CheckModIdentity.ps1` |

An optional installed-content check is available when the referenced base game, WTT Content Backport, WTT Armory, and Aishi installations are present:

```powershell
dotnet run --project Tests/TraktorPerks.Tests.csproj -- --verify-installed-weapons
```

This constructs a test registry from local metadata. It does not start the backend or change live profiles. The native Skills Extended export tests likewise use temporary config copies and can report a skip when their optional fixtures are unavailable. Keep that isolation in new tests.

Use meaningful regressions for behavior changes. For documentation-only work, validate links, paths, and stated facts without rebuilding gameplay binaries unnecessarily. Automated hooks and synthetic Fika tests do not establish live multiplayer behavior; say what was and was not tested.

## Compatibility invariants

### Identity, versions, and saved data

- The public GUID is **`com.traktor.perks`**, declared once in `Shared/ModIdentity.cs`. Client `BepInPlugin`, server `Metadata.ModGuid`, and Harmony owners use it. Forge's registered GUID must match both compiled DLL declarations.
- Component DLL names and namespaces still contain `.Client` and `.Server`; those are not separate mod GUIDs.
- `Shared/ClientConfigMigration.cs` preserves old `com.traktor.perks.client.cfg` settings when the new `com.traktor.perks.cfg` is absent. Existing new settings take precedence. Legacy filenames are intentional compatibility references.
- Do not reorder or renumber `Perk`, `UniqueStat`, quest/milestone array positions, or serialized settings arrays. Adding a generic perk can shift the generic/quest boundary and needs an explicit migration. Preserve saved allocations, earned rewards, and access rules.
- Schema versions, `CostDefaultsVersion`, mod release versions, and template identity seeds serve different purposes. Do not change them together automatically.
- **Never rename the `WintersPerks/v2/` seed in `PocketVariants.cs`.** It produces template IDs already stored in player inventories; it is not leftover branding to clean up.

If the user requests a version change, review client `Plugin.cs`, client `AssemblyInfo.cs`, server metadata in `Server.cs`, server project version properties, and package naming in `build.ps1`. Keep them consistent. The README restriction still applies: report a needed README version update unless explicitly authorized to edit it.

### Server authority and profile safety

- The backend derives level, prestige, quest rewards, unlocks, budgets, and valid allocations. Never trust a client-supplied unlock, reward flag, profile identity, or stale revision.
- Generic allocations store **whole upgrade steps**, weighted by the configured point cost. The equipped 1% baseline is free. Quest bonus points are earned once and do not scale with prestige.
- Keep the two prestige persistence choices independent. Preserve permanent quest rewards even when access or slot retention is disabled.
- Runtime settings/progression belong under `<backend>/user/TraktorPerks/`. `Server/config.json` is a factory default/initialization source, not a live-settings store inside the replaceable mod folder.
- Preserve revision checks, atomic writes, backups, and migrations. Corrupt state must fail explicitly rather than being silently reset. Do not infer lost allocations or erased quest history.

### Pockets and startup ordering

- Register pocket templates during the existing early startup phase, before profile loading. Do not add item templates from an HTTP request, profile callback, or late startup hook: SPT checks database integrity after profiles load.
- Use `PocketCommit` for changes spanning the profile and perk file. Keep `.pocket-pending` journals on failure so recovery can replay the transaction.
- Resizing pockets requires empty normal and special pockets and a client relaunch. Never shrink occupied pockets or replace inventory IDs to make a save succeed.
- Background state reads must not resize inventory already delivered to the client. Recovery belongs in the native profile-delivery path.
- If progression data is missing but expanded pockets remain, preserve the inventory and let the existing recovery flow reconcile it safely. Test repeated login and interrupted-save cases.

### Fika, UI, and runtime effects

- Apply local effects only to the owning, living PMC. Scavs, remote players, and the headless dummy must not receive the local player's loadout.
- The headless companion handles host-side behavior such as armor wear and identifiable action noise. Keep optional integration detection and version checks; do not turn optional mods into hard runtime dependencies to fix a build.
- Enforce the raid-editing restriction in **both** client and server. Do not bypass an active raid lock merely because the player has reopened a menu or reconnected; reconcile native lifecycle and Fika membership.
- The in-raid overview is passive and read-only. Keep `raidOpen` separate from the editable menu, do not capture its cursor/gameplay input, and do not expose save/refund/drag actions in raid.
- Use saved, unexpired authoritative effects for raid summaries. Totals must match `Modifiers` and the held weapon's resolved eligibility; respect reduction caps and conditional effects.
- Restore Unity GUI/cursor state after normal menus close. Avoid per-frame database scans, reflection discovery, file I/O, or network requests; use cached identities and the existing refresh cadence.

### Weapon groups and web configuration

- Automatic detection supports Base Game, WTT Content Backport, WTT Armory, and Aishi without requiring Skills Extended. Optional proficiency imports supplement that behavior.
- Explicit assignments in `WeaponDefaults.json` and `WeaponAssignments.cs` take priority over manufacturer guesses, clone donors, imported group labels, and Aishi's general UNTAR rule. Do not reclassify those templates based on their names or country of origin.
- Preserve source provenance separately from eligibility. A weapon can remain labeled as Aishi content while being RUAF-only.
- Keep null weapon lists as automatic mode and explicit empty lists as intentionally empty manual choices, subject to the existing Aishi rule. Preserve the assignment migration for already selected weapons.
- Web settings and export handlers must check the native **Administrator** policy, including forged events; hiding a button is not authorization.
- Import Add merges into the Traktor draft; Import Override replaces its editable destination. Both need **Save settings**.
- Export Add merges into Skills Extended; Export Override replaces its matching group, including an empty replacement. Preserve the other group and unrelated settings.
- Exports save immediately through Skills Extended's detached snapshot/save API and its conflict checks. Never mutate its live config before a successful commit or replace the API with direct writes to the installed JSON. Unsupported versions must report a useful error.
- Connected game clients need a restart after Skills Extended exports. Traktor's ordinary web settings use the existing refresh cadence and do not require a backend restart.

## Release layout and handoff

Keep the archive layout:

```text
TraktorPerks-<version>.zip
├── BepInEx/plugins/TraktorPerks/TraktorPerks.Client.dll
├── SPT_Runtime/user/mods/TraktorPerks/
│   ├── TraktorPerks.Server.dll
│   └── config.json
└── README.md
```

Verify ZIP contents against newly built DLLs and the current defaults/README. There must be no obsolete top-level `user/` server payload, duplicate `SPT_Runtime/SPT_Runtime/` nesting, live progression, profiles, recovery journals, backups, or copied Skills Extended configuration. Package the README verbatim; do not revise it as part of a build. Keep `Preview/` out of release archives; its images remain in the source checkout for documentation. Keep game/vendor and optional-mod dependency DLLs out of the release payload.

Do not treat `.gitignore` as a complete artifact policy: it is currently minimal. Keep generated `bin/`, `obj/`, `dist/`, release ZIPs, local backups, IDE state, and installed game data out of source-only commits unless the user specifically requests those artifacts. Do not delete the owner's existing files to tidy the repository.

At handoff, state what changed, the verification actually run, any remaining manual checks, and the exact release path if a release was built. Do not claim a Forge upload, deployment, or live Fika test happened when only local validation ran.

## Starting an agent task

Give an agent the symptom or requested behavior, the affected SPT/Fika/mod versions, and concrete acceptance criteria. For example:

> Read AGENTS.md. Fix the described reload bonus issue without changing README.md or live installations. Inspect the held-weapon eligibility and modifier paths, add a focused regression if behavior changes, then run the relevant checks. Report the cause, changed files, validation results, and any in-game verification still needed.

For a release task, specify whether the version should change. Building a ZIP does not authorize publishing or installation.
