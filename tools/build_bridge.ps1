# build_bridge.ps1 - builds the bridge as one program, dist/bridge/SC-Telemetry-Bridge.exe.
# Players then need no Python: they double-click the .exe.
# Run:  pwsh tools/build_bridge.ps1 -Python <path to python.exe> [-Out <folder>]
# -Out builds somewhere else, for example while the last build is running and its file is locked.
# That Python is a fresh venv with the pinned, hash-checked packages:
#   python -m venv .venv-build
#   .venv-build\Scripts\python -m pip install --require-hashes -r bridge/requirements-build.txt
param([string]$Python = 'python', [string]$Out = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = if ($Out) { $Out } else { "$root/dist/bridge" }
$work = "$root/dist/bridge-build"

# --onefile:   one .exe that carries Python, grpc, protobuf and the tray icon library inside it.
# --windowed:  the bridge has its own window (bridge_app.py), so no console window.
# --add-data:  the icon, for the window and the tray.
# --add-data:  the language files (locales/*.ini) the window and its log read through bridge/i18n.py.
# --paths:    where the code generated from the game's schema lives.
# --icon:     the plugin's logo (tools/make_icon.ps1 draws it), on the file and on the bridge's window.
& $Python -m PyInstaller "$root/bridge/bridge_app.py" `
    --name SC-Telemetry-Bridge `
    --onefile --windowed --noconfirm --clean `
    --paths "$root/bridge" --paths "$root/bridge/gen" `
    --hidden-import passphrase_store --hidden-import sc_official_bridge --hidden-import bridge_session --hidden-import i18n --hidden-import pystray._win32 `
    --add-data "$root/bridge/SC-Telemetry-Bridge.ico;." `
    --add-data "$root/locales;locales" `
    --icon "$root/bridge/SC-Telemetry-Bridge.ico" `
    --distpath $out --workpath $work --specpath $work
if ($LASTEXITCODE -ne 0) { throw 'Bridge build failed.' }

# The licences of what the .exe carries inside it travel next to it.
& $Python "$PSScriptRoot/bridge_notices.py" "$out/THIRD-PARTY-NOTICES.txt"
if ($LASTEXITCODE -ne 0) { throw 'Notices failed.' }

Write-Host "Wrote $out/SC-Telemetry-Bridge.exe ($([math]::Round((Get-Item "$out/SC-Telemetry-Bridge.exe").Length / 1MB, 1)) MB)"
