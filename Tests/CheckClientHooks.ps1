param([string]$GameRoot = 'D:\SPT')
$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $GameRoot 'BepInEx/core/Mono.Cecil.dll')
$game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $GameRoot 'EscapeFromTarkov_Data/Managed/Assembly-CSharp.dll'))
$client = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $PSScriptRoot '../Client/bin/Release/TraktorPerks.Client.dll'))
function Expand-Types($types) { foreach ($type in $types) { $type; Expand-Types $type.NestedTypes } }
$types = @{}
foreach ($type in (Expand-Types $game.MainModule.Types)) { $types[$type.FullName] = $type }
$script:checks = 0
function Require($condition, [string]$label) {
    if (!$condition) { throw "Unsupported installed game hook: $label" }
    $script:checks++
}
function Method([string]$type, [string]$name) {
    $matches = @($types[$type].Methods | Where-Object Name -eq $name)
    Require ($matches.Count -eq 1) "$type.$name must have one matching overload"
    return $matches[0]
}
$icons = @($client.MainModule.Resources | Where-Object Name -like 'TraktorPerks.Icons.*.png')
Require ($icons.Count -eq 30) 'All 27 perk icons plus lock and hex textures are embedded'
foreach ($index in 0..26) {
    $name = 'TraktorPerks.Icons.perk-{0:00}.png' -f $index
    Require (@($icons | Where-Object Name -eq $name).Count -eq 1) "Embedded icon $name"
}
foreach ($patch in $client.MainModule.Types) {
    foreach ($attribute in $patch.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'HarmonyLib.HarmonyPatch' -and $_.ConstructorArguments.Count -eq 2 }) {
        $typeName = $attribute.ConstructorArguments[0].Value.FullName
        $methodName = [string]$attribute.ConstructorArguments[1].Value
        $target = Method $typeName $methodName
        foreach ($method in $patch.Methods | Where-Object Name -in @('Prefix', 'Postfix', 'Finalizer')) {
            foreach ($parameter in $method.Parameters) {
                $name = $parameter.Name
                if ($name.StartsWith('___')) {
                    $fieldName = $name.Substring(3)
                    $owner = $types[$typeName]
                    $found = $false
                    while ($null -ne $owner) {
                        if (@($owner.Fields | Where-Object Name -eq $fieldName).Count -eq 1) { $found = $true; break }
                        $owner = if ($owner.BaseType) { $types[$owner.BaseType.FullName] } else { $null }
                    }
                    Require $found "$typeName.$fieldName field injection"
                } elseif ($name -match '^__(\d+)$') {
                    Require ([int]$Matches[1] -lt $target.Parameters.Count) "$typeName.$methodName argument $name"
                } elseif (!$name.StartsWith('__')) {
                    Require (@($target.Parameters | Where-Object Name -eq $name).Count -eq 1) "$typeName.$methodName named argument $name"
                }
            }
        }
    }
}
foreach ($pair in @(
    @('EFT.HealthSystem.ActiveHealthController', 'ChangeEnergy'), @('EFT.HealthSystem.ActiveHealthController', 'ChangeHydration'),
    @('EFT.HealthSystem.ActiveHealthController/MedEffect', 'Residue'), @('EFT.HealthSystem.ActiveHealthController/Stimulator', 'Added'),
    @('BaseSoundPlayer', 'PlayClipInternal'), @('WeaponSoundPlayer', 'FireBullet'), @('WeaponSoundPlayer', 'FireSonicSound'),
    @('WeaponSoundPlayer', 'StopFiringLoop'), @('WeaponSoundPlayer', 'PlayAimingSound'), @('WeaponSoundPlayer', 'PlayMountSound'),
    @('EFT.Player/FirearmController', 'SyncWithCharacterSkills'), @('PhysicalBase', 'UpdateWeightLimits')
)) { $null = Method $pair[0] $pair[1] }
foreach ($pair in @(@('EFT.Player/FirearmController', '_buffInfo'), @('EFT.Player/FirearmController', '_firearmsAnimator'),
    @('EFT.HealthSystem.ActiveHealthController/MedEffect', '_interrupted'), @('EFT.HealthSystem.ActiveHealthController/MedEffect', '_amount'))) {
    Require (@($types[$pair[0]].Fields | Where-Object Name -eq $pair[1]).Count -eq 1) "$($pair[0]).$($pair[1]) cached field"
}
foreach ($pair in @(@('SimpleSource', 'Play'), @('SuperSource', 'Play'), @('SuperBetterAudioQueue', 'Enqueue'))) {
    $method = Method $pair[0] $pair[1]
    Require (@($method.Parameters | Where-Object { $_.Name -eq 'volume' -and $_.ParameterType.FullName -eq 'System.Single' }).Count -eq 1) "$($pair[0]) volume parameter"
}
foreach ($name in @('PlayStepSound', 'PlayGroundedSound', 'PlayGearSound', 'PlayTurnSound', 'PlaySoundBank', 'PlaySpeechFromTime',
    'PlayInteractionSound', 'PlayTripwireInteractionSound', 'PlayToggleSound', 'PlayDeathSound', 'DefaultPlay', 'BackpackDropEventHandler')) {
    Require (@($types['EFT.Player'].Methods | Where-Object { $_.Name -eq $name -and !$_.IsStatic }).Count -gt 0) "Player.$name actor sound context"
}
Require (!$types['EFT.SkillManager/WeaponBuffsInfo'].IsValueType) 'WeaponBuffsInfo must be a reference type'
$weaponInfo = @($types['EFT.SkillManager'].Methods | Where-Object Name -eq GetWeaponInfo)[0]
Require (@($weaponInfo.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'newobj' -and $_.Operand.DeclaringType.FullName -eq 'EFT.SkillManager/WeaponBuffsInfo' }).Count -eq 1) 'Weapon info returns a fresh object, preventing repeated reload scaling'
$fika = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $GameRoot 'BepInEx/plugins/Fika/Fika.Core.dll'))
$observed = $fika.MainModule.Types | Where-Object FullName -eq 'Fika.Core.Main.Players.ObservedPlayer'
Require (@($observed.Methods | Where-Object Name -eq PlayGroundedSound).Count -eq 1) 'Fika observed landing sound'
$game.Dispose(); $client.Dispose(); $fika.Dispose()
Write-Output "Passed $script:checks installed client hook compatibility checks."
