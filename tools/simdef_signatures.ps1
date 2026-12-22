# simdef_signatures.ps1 - prints the two signatures and the packet length SimHub expects for the game definition.
# Run:  powershell -File tools/simdef_signatures.ps1
#       (Windows PowerShell 5.1, not pwsh: SimHub's libraries are .NET Framework. SimHub must be installed.)
# Run it after changing plugin/StarCitizen.simdef, then copy the values into plugin/GamePacket.cs.
param([string]$Definition = "$PSScriptRoot\..\plugin\StarCitizen.simdef", [string]$SimHubDir = 'C:\Program Files (x86)\SimHub')
$ErrorActionPreference = 'Stop'
# The definition holds a logo type from Windows' own interface library.
Add-Type -AssemblyName PresentationCore, WindowsBase
# SimHub's libraries load each other from SimHub's folder.
Add-Type -TypeDefinition @'
using System; using System.IO; using System.Reflection;
public static class SimHubLibraries {
    public static void LoadFrom(string folder) {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
            string file = Path.Combine(folder, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
    }
}
'@
[SimHubLibraries]::LoadFrom($SimHubDir)
$library = [Reflection.Assembly]::LoadFrom("$SimHubDir\SimHub.Plugins.dll")
$names = 'SimHub.Plugins.ExternalSims'
$standardField = $library.GetType("$names.Fields.StandardFields.StandardField")
$fieldTypes = $library.GetType("$names.Fields.StandardFields.StandardFieldType")
# SimHub's loader reads field entries only inside SimHub, so load the definition without them, then add each one.
$json = Get-Content -Raw $Definition | ConvertFrom-Json
$fields = @($json.TelemetryDefinition.Fields)
$json.TelemetryDefinition.Fields = @()
$game = $library.GetType("$names.ExternalSimManifest")::LoadFromString([string]($json | ConvertTo-Json -Depth 9), 'StarCitizen.simdef')
foreach ($entry in $fields) {
    $field = [Activator]::CreateInstance($standardField)
    $field.FieldType = [Enum]::Parse($fieldTypes, $entry.FieldType)
    $game.TelemetryDefinition.Fields.Add($field)
}
# SimHub computes the signatures from the definition: any change to it can change them.
'GameSignature      0x{0:X8}' -f $game.GameSignature
'TelemetrySignature 0x{0:X8}' -f $game.TelemetrySignature
'PacketLength       {0}' -f $game.PacketLength
