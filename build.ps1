# Builds Dioxebec Wake with the C# compiler that ships with Windows (.NET Framework 4.x).
# Output: dist\DioxebecWakeSetup.exe  (the installer, with the app embedded)
#
# Code signing (needed for the Microsoft Store) is optional. Set ONE of these first:
#   $env:SIGN_CERT_THUMBPRINT = "<SHA1 thumbprint of a code-signing cert in your cert store>"
#   $env:SIGN_PFX = "C:\path\cert.pfx"; $env:SIGN_PFX_PASSWORD = "<password>"
# The app exe is signed before it is embedded, then the installer itself is signed.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -ItemType Directory -Force obj, dist | Out-Null

function Invoke-Csc { & $csc /nologo /codepage:65001 @args; if ($LASTEXITCODE) { throw "csc failed" } }

function Invoke-Sign($file) {
    if (-not $env:SIGN_CERT_THUMBPRINT -and -not $env:SIGN_PFX) { return }
    $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
                Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
    if (-not $signtool) { throw "signtool.exe not found - install the Windows SDK" }
    $id = if ($env:SIGN_CERT_THUMBPRINT) { @('/sha1', $env:SIGN_CERT_THUMBPRINT) }
          else { @('/f', $env:SIGN_PFX, '/p', $env:SIGN_PFX_PASSWORD) }
    & $signtool sign @id /fd sha256 /tr http://timestamp.digicert.com /td sha256 /d "Dioxebec Wake" $file
    if ($LASTEXITCODE) { throw "signing $file failed" }
}

Invoke-Csc /target:exe /out:obj\IconGen.exe /r:System.Drawing.dll src\IconGen.cs
& obj\IconGen.exe assets\logo.png obj\app.ico obj\logo.png
if ($LASTEXITCODE) { throw "IconGen failed" }

$common = @('/target:winexe', '/optimize+', '/win32icon:obj\app.ico', '/win32manifest:src\app.manifest',
            '/resource:obj\logo.png,logo.png', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Management.dll')

Invoke-Csc @common /out:obj\DioxebecWake.exe src\DioxebecWake.cs src\Widget.cs src\Shared.cs
Invoke-Sign obj\DioxebecWake.exe
Invoke-Csc @common /out:dist\DioxebecWakeSetup.exe '/resource:obj\DioxebecWake.exe,DioxebecWake.exe' src\Setup.cs src\Shared.cs
Invoke-Sign dist\DioxebecWakeSetup.exe

$hash = (Get-FileHash dist\DioxebecWakeSetup.exe -Algorithm SHA256).Hash
"$hash  DioxebecWakeSetup.exe" | Set-Content -Encoding ascii dist\SHA256SUMS.txt
Get-Item dist\DioxebecWakeSetup.exe | Select-Object Name, Length, @{n='SHA256';e={$hash}}
