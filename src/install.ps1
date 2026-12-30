# Puts Playknight on top of Playnite, or takes it off again with -Undo. Gets Playnite first when it isn't there yet.
# Never touches a game or Playnite's own program files.
param([switch]$Undo, [string]$Place = "$env:LOCALAPPDATA\Playknight", [string]$Data = "$env:APPDATA\Playnite", [string]$App = "$env:LOCALAPPDATA\Playnite", [string]$Practice,
  # Playnite 10.68 from its makers. The file is only opened when its fingerprint matches; Playnite keeps itself up to date after that.
  [string]$Setup = 'https://github.com/JosefNemec/Playnite/releases/download/10.68/Playnite1068.exe', [string]$Print = '2e54fb4ab529206df23bcbb869fb6f69d5c00277c76555ef486e6a73967b6d76')
$ErrorActionPreference = 'Stop'; $here = $PSScriptRoot; $parts = 'AuraHome','AuraTidy','AuraCovers','Playknight'; $themeId = 'AuraGlass_90ff918f-58df-46b6-a700-ba65bd69ae4a'
$ext = "$Data\Extensions"; $theme = "$Data\Themes\Desktop\AuraGlass"; $back = "$Place\before Playknight"; $cfg = "$Data\config.json"
function Stop-With($text) { Write-Host "`n$text`n" -ForegroundColor Yellow; exit 2 }
function Remove-Folder($p) { if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force } }
# Playnite's own shortcuts are moved aside, not deleted, and come back with "off". Ours open Playnite itself, with Playknight's name and icon.
function Set-Shortcuts($how) {
  $desk = [Environment]::GetFolderPath('DesktopDirectory'); $menu = [Environment]::GetFolderPath('Programs'); if ($Practice) { $desk = "$Practice\Desktop"; $menu = "$Practice\Programs" }
  $aside = "$Place\playnite-shortcuts"; New-Item -ItemType Directory -Force $aside | Out-Null; $shell = New-Object -ComObject WScript.Shell
  foreach ($s in @("$desk\Playnite.lnk", "$aside\Desktop.lnk", "$desk\Playknight.lnk"), @("$menu\Playnite\Playnite.lnk", "$aside\Start menu.lnk", "$menu\Playknight.lnk")) {
    if ($how -eq 'on') {
      if (Test-Path -LiteralPath $s[0]) { Move-Item -LiteralPath $s[0] $s[1] -Force }
      if ($s[2] -like "$menu\*" -or (Test-Path -LiteralPath $s[1])) { $l = $shell.CreateShortcut($s[2]); $l.TargetPath = "$App\Playnite.DesktopApp.exe"; $l.Arguments = '--hidesplashscreen'; $l.WorkingDirectory = $App; $l.IconLocation = "$Place\applogo.ico,0"; $l.Description = 'All your games in one place'; $l.Save() }
    } else {
      if (Test-Path -LiteralPath $s[1]) { New-Item -ItemType Directory -Force (Split-Path $s[0]) | Out-Null; Copy-Item -LiteralPath $s[1] $s[0] -Force }
      if (Test-Path -LiteralPath $s[2]) { Remove-Item -LiteralPath $s[2] -Force }
    }
  }
}
# Changes one setting and leaves every other letter of the file alone.
function Set-Theme($id) { $t = [IO.File]::ReadAllText($cfg); $n = [regex]::Replace($t, '("Theme"\s*:\s*)("(?:[^"\\]|\\.)*"|null)', { param($m) $m.Groups[1].Value + $id }); if ($n -ne $t) { [IO.File]::WriteAllText($cfg, $n, (New-Object Text.UTF8Encoding $false)) } }
# Fetches Playnite's own installer, checks it and runs it quietly, the same way Playnite's web installer does.
function Get-Playnite {
  $tmp = Join-Path ([IO.Path]::GetTempPath()) ('Playnite-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $tmp | Out-Null; $f = "$tmp\PlayniteSetup.exe"
  try {
    Write-Host "`nPlayknight runs on Playnite, a free and open source game library. Getting it now (about 160 MB)...`n"
    $curl = "$env:SystemRoot\System32\curl.exe"
    if (Test-Path $curl) { & $curl -L --fail --retry 3 --connect-timeout 20 --progress-bar -o $f $Setup }
    if (-not (Test-Path $f) -or (Get-FileHash $f -Algorithm SHA256).Hash -ne $Print) { try { [Net.ServicePointManager]::SecurityProtocol = 'Tls12'; (New-Object Net.WebClient).DownloadFile($Setup, $f) } catch { } }
    if (-not (Test-Path $f)) { Stop-With 'Playnite could not be downloaded. Check your internet connection and run this again, or install it yourself from https://playnite.link first.' }
    if ((Get-FileHash $f -Algorithm SHA256).Hash -ne $Print) { Stop-With 'The Playnite download came in damaged, so it was not opened. Run this again, or install Playnite yourself from https://playnite.link first.' }
    Write-Host "`nSetting up Playnite..."
    $p = Start-Process $f -ArgumentList '/VERYSILENT','/NOCANCEL','/SUPPRESSMSGBOXES','/NORESTART',"/DIR=`"$App`"" -PassThru; $null = $p.Handle; $p.WaitForExit()
    if ($p.ExitCode -or -not (Test-Path "$App\Playnite.DesktopApp.exe")) { Stop-With "Playnite's installer did not finish (code $($p.ExitCode)). Install it yourself from https://playnite.link, then run this again." }
    # It may open itself when it is done. It has to be closed while Playknight goes in.
    $until = (Get-Date).AddSeconds(6); while ((Get-Date) -lt $until -and -not (Get-Open)) { Start-Sleep -Milliseconds 300 }
    if (Get-Open) {
      if (-not $Practice) { Start-Process "$App\Playnite.DesktopApp.exe" '--shutdown' }
      $until = (Get-Date).AddSeconds(10); while ((Get-Date) -lt $until -and (Get-Open)) { Start-Sleep -Milliseconds 300 }
      if ($new) { Get-Open | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep 1 }
      if (Get-Open) { Stop-With 'Playnite is ready but still open. Right-click its icon by the clock, choose Exit, then run this again.' }
    }
    # A first start that was cut short would skip Playnite's welcome, where the stores get connected. Only for a Playnite that never ran before.
    if ($new) { foreach ($x in 'config.json','config.bak','library') { Remove-Folder "$Data\$x" } }
  } finally { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
}
function Get-Open { Get-Process 'Playnite.DesktopApp','Playnite.FullscreenApp' -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$App\*" } }
if (-not $Practice) { $k = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Playnite_is1' -ErrorAction SilentlyContinue; if ($k.InstallLocation -and (Test-Path "$($k.InstallLocation)\Playnite.DesktopApp.exe")) { $App = $k.InstallLocation.TrimEnd('\') } }
if (-not $Practice -and (Get-Process 'Playnite.DesktopApp','Playnite.FullscreenApp' -ErrorAction SilentlyContinue)) { Stop-With 'Playnite is still open. Right-click its icon by the clock, choose Exit, then run this again.' }
if ($Undo) {
  if (-not (Test-Path "$back\done.txt")) { Stop-With 'No backup was found, so nothing was changed.' }
  Set-Shortcuts off
  foreach ($p in $parts) { Remove-Folder "$ext\$p"; if (Test-Path "$back\$p") { Copy-Item "$back\$p" "$ext\$p" -Recurse } }
  Remove-Folder $theme; if (Test-Path "$back\AuraGlass") { Copy-Item "$back\AuraGlass" $theme -Recurse }
  $was = if (Test-Path "$back\config.json") { [regex]::Match([IO.File]::ReadAllText("$back\config.json"), '"Theme"\s*:\s*("(?:[^"\\]|\\.)*"|null)').Groups[1].Value } else { '"Playnite_builtin_DefaultDesktop"' }
  if ($was -and (Test-Path $cfg)) { Set-Theme $was }
  Write-Host "`nPlaynite is back the way it was. Games you claimed stay in your store accounts.`nGames that were tucked away stay hidden: in Playnite, filter by Hidden to bring them back.`n"; exit 0
}
$new = -not (Test-Path $cfg) -and -not (Test-Path "$Data\library")
if (-not (Test-Path "$App\Playnite.DesktopApp.exe")) { Get-Playnite }
New-Item -ItemType Directory -Force $Place, $ext, "$Data\Themes\Desktop" | Out-Null
if (-not (Test-Path "$back\done.txt")) {
  Remove-Folder $back; New-Item -ItemType Directory $back | Out-Null; if (Test-Path $cfg) { Copy-Item $cfg $back }; if (Test-Path "$Data\library") { Copy-Item "$Data\library" "$back\library" -Recurse }
  foreach ($p in $parts) { if (Test-Path "$ext\$p") { Copy-Item "$ext\$p" "$back\$p" -Recurse } }; if (Test-Path $theme) { Copy-Item $theme "$back\AuraGlass" -Recurse }
  Set-Content "$back\done.txt" 'The backup is complete.'
}
foreach ($p in $parts) { Remove-Folder "$ext\$p"; Copy-Item "$here\addons\$p" "$ext\$p" -Recurse }
Remove-Folder $theme; Copy-Item "$here\theme\AuraGlass" $theme -Recurse
Copy-Item "$here\applogo.ico","$PSCommandPath" $Place -Force
if (Test-Path "$Place\Playknight.exe") { Remove-Item -LiteralPath "$Place\Playknight.exe" -Force }      # the launcher of 1.4 and older
# Windows marks downloaded files, and Playnite can't load a marked add-on.
Get-ChildItem $Place -File | Unblock-File; foreach ($p in $parts) { Get-ChildItem "$ext\$p" -Recurse -File | Unblock-File }; Get-ChildItem $theme -Recurse -File | Unblock-File
Set-Content "$Place\Undo Playknight.cmd" "@powershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0install.ps1`" -Undo`r`n@pause" -Encoding Ascii
# Before its first start Playnite has no settings yet: leave it just the look, and it fills in the rest.
if (Test-Path $cfg) { Set-Theme ('"' + $themeId + '"') } else { [IO.File]::WriteAllText($cfg, "{`r`n  `"Theme`": `"$themeId`"`r`n}", (New-Object Text.UTF8Encoding $false)) }
Set-Shortcuts on
Write-Host "`nPlayknight is installed. Open it from your desktop.`n$(if ($new) { "The first time, a short welcome lets you pick and connect your game stores.`n" })" -ForegroundColor Green
