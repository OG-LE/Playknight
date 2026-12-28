param([Parameter(ValueFromRemainingArguments)]$Rest)
$fw='C:\Windows\Microsoft.NET\Framework\v4.0.30319'; $exe="$env:TEMP\PkFrames.exe"; $r="PresentationCore","PresentationFramework","WindowsBase" | ForEach-Object {"/r:$fw\WPF\$_.dll"}
& "$fw\csc.exe" /nologo /out:$exe $r "/r:$fw\System.Xaml.dll" "$PSScriptRoot\Frames.cs" "$PSScriptRoot\..\src\Art.cs" "$PSScriptRoot\..\launcher\Scene.cs"; if($LASTEXITCODE){exit 1}
& $exe @Rest "$PSScriptRoot\..\art\film.bin"
