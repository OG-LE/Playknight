# Builds everything and makes download\Playknight.zip.
$ErrorActionPreference = 'Stop'; $here = $PSScriptRoot; $src = "$here\src"; $out = Join-Path ([IO.Path]::GetTempPath()) ('Playknight-' + [guid]::NewGuid().ToString('N')); $in = "$out\Playknight\files"
foreach ($p in 'AuraHome','AuraTidy','AuraCovers','Playknight') { & powershell -NoProfile -ExecutionPolicy Bypass -File "$src\$p\build.ps1"; if ($LASTEXITCODE) { throw "$p did not build" } }
foreach ($p in 'AuraHome','AuraTidy','AuraCovers','Playknight') { New-Item -ItemType Directory -Force "$in\addons\$p" | Out-Null; Copy-Item "$src\$p\$p.dll","$src\$p\extension.yaml" "$in\addons\$p" }
Copy-Item "$src\Playknight\icon.png","$src\Playknight\applogo.ico" "$in\addons\Playknight"; New-Item -ItemType Directory "$in\theme" | Out-Null; Copy-Item "$src\AuraGlass" "$in\theme\AuraGlass" -Recurse
Copy-Item "$src\Playknight\Playknight.exe","$src\Playknight\applogo.ico","$src\install.ps1" $in; Copy-Item "$here\LICENSE" "$out\Playknight\License.txt"
Set-Content "$out\Playknight\Install Playknight.cmd" "@powershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0files\install.ps1`"`r`n@pause" -Encoding Ascii
New-Item -ItemType Directory -Force "$here\download" | Out-Null; Compress-Archive "$out\Playknight" "$here\download\Playknight.zip" -Force; Remove-Item -LiteralPath $out -Recurse -Force
"Done: download\Playknight.zip"
