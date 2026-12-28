# Builds AuraHome.dll with the compiler that ships with Windows.
$here = $PSScriptRoot; $fw = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319'
$refs = "$env:LOCALAPPDATA\Playnite\Playnite.SDK.dll","$fw\WPF\PresentationCore.dll","$fw\WPF\PresentationFramework.dll","$fw\WPF\WindowsBase.dll","$fw\System.Xaml.dll","$fw\System.Core.dll","$fw\Microsoft.CSharp.dll" | ForEach-Object { "/r:$_" }
& "$fw\csc.exe" /nologo /target:library /optimize+ /out:"$here\AuraHome.dll" $refs "$here\src\*.cs" "$here\..\Shared\*.cs"
exit $LASTEXITCODE
