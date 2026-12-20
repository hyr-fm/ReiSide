param([string]$Destination='dist-v2.0.1',[switch]$Playtest)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase','WPF\UIAutomationTypes','WPF\UIAutomationProvider') | ForEach-Object {"/reference:$fx\$_.dll"}
$out=Join-Path $PSScriptRoot $Destination
[IO.Directory]::CreateDirectory($out) | Out-Null
$names=@('poses','desk','art\pilot','art\base2','art\base3','art\base4','art\base5')
# Do not silently combine work-in-progress gait studies or older head scales.
$walkSet=@{}
foreach($entry in (Get-Content -LiteralPath 'art\stroll.sha256')){
  if($entry -notmatch '^([0-9A-F]{64})  (stride[0-5][abctn]\.png)$'){throw 'Invalid walking set'}
  $walkSet[$Matches[2]]=$Matches[1]
}
if($walkSet.Count -ne 30){throw 'Expected six complete walking sets'}
foreach($sheet in $walkSet.Keys){
  if((Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path 'art' $sheet)).Hash -ne $walkSet[$sheet]){
    throw "Walking sheet does not match the reviewed set: $sheet"
  }
}
$matched=@{}
foreach($entry in (Get-Content -LiteralPath 'art\continuity.sha256')){
  if($entry -notmatch '^([0-9A-F]{64})  ((?:stride[0-5][tn]|gait[0-5]|floor[0-5]|aside[0-5]|sit0|feel[1-5]3|winter|duffle)\.png)$'){throw 'Invalid calibrated sheet'}
  $matched[$Matches[2]]=$Matches[1]
}
if($matched.Count -ne 38){throw 'Expected six calibrated sets and two standing coats'}
foreach($sheet in ($matched.Keys | Sort-Object)){
  $file=Join-Path 'art\continuity' $sheet
  if((Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash -ne $matched[$sheet]){throw "Rebuild calibrated art: $sheet"}
  $names+=$file.Substring(0,$file.Length-4)
}
foreach($n in 0..5){
  foreach($prefix in @('action','tilt','dream')){$names+="art\$prefix$n"}
  foreach($j in 0..2){$names+="art\feel$n$j"}
}
$names+='art\night'
$refs+=@("System.Web.Extensions","System.Security","System.Net.Http") | ForEach-Object {"/reference:$fx\$_.dll"}
$assets=foreach($name in $names){
  $file=Get-Item -LiteralPath "$name.png"
  "/resource:$($file.FullName),$($file.Name)"
}
$assets+='/resource:CREDITS.txt,CREDITS.txt'
$files=Get-ChildItem -Path .\*.cs,.\src\*.cs | Select-Object -ExpandProperty FullName
if($Playtest){$refs+='/define:PLAYTEST'}
$exe=Join-Path $out $(if($Playtest){'凌波丽桌宠-2.0.1-试玩.exe'}else{'凌波丽桌宠.exe'})
& "$fx\csc.exe" /nologo /target:winexe /platform:anycpu /codepage:65001 /optimize+ /win32icon:art\rei.ico "/out:$exe" @refs @assets @files
if($LASTEXITCODE){throw 'C# build failed'}
Get-Item -LiteralPath $exe | Select-Object FullName,Length
