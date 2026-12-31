# package.ps1 - builds the plugin and writes the release zip to dist/.
# Run:  pwsh tools/package.ps1 -Python <path to python.exe>
#       (SimHub must be installed; it does not need to be closed. That Python builds the bridge .exe:
#        a fresh venv with  pip install --require-hashes -r bridge/requirements-build.txt)
param([string]$SimHubDir = 'C:\Program Files (x86)\SimHub', [string]$Python = 'python')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

# The version comes from the plugin source, and the project file must agree.
$version = [regex]::Match((Get-Content "$root/plugin/SCTelemetry.cs" -Raw), 'Version = "([^"]+)"').Groups[1].Value
$projectVersion = ([xml](Get-Content "$root/plugin/SCTelemetry.csproj")).Project.PropertyGroup.Version
if ($version -ne $projectVersion) { throw "Version mismatch: SCTelemetry.cs $version, csproj $projectVersion" }
# The README's banner and the tester form's version list carry the number too: stop if either lacks it.
foreach ($file in 'README.md', '.github/ISSUE_TEMPLATE/tester-report.yml') {
    if (-not (Get-Content "$root/$file" -Raw).Contains($version)) { throw "$file does not mention version $version." }
}

# The zip copies docs, profiles and bridge whole: stop if they hold a file git does not track (a .env, a test
# recording), so nothing private is published by mistake. Python's caches are removed from the zip below.
$stray = git -C $root status --porcelain --ignored -- docs profiles bridge | Where-Object { $_ -notmatch '__pycache__' }
if ($stray) { throw "Files git does not track would go into the zip. Remove or commit them first:`n$($stray -join "`n")" }

dotnet build "$root/plugin/SCTelemetry.csproj" -c Release --no-incremental "-p:SimHubDir=$SimHubDir"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
& "$PSScriptRoot/build_bridge.ps1" -Python $Python

# Start from an empty folder so nothing old ends up in the zip.
$name = "SC-Telemetry-$version"
$stage = "$root/dist/$name"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory "$stage/profiles", "$stage/bridge" -Force | Out-Null

Copy-Item "$root/plugin/bin/Release/net48/SCTelemetryUnofficial.dll" $stage
Copy-Item "$root/README.md", "$root/LICENSE" $stage
# The plugin adds this game to SimHub by itself. The copy is for adding it by hand if that fails.
Copy-Item "$root/plugin/StarCitizen.simdef", "$root/plugin/StarCitizen.png" $stage
Copy-Item "$root/docs" $stage -Recurse
Copy-Item "$root/profiles/*" "$stage/profiles" -Recurse
# Of the dashboard, users only need the import file; the rest are its sources.
Get-ChildItem "$stage/profiles/dashboard" -Exclude '*.simhubdash' | Remove-Item -Recurse -Force
# The bridge as one program for players, and its Python sources for anyone who prefers them.
Copy-Item "$root/dist/bridge/SC-Telemetry-Bridge.exe", "$root/dist/bridge/THIRD-PARTY-NOTICES.txt" $stage
Copy-Item "$root/bridge/*" "$stage/bridge" -Recurse -Exclude '__pycache__', 'test_bridge.py', '*.ico'
# The languages of its window: the sources look for them beside the bridge folder (bridge_words.py). The .exe carries its own.
New-Item -ItemType Directory "$stage/lang" -Force | Out-Null
Copy-Item "$root/lang/bridge" "$stage/lang" -Recurse
Get-ChildItem $stage -Recurse -Directory -Filter '__pycache__' | Remove-Item -Recurse -Force

$zip = "$root/dist/$name.zip"
Compress-Archive -Path $stage -DestinationPath $zip -Force
Write-Host "Wrote $zip ($([math]::Round((Get-Item $zip).Length / 1KB)) KB)"
# The fingerprint players compare before they run the bridge: put it in the release notes.
# It must equal the SHA-256 GitHub shows for the uploaded file.
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash
Write-Host "SHA-256 $hash"
