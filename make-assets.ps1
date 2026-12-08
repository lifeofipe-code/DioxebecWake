# Renders Store/GitHub images into store-assets\ using the app's own drawing code.
# Run build.ps1 first (it creates obj\logo.png).
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
function Invoke-Csc { & $csc /nologo /codepage:65001 /nowarn:649,169 @args; if ($LASTEXITCODE) { throw "csc failed" } }

$common = @('/target:winexe', '/win32manifest:src\app.manifest', '/resource:obj\logo.png,logo.png',
            '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Management.dll', '/main:Dioxebec.Wake.AssetGen')

Invoke-Csc @common /define:SETUP /out:obj\AssetGenSetup.exe src\AssetGen.cs src\Setup.cs src\Shared.cs
Invoke-Csc @common /out:obj\AssetGen.exe src\AssetGen.cs src\DioxebecWake.cs src\Widget.cs src\Shared.cs

$out = Join-Path $PSScriptRoot 'store-assets'
Start-Process obj\AssetGenSetup.exe -ArgumentList "`"$out`"" -Wait
Start-Process obj\AssetGen.exe -ArgumentList "`"$out`"" -Wait
Remove-Item "$out\_setup.png" -ErrorAction SilentlyContinue
Get-ChildItem $out -Recurse -File | Select-Object @{n='File';e={$_.FullName.Substring($out.Length + 1)}}, Length
