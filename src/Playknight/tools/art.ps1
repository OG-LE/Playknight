param($Out="$PSScriptRoot\..\art")
$fw='C:\Windows\Microsoft.NET\Framework\v4.0.30319'; $exe="$env:TEMP\MakeArt.exe"
& "$fw\csc.exe" /nologo /out:$exe "/r:$fw\WPF\PresentationCore.dll" "/r:$fw\WPF\PresentationFramework.dll" "/r:$fw\WPF\WindowsBase.dll" "/r:$fw\System.Xaml.dll" "$PSScriptRoot\MakeArt.cs" "$PSScriptRoot\..\src\Art.cs"; if($LASTEXITCODE){exit 1}
& $exe ([IO.Path]::GetFullPath($Out)); exit $LASTEXITCODE
