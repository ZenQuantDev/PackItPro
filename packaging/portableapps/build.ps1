# Builds PackItProPortable_<version>.paf.exe for PortableApps.com. Run .\build.ps1 in the top folder first.
#
#   .\packaging\portableapps\build.ps1 -Tools X:\PortableApps
#
# -Tools: the folder that holds PortableApps.comLauncher and PortableApps.comInstaller (see README.md here).
# Output: packaging\portableapps\publish\, which git ignores.
param(
    [Parameter(Mandatory)][string]$Tools,
    [string]$Exe = "$PSScriptRoot\..\..\PackItPro\publish\PackItPro.exe"
)
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$generator = Join-Path $Tools "PortableApps.comLauncher\PortableApps.comLauncherGenerator.exe"
$installer = Join-Path $Tools "PortableApps.comInstaller\PortableApps.comInstaller.exe"
foreach ($file in $Exe, $generator, $installer) {
    if (-not (Test-Path $file)) { throw "Not found: $file" }
}
$version = ([version][Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path $Exe)).FileVersion).ToString(3)

$publish = Join-Path $PSScriptRoot "publish"
$app = Join-Path $publish "PackItProPortable"
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
New-Item -ItemType Directory $publish | Out-Null
Copy-Item "$PSScriptRoot\PackItProPortable" $publish -Recurse
New-Item -ItemType Directory "$app\App\PackItPro", "$app\Other\Source" | Out-Null
Copy-Item $Exe "$app\App\PackItPro\PackItPro.exe"
Copy-Item "$PSScriptRoot\..\..\PackItPro\PackItPro.ico" "$app\App\AppInfo\appicon.ico"
Copy-Item "$PSScriptRoot\..\..\LICENSE" "$app\Other\Source\License.txt"
Add-Content "$app\App\AppInfo\appinfo.ini" "`r`n[Version]`r`nPackageVersion=$version.0`r`nDisplayVersion=$version"

# Both tools show their window, close by themselves when it worked, and stay open with the error when it did not.
function Invoke-Tool([string]$tool, [string]$result) {
    Start-Process $tool "`"$app`"" -Wait
    if (-not (Test-Path $result)) { throw "$(Split-Path $tool -Leaf) made no $(Split-Path $result -Leaf). Its log is in its Data folder." }
}
$paf = Join-Path $publish "PackItProPortable_$version.paf.exe"
Invoke-Tool $generator "$app\PackItProPortable.exe"
Invoke-Tool $installer $paf
Get-FileHash $paf | Format-List Path, Hash
