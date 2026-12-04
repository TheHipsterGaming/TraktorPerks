param([string]$GameRoot = 'D:\SPT', [string]$ExpectedGuid = 'com.traktor.perks')
$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $GameRoot 'BepInEx/core/Mono.Cecil.dll')
$client = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $PSScriptRoot '../Client/bin/Release/TraktorPerks.Client.dll'))
$server = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $PSScriptRoot '../Server/bin/Release/net10.0/TraktorPerks.Server.dll'))
try {
    $plugin = $client.MainModule.Types | Where-Object FullName -eq 'TraktorPerks.Client.Plugin'
    $attribute = @($plugin.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'BepInEx.BepInPlugin' })
    if ($attribute.Count -ne 1) { throw 'Expected one client plugin metadata declaration.' }
    $clientGuid = [string]$attribute[0].ConstructorArguments[0].Value
    $metadata = $server.MainModule.Types | Where-Object FullName -eq 'TraktorPerks.Server.Metadata'
    $constructor = $metadata.Methods | Where-Object { $_.IsConstructor -and !$_.IsStatic -and $_.Parameters.Count -eq 0 }
    $assignment = @($constructor.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'stfld' -and $_.Operand.Name -eq '<ModGuid>k__BackingField' })
    if ($assignment.Count -ne 1 -or $assignment[0].Previous.OpCode.Name -ne 'ldstr') { throw 'Expected one literal server ModGuid initializer.' }
    $serverGuid = [string]$assignment[0].Previous.Operand
    if ($clientGuid -ne $ExpectedGuid -or $serverGuid -ne $ExpectedGuid) {
        throw "Mod GUID mismatch: expected '$ExpectedGuid'; client '$clientGuid'; server '$serverGuid'."
    }
    Write-Output "Verified compiled mod GUID match: $ExpectedGuid (client and server)."
} finally { $client.Dispose(); $server.Dispose() }
