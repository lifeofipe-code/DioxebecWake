# Builds the Microsoft Store package: store\DioxebecWake_<version>_x64.msix
# Fill in msix\identity.psd1 first (values from Partner Center > Product Identity).
# The Store signs the package itself, so no certificate is needed for submission.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$id = Import-PowerShellDataFile msix\identity.psd1
if ($id.Name -like 'REPLACE*' -or $id.Publisher -like '*REPLACE*') {
    Write-Warning "msix\identity.psd1 still has placeholder values - this package is for testing only, the Store will reject it."
}

$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue |
       Sort-Object FullName -Descending | Select-Object -First 1
if (-not $sdk) { throw "makeappx.exe not found - install the Windows SDK" }
$makeappx = $sdk.FullName
$makepri = Join-Path $sdk.DirectoryName 'makepri.exe'

# 1. app exe (same exe as the GitHub installer; it detects when it runs from the Store package)
& .\build.ps1 | Out-Null

# 2. layout
$layout = 'obj\msix-layout'
Remove-Item $layout -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$layout\Assets" | Out-Null
Copy-Item obj\DioxebecWake.exe $layout
& obj\IconGen.exe msix assets\logo.png "$layout\Assets"
if ($LASTEXITCODE) { throw "IconGen msix failed" }

$manifest = Get-Content msix\AppxManifest.xml -Raw
foreach ($k in 'Name', 'Publisher', 'PublisherDisplayName', 'Version') {
    $manifest = $manifest.Replace("{$k}", [Security.SecurityElement]::Escape($id[$k]))
}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot "$layout\AppxManifest.xml"), $manifest, (New-Object Text.UTF8Encoding $false))

# 3. resources.pri (lets Windows pick the right icon size per DPI / taskbar)
& $makepri createconfig /cf obj\priconfig.xml /dq en-US /pv 10.0.0 /o | Out-Null
if ($LASTEXITCODE) { throw "makepri createconfig failed" }
& $makepri new /pr $layout /cf obj\priconfig.xml /mn "$layout\AppxManifest.xml" /of "$layout\resources.pri" /o | Out-Null
if ($LASTEXITCODE) { throw "makepri new failed" }

# 4. pack
New-Item -ItemType Directory -Force store | Out-Null
$msix = "store\DioxebecWake_$($id.Version)_x64.msix"
& $makeappx pack /d $layout /p $msix /o | Out-Null
if ($LASTEXITCODE) { throw "makeappx pack failed" }
Get-Item $msix | Select-Object Name, Length
