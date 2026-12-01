# Construit la version à distribuer : dist\DBDMap\DBDMap.exe (autonome, un seul fichier, sans obfuscation)
# + le dossier maps à côté. Usage : powershell -File tools\publish.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root "dist\DBDMap"

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish (Join-Path $root "src\DbdCallouts.App") -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -o $out
if ($LASTEXITCODE -ne 0) { throw "dotnet publish a échoué" }

Copy-Item (Join-Path $root "maps") (Join-Path $out "maps") -Recurse
Copy-Item (Join-Path $root "dist-README.txt") (Join-Path $out "README.txt")
Copy-Item (Join-Path $root "LICENSE") (Join-Path $out "LICENSE.txt")
Copy-Item (Join-Path $root "THIRD-PARTY-NOTICES.md") (Join-Path $out "THIRD-PARTY-NOTICES.md")

# Zip prêt à mettre dans une release GitHub : dist\DBDMap-v<version>-win-x64.zip
$version = (Get-Item (Join-Path $out "DBDMap.exe")).VersionInfo.ProductVersion -replace '\+.*$', ''
$zip = Join-Path $root "dist\DBDMap-v$version-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path $out -DestinationPath $zip -CompressionLevel Optimal
"Zip : $zip ({0:N0} Mo)" -f ((Get-Item $zip).Length / 1MB)

$size = (Get-ChildItem $out -Recurse | Measure-Object Length -Sum).Sum / 1MB
"OK : $out ({0:N0} Mo)" -f $size
