# Puts Playknight on top of Playnite, or takes it off again with -Undo. Never touches a game or Playnite's own program files.
param([switch]$Undo, [string]$Place = "$env:LOCALAPPDATA\Playknight", [string]$Data = "$env:APPDATA\Playnite", [string]$App = "$env:LOCALAPPDATA\Playnite", [string]$Practice)
$ErrorActionPreference = 'Stop'; $here = $PSScriptRoot; $parts = 'AuraHome','AuraTidy','AuraCovers','Playknight'; $themeId = 'AuraGlass_90ff918f-58df-46b6-a700-ba65bd69ae4a'
$ext = "$Data\Extensions"; $theme = "$Data\Themes\Desktop\AuraGlass"; $back = "$Place\before Playknight"; $cfg = "$Data\config.json"
function Stop-With($text) { Write-Host "`n$text`n" -ForegroundColor Yellow; exit 2 }
function Remove-Folder($p) { if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force } }
function Set-Shortcuts($how) { $a = @('--shortcuts', $how); if ($Practice) { $a += "`"$Practice`"" }; $p = Start-Process "$Place\Playknight.exe" -ArgumentList $a -Wait -PassThru; if ($p.ExitCode) { throw 'The shortcuts could not be changed.' } }
# Changes one setting and leaves every other letter of the file alone.
function Set-Theme($id) { $t = [IO.File]::ReadAllText($cfg); $n = [regex]::Replace($t, '("Theme"\s*:\s*)("(?:[^"\\]|\\.)*"|null)', { param($m) $m.Groups[1].Value + $id }); if ($n -ne $t) { [IO.File]::WriteAllText($cfg, $n, (New-Object Text.UTF8Encoding $false)) } }
if (-not $Practice -and (Get-Process 'Playnite.DesktopApp','Playnite.FullscreenApp' -ErrorAction SilentlyContinue)) { Stop-With 'Playnite is still open. Right-click its icon by the clock, choose Exit, then run this again.' }
if ($Undo) {
  if (-not (Test-Path "$back\done.txt")) { Stop-With 'No backup was found, so nothing was changed.' }
  Set-Shortcuts off
  foreach ($p in $parts) { Remove-Folder "$ext\$p"; if (Test-Path "$back\$p") { Copy-Item "$back\$p" "$ext\$p" -Recurse } }
  Remove-Folder $theme; if (Test-Path "$back\AuraGlass") { Copy-Item "$back\AuraGlass" $theme -Recurse }
  $was = [regex]::Match([IO.File]::ReadAllText("$back\config.json"), '"Theme"\s*:\s*("(?:[^"\\]|\\.)*"|null)'); if ($was.Success -and (Test-Path $cfg)) { Set-Theme $was.Groups[1].Value }
  Write-Host "`nPlaynite is back the way it was. Games you claimed stay in your store accounts.`nGames that were tucked away stay hidden: in Playnite, filter by Hidden to bring them back.`n"; exit 0
}
if (-not $Practice -and -not (Test-Path "$App\Playnite.DesktopApp.exe")) { Stop-With 'Playknight runs on Playnite. Install it from https://playnite.link first, open it once, then run this again.' }
if (-not (Test-Path $cfg)) { Stop-With 'Open Playnite once so it can set itself up, exit it, then run this again.' }
New-Item -ItemType Directory -Force $Place, $ext, "$Data\Themes\Desktop" | Out-Null
if (-not (Test-Path "$back\done.txt")) {
  Remove-Folder $back; New-Item -ItemType Directory $back | Out-Null; Copy-Item $cfg $back; if (Test-Path "$Data\library") { Copy-Item "$Data\library" "$back\library" -Recurse }
  foreach ($p in $parts) { if (Test-Path "$ext\$p") { Copy-Item "$ext\$p" "$back\$p" -Recurse } }; if (Test-Path $theme) { Copy-Item $theme "$back\AuraGlass" -Recurse }
  Set-Content "$back\done.txt" 'The backup is complete.'
}
foreach ($p in $parts) { Remove-Folder "$ext\$p"; Copy-Item "$here\addons\$p" "$ext\$p" -Recurse }
Remove-Folder $theme; Copy-Item "$here\theme\AuraGlass" $theme -Recurse
Copy-Item "$here\Playknight.exe","$here\applogo.ico","$PSCommandPath" $Place -Force
# Windows marks downloaded files, and Playnite can't load a marked add-on.
Get-ChildItem $Place -File | Unblock-File; foreach ($p in $parts) { Get-ChildItem "$ext\$p" -Recurse -File | Unblock-File }; Get-ChildItem $theme -Recurse -File | Unblock-File
Set-Content "$Place\Undo Playknight.cmd" "@powershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0install.ps1`" -Undo`r`n@pause" -Encoding Ascii
Set-Theme ('"' + $themeId + '"'); Set-Shortcuts on
Write-Host "`nPlayknight is installed. Open it from your desktop.`n" -ForegroundColor Green
