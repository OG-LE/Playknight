# Builds Playknight.dll (the add-on) and Playknight.exe (the launcher) with the compiler that ships with Windows.
param([switch]$Test, [string]$Out)      # -Test adds tools\Tests.cs, for the hidden test benches only
$here = $PSScriptRoot; if (-not $Out) { $Out = $here }; $fw = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319'
$wpf = "$fw\WPF\PresentationCore.dll","$fw\WPF\PresentationFramework.dll","$fw\WPF\WindowsBase.dll","$fw\System.Xaml.dll","$fw\System.Core.dll" | ForEach-Object { "/r:$_" }
& "$fw\csc.exe" /nologo /target:winexe /platform:anycpu /optimize+ "/win32icon:$here\art\applogo.ico" "/win32manifest:$here\launcher\app.manifest" "/resource:$here\art\film.bin,film.bin" /out:"$Out\Playknight.exe" $wpf "$here\launcher\*.cs" "$here\src\Art.cs"; if ($LASTEXITCODE) { exit 1 }
Copy-Item "$here\art\applogo.ico" "$Out\applogo.ico" -Force; Copy-Item "$here\art\applogo.png" "$Out\icon.png" -Force
if (Test-Path "$here\src\Plugin.cs") { & "$fw\csc.exe" /nologo /target:library /optimize+ /out:"$Out\Playknight.dll" $wpf "/r:$env:LOCALAPPDATA\Playnite\Playnite.SDK.dll" "/r:$fw\System.Net.Http.dll" "/r:$fw\System.Web.Extensions.dll" "$here\src\*.cs" $(if ($Test) { "$here\tools\Tests.cs" }); exit $LASTEXITCODE }
