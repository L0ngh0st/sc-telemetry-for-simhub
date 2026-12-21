# build_bridge.ps1 - builds the bridge as one program, dist/bridge/SC-Telemetry-Bridge.exe.
# Players then need no Python: they double-click the .exe.
# Run:  pwsh tools/build_bridge.ps1 -Python <path to python.exe>
# That Python needs: pip install -r bridge/requirements.txt pyinstaller
param([string]$Python = 'python')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = "$root/dist/bridge"
$work = "$root/dist/bridge-build"

# --onefile:  one .exe that carries Python, grpc and protobuf inside it.
# --console:  the bridge needs a window, to ask for the passphrase and to show what it is doing.
# --paths:    where the code generated from the game's schema lives.
# --icon:     the plugin's logo (tools/make_icon.ps1 draws it), on the file and on the bridge's window.
& $Python -m PyInstaller "$root/bridge/sc_official_bridge.py" `
    --name SC-Telemetry-Bridge `
    --onefile --console --noconfirm --clean `
    --paths "$root/bridge" --paths "$root/bridge/gen" `
    --hidden-import passphrase_store `
    --icon "$root/bridge/SC-Telemetry-Bridge.ico" `
    --distpath $out --workpath $work --specpath $work
if ($LASTEXITCODE -ne 0) { throw 'Bridge build failed.' }

# The licences of what the .exe carries inside it travel next to it.
& $Python "$PSScriptRoot/bridge_notices.py" "$out/THIRD-PARTY-NOTICES.txt"
if ($LASTEXITCODE -ne 0) { throw 'Notices failed.' }

Write-Host "Wrote $out/SC-Telemetry-Bridge.exe ($([math]::Round((Get-Item "$out/SC-Telemetry-Bridge.exe").Length / 1MB, 1)) MB)"
