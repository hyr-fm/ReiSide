$ErrorActionPreference='Stop'
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase','WPF\UIAutomationTypes','WPF\UIAutomationProvider','System.Web.Extensions','System.Security','System.Net.Http') | ForEach-Object { "/reference:$fx\$_.dll" }
$files=Get-ChildItem -LiteralPath $root,(Join-Path $root 'src') -File -Filter '*.cs' | Select-Object -ExpandProperty FullName
$probe=Join-Path $PSScriptRoot 'StrokeProbe.cs'
$out=Join-Path $PSScriptRoot 'StrokeProbe.exe'
$names=@('poses','art\continuity\winter','art\continuity\duffle','art\pilot','art\base2','art\base3','art\base4','art\base5','art\mcd-eva\base22','art\continuity\sit0','art\feel01','art\action0')
foreach($outfit in 0..5){$names+="art\dream$outfit"}
$names+='art\radio-fila\base6'
foreach($part in 'Base','Daily','Face','Gift','Hands','Cozy','Seat','Turn'){$names+="art\chibi\q23$part"}
$assets=foreach($name in $names){
    $file=Get-Item -LiteralPath (Join-Path $root "$name.png")
    "/resource:$($file.FullName),$($file.Name)"
}
& "$fx\csc.exe" /nologo /optimize+ /target:exe /main:StrokeProbe /codepage:65001 "/out:$out" @refs @files @assets $probe
if($LASTEXITCODE){throw 'Stroke test build failed'}
& $out
if($LASTEXITCODE){throw 'Stroke test run failed'}
