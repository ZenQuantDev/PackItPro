# build-release.ps1 - every file of a release, in artifacts\ (NullWave's script, for PackItPro)
#
#   .\build-release.ps1                          # win-x64 and win-arm64
#   .\build-release.ps1 -Rid win-x64             # only one of them
#   .\build-release.ps1 -PortableTools X:\PortableApps   # also the .paf.exe, see packaging\portableapps\README.md
#
# UpdateService.cs looks for exactly these names. Do not rename them:
#   PackItPro.exe (x64) | PackItPro-arm64.exe | SHA256SUMS.txt
# StubInstaller.exe is there for the updater of versions before 0.9.0.
param(
    [ValidateSet("win-x64", "win-arm64")][string[]]$Rid = @("win-x64", "win-arm64"),
    [string]$PortableTools
)
$ErrorActionPreference = "Stop"
if ($PortableTools -and "win-x64" -notin $Rid) { throw "-PortableTools needs win-x64: the portable version is the x64 program." }

$out = Join-Path $PSScriptRoot "artifacts"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory $out | Out-Null

function Invoke-Build([hashtable]$Switches) {
    & "$PSScriptRoot\build.ps1" -NoPause @Switches
    if ($LASTEXITCODE -ne 0) { throw "build.ps1 failed." }
}

# The processor a program is built for, from its header: 0x8664 = x64, 0xAA64 = ARM64
function Get-Machine([string]$Path) {
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($Path))
    try {
        $reader.BaseStream.Position = 0x3C
        $reader.BaseStream.Position = $reader.ReadInt32() + 4
        "0x{0:X4}" -f $reader.ReadUInt16()
    } finally { $reader.Dispose() }
}

function Add-Artifact([string]$Path, [string]$Name, [string]$Machine) {
    if ((Get-Machine $Path) -ne $Machine) { throw "$Path is not built for $Name." }
    Copy-Item $Path (Join-Path $out $Name)
}

Invoke-Build @{ SkipPackItPro = $true }
Add-Artifact "$PSScriptRoot\PackItPro\Resources\StubInstaller.exe" "StubInstaller.exe" "0x8664"

# x64 last, so PackItPro\publish holds the program that runs on most PCs
foreach ($target in $Rid | Sort-Object -Unique) {
    Invoke-Build @{ SkipStub = $true; Rid = $target }
    $exe = "$PSScriptRoot\PackItPro\publish\PackItPro.exe"
    if ($target -eq "win-arm64") { Add-Artifact $exe "PackItPro-arm64.exe" "0xAA64" }
    else { Add-Artifact $exe "PackItPro.exe" "0x8664" }
}

if ($PortableTools) {
    & "$PSScriptRoot\packaging\portableapps\build.ps1" -Tools $PortableTools | Out-Null
    Copy-Item "$PSScriptRoot\packaging\portableapps\publish\*.paf.exe" $out
}

$sums = Get-ChildItem $out -Filter *.exe | ForEach-Object { "{0}  {1}" -f (Get-FileHash $_.FullName).Hash.ToLowerInvariant(), $_.Name }
[IO.File]::WriteAllText((Join-Path $out "SHA256SUMS.txt"), ($sums -join "`n") + "`n") # LF, or sha256sum -c fails

# Scoop installs and updates PackItPro from this file: packaging\scoop\README.md
$version = (Get-Item "$PSScriptRoot\PackItPro\publish\PackItPro.exe").VersionInfo.ProductVersion -replace "\+.*"
$architecture = [ordered]@{}
foreach ($app in @("64bit", "PackItPro.exe"), @("arm64", "PackItPro-arm64.exe")) {
    $file = Join-Path $out $app[1]
    if (Test-Path $file) {
        $architecture[$app[0]] = [ordered]@{
            url  = "https://github.com/ZenQuantDev/PackItPro/releases/download/v$version/$($app[1])#/PackItPro.exe"
            hash = (Get-FileHash $file).Hash.ToLowerInvariant()
        }
    }
}
[ordered]@{
    version      = $version
    description  = "Packs several installers into one Windows installer"
    homepage     = "https://github.com/ZenQuantDev/PackItPro"
    license      = "MIT"
    architecture = $architecture
    bin          = "PackItPro.exe"
    shortcuts    = , @("PackItPro.exe", "PackItPro")
} | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $out "packitpro.json")

Write-Host "`n[OK] Everything for the release is in $out" -ForegroundColor Green
Get-ChildItem $out | Select-Object Name, @{ N = "Size (MB)"; E = { [math]::Round($_.Length / 1MB, 2) } } | Format-Table -AutoSize
