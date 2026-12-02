param([string] $Dotnet = 'dotnet')

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'PadPilot/PadPilot.csproj'
$dist = Join-Path $root 'dist'
$staging = Join-Path $dist 'staging'
$rid = 'win-x64'

& $Dotnet publish $project -c Release -r $rid --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=none -o $staging
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

$assets = Get-Content (Join-Path $root 'PadPilot/obj/project.assets.json') -Raw | ConvertFrom-Json
$packs = $assets.project.frameworks.'net10.0-windows'.downloadDependencies
$packageFolders = $assets.packageFolders.PSObject.Properties.Name

function Get-RuntimePack([string] $name) {
    $pack = $packs | Where-Object name -eq $name
    if (!$pack -or $pack.version -notmatch '^\[([^,\]]+),') {
        throw "Missing runtime pack version for $name"
    }
    $version = $Matches[1]
    foreach ($folder in $packageFolders) {
        $candidate = Join-Path $folder "$($name.ToLowerInvariant())/$version"
        if (Test-Path -LiteralPath $candidate -PathType Container) { return $candidate }
    }
    throw "Runtime pack $name $version is missing from NuGet package folders"
}

$core = Get-RuntimePack "Microsoft.NETCore.App.Runtime.$rid"
$desktop = Get-RuntimePack "Microsoft.WindowsDesktop.App.Runtime.$rid"
$notices = Join-Path $staging 'runtime-notices'
$null = New-Item -ItemType Directory -Path $notices -Force
Copy-Item -LiteralPath (Join-Path $core 'LICENSE.TXT') -Destination (Join-Path $notices 'dotnet-license.txt') -Force
Copy-Item -LiteralPath (Join-Path $core 'THIRD-PARTY-NOTICES.TXT') -Destination (Join-Path $notices 'dotnet-third-party-notices.txt') -Force
Copy-Item -LiteralPath (Join-Path $desktop 'LICENSE') -Destination (Join-Path $notices 'windows-desktop-license.txt') -Force
$readme = Join-Path $staging 'README.md'
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $readme -Force

[xml] $metadata = Get-Content -LiteralPath $project -Raw
$version = $metadata.Project.PropertyGroup.Version
$assetName = "PadPilot-$version-$rid.zip"
$archive = Join-Path $dist $assetName
$exe = Join-Path $staging 'PadPilot.exe'
Compress-Archive -LiteralPath $exe, $readme, $notices -DestinationPath $archive -Force
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $assetName" | Set-Content -LiteralPath (Join-Path $dist "$assetName.sha256") -Encoding ascii
Get-Item -LiteralPath $archive, (Join-Path $dist "$assetName.sha256")
