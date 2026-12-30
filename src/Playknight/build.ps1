# Builds Playknight.dll with the compiler that ships with Windows, and puts its pictures and launch film beside it.
param([switch]$Test, [string]$Out)      # -Test adds tools\Tests.cs, for the hidden test benches only
$here = $PSScriptRoot; if (-not $Out) { $Out = $here }; $fw = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319'
$wpf = "$fw\WPF\PresentationCore.dll","$fw\WPF\PresentationFramework.dll","$fw\WPF\WindowsBase.dll","$fw\System.Xaml.dll","$fw\System.Core.dll" | ForEach-Object { "/r:$_" }
Copy-Item "$here\art\applogo.ico","$here\art\film.bin" $Out -Force; Copy-Item "$here\art\applogo.png" "$Out\icon.png" -Force
& "$fw\csc.exe" /nologo /target:library /optimize+ /out:"$Out\Playknight.dll" $wpf "/r:$env:LOCALAPPDATA\Playnite\Playnite.SDK.dll" "/r:$fw\System.Net.Http.dll" "/r:$fw\System.Web.Extensions.dll" "$here\src\*.cs" $(if ($Test) { "$here\tools\Tests.cs" }); exit $LASTEXITCODE
