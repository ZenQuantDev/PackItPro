# Downloads the two PortableApps.com tools that build.ps1 needs and unpacks them into -Out. Needs 7-Zip (7z) on the PATH.
#
#   .\packaging\portableapps\get-tools.ps1 -Out X:\PortableApps
#
# Fixed versions, checked before they run. PortableApps.com wants the newest Installer: change version and hash together.
param([Parameter(Mandatory)][string]$Out)
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$tools = @(
    @{ Name = "Installer"; Version = "3.9.26"; Hash = "819cf1edd6203255804125849ef2444e431624c42d9d44daff2cb135ba3f26aa" }
    @{ Name = "Launcher"; Version = "2.2.9"; Hash = "7bc93e47b885d5e953fa2082a2e65169ae98128026ac4d747f774a23bd01345b" }
)
New-Item -ItemType Directory $Out -Force | Out-Null
foreach ($tool in $tools) {
    $name = "PortableApps.com$($tool.Name)"
    $file = Join-Path $Out "$name.paf.exe"
    # curl, not Invoke-WebRequest: SourceForge shows a web page to browsers, and only programs get the file.
    curl.exe -sSfL --retry 3 -o $file "https://sourceforge.net/projects/portableapps/files/PortableApps.com%20$($tool.Name)/$($name)_$($tool.Version).paf.exe/download"
    if ($LASTEXITCODE -ne 0) { throw "$name could not be downloaded." }
    if ((Get-FileHash $file -Algorithm SHA256).Hash -ne $tool.Hash) { throw "$name $($tool.Version) does not match its known hash." }
    7z x $file "-o$(Join-Path $Out $name)" -y | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "$name could not be unpacked." }
}
