$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet build Server/TraktorPerks.Server.csproj -c Release -v:minimal
    if ($LASTEXITCODE -ne 0) { throw 'Server build failed' }
    dotnet build Client/TraktorPerks.Client.csproj -v:minimal
    if ($LASTEXITCODE -ne 0) { throw 'Client build failed' }
    & ./Tests/CheckClientHooks.ps1
    & ./Tests/CheckModIdentity.ps1
    dotnet run --project Tests/TraktorPerks.Tests.csproj
    if ($LASTEXITCODE -ne 0) { throw 'Checks failed' }
    New-Item -ItemType Directory -Force -Path dist/BepInEx/plugins/TraktorPerks,dist/SPT_Runtime/user/mods/TraktorPerks | Out-Null
    Copy-Item -LiteralPath Client/bin/Release/TraktorPerks.Client.dll -Destination dist/BepInEx/plugins/TraktorPerks/
    Copy-Item -LiteralPath Server/bin/Release/net10.0/TraktorPerks.Server.dll -Destination dist/SPT_Runtime/user/mods/TraktorPerks/
    Copy-Item -LiteralPath README.md -Destination dist/
    Copy-Item -LiteralPath Server/config.json -Destination dist/SPT_Runtime/user/mods/TraktorPerks/config.json
    New-Item -ItemType Directory -Force -Path dist/Preview | Out-Null
    Copy-Item -LiteralPath Preview/PerkMenu-Preview.png,Preview/Perk-Emblems.png -Destination dist/Preview/
    Compress-Archive -Path dist/BepInEx,dist/SPT_Runtime,dist/README.md,dist/Preview -DestinationPath TraktorPerks-1.0.0.zip -Force
    Write-Output 'Built and packaged TraktorPerks/dist and TraktorPerks-1.0.0.zip.'
} finally { Pop-Location }




