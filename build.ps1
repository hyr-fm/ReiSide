param([string]$Destination='dist-v2.1.12',[switch]$Playtest,[switch]$OriginalPng,[switch]$RequireAutoWatch)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase','WPF\UIAutomationTypes','WPF\UIAutomationProvider') | ForEach-Object {"/reference:$fx\$_.dll"}
$out=Join-Path $PSScriptRoot $Destination
[IO.Directory]::CreateDirectory($out) | Out-Null
# Only the reviewed voice manifest may contribute to the executable. Never
# collect clips from the user's optional folder or from a QA fixture.
$voiceResources=@{}
foreach($entry in (Get-Content -LiteralPath 'art\voice.sha256' -Encoding UTF8)){
  if($entry -cnotmatch '^([0-9A-F]{64})  ((?:早安|欢迎回来|晚安|呼唤|喂食|收礼|摸头|牵手|轻点|关心|计时结束|告别)(?:-[2-5])?\.wav)$'){throw 'Invalid voice manifest entry'}
  $hash=$Matches[1]; $name=$Matches[2]
  $file=Get-Item -LiteralPath (Join-Path 'art\voice' $name)
  if($voiceResources.ContainsKey($name) -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
    (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash -cne $hash){throw "Invalid or changed voice: $name"}
  $voiceResources[$name]=$file.FullName
}
if($voiceResources.Count -ne 33){throw 'Expected 33 built-in voice files'}
Write-Host "Verified $($voiceResources.Count) built-in voice files."
$names=@('poses','desk','art\pilot','art\base2','art\base3','art\base4','art\base5')
# Keep the reviewed seated, standing and looking-aside frames. Gait sheets are archival only.
$matched=@{}
foreach($entry in (Get-Content -LiteralPath 'art\continuity.sha256')){
  if($entry -notmatch '^([0-9A-F]{64})  ((?:stride[0-5][tn]|gait[0-5]|floor[0-5]|aside[0-5]|sit0|feel[1-5]3|winter|duffle)\.png)$'){throw 'Invalid calibrated sheet'}
  $matched[$Matches[2]]=$Matches[1]
}
if($matched.Count -ne 38){throw 'Expected six calibrated sets and two standing coats'}
foreach($sheet in ($matched.Keys | Sort-Object)){
  if ($sheet -like 'stride*' -or $sheet -like 'gait*') {continue}
  $file=Join-Path 'art\continuity' $sheet
  if((Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash -ne $matched[$sheet]){throw "Rebuild calibrated art: $sheet"}
  $names+=$file.Substring(0,$file.Length-4)
}
foreach($n in 0..5){
  foreach($prefix in @('action','tilt','dream')){$names+="art\$prefix$n"}
  foreach($j in 0..2){$names+="art\feel$n$j"}
}
$names+='art\night'
# The sports outfit has its own fixed desk pose in base6. It needs neither
# a second desk sheet nor the original six outfits' offline gait sources.
$radio=@('base6','action6','aside6','tilt6','feel60','feel61','feel62','feel63','floor6','stride6t','stride6n','gait6')
foreach($entry in (Get-Content -LiteralPath 'art\radio-fila.sha256')){
  if($entry -cnotmatch '^([0-9A-F]{64})  ([a-z0-9]+)\.png$' -or $Matches[2] -notin $radio){throw 'Invalid RADIO EVA sheet'}
  $sheet=$Matches[2]
  $radio=@($radio | Where-Object {$_ -ne $sheet})
  if ($sheet -like 'stride*' -or $sheet -like 'gait*') {continue}
  $file="art\radio-fila\$sheet"
  if((Get-FileHash -Algorithm SHA256 -LiteralPath "$file.png").Hash -ne $Matches[1]){throw "RADIO EVA sheet changed: $sheet"}
  $names+=$file
}
if($radio.Count){throw "Missing RADIO EVA sheets: $radio"}
# The downcast desk pose is included in base22. Check every sheet used at runtime.
$mcEva=@('base22','action22','aside22','tilt22','feel220','feel221','feel222','feel223','floor22','stride22t','stride22n','gait22')
foreach($entry in (Get-Content -LiteralPath 'art\mcd-eva.sha256')){
  if($entry -cnotmatch '^([0-9A-F]{64})  ([a-z0-9]+)\.png$' -or $Matches[2] -notin $mcEva){throw 'Invalid McEva sheet'}
  $sheet=$Matches[2]
  $mcEva=@($mcEva | Where-Object {$_ -ne $sheet})
  if ($sheet -like 'stride*' -or $sheet -like 'gait*') {continue}
  $file="art\mcd-eva\$sheet"
  if((Get-FileHash -Algorithm SHA256 -LiteralPath "$file.png").Hash -ne $Matches[1]){throw "McEva sheet changed: $sheet"}
  $names+=$file
}
if($mcEva.Count){throw "Missing McEva sheets: $mcEva"}
foreach($sheet in 'Base','Daily','Face','Gift','Hands','Cozy','Seat','Turn'){
  $names+="art\chibi\q23$sheet"
}
$refs+=@("System.Web.Extensions","System.Security","System.Net.Http") | ForEach-Object {"/reference:$fx\$_.dll"}
# Server runners may lack Windows.Media.winmd. Use a supported SDK for release
# builds when installed. Only API references are used, nothing extra is shipped.
$meta=Join-Path $env:WINDIR 'System32\WinMetadata'
$media=Join-Path $meta 'Windows.Media.winmd'
$foundation=Join-Path $meta 'Windows.Foundation.winmd'
$sdk=$null
if($RequireAutoWatch){
  $kits=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10\UnionMetadata'
  $sdk=Get-ChildItem -LiteralPath $kits -Directory -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match '^10\.0\.\d+\.0$' -and [version]$_.Name -ge [version]'10.0.17763.0' -and
      (Test-Path -LiteralPath (Join-Path $_.FullName 'Windows.winmd') -PathType Leaf) } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
}
if($sdk){
  $mediaRefs=@((Join-Path $sdk.FullName 'Windows.winmd'))
}elseif((Test-Path $media) -and (Test-Path $foundation) -and [Diagnostics.FileVersionInfo]::GetVersionInfo($media).FileBuildPart -ge 17763){
  $mediaRefs=@($foundation,$media)
}elseif($RequireAutoWatch){
  throw 'Release builds require Windows media metadata or Windows SDK 10.0.17763.0 or newer.'
}else{
  $mediaRefs=@()
  Write-Warning 'No media session metadata. Manual watch only.'
}
if($mediaRefs.Count){
  Write-Host "Automatic watch enabled with $mediaRefs"
  $refs+=@('/define:MEDIA_SESSIONS',"/reference:$fx\System.Runtime.dll")
  foreach($winmd in $mediaRefs){$refs+="/reference:$winmd"}
}
$files=Get-ChildItem -Path .\*.cs,.\src\*.cs | Select-Object -ExpandProperty FullName
if($Playtest){$refs+='/define:PLAYTEST'}
$exe=Join-Path $out $(if($Playtest){'绫波丽桌宠-2.1.12-测试.exe'}else{'绫波丽桌宠.exe'})
$stage=$null
try {
  $sheets=foreach($name in $names){"$name.png"}
  $stage=(New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot ('local-build\pack-'+[guid]::NewGuid().ToString('N')))).FullName
  $encoder=Join-Path $stage 'PackVoices.exe'
  $bank=Join-Path $stage 'voice.bank'
  & "$fx\csc.exe" /nologo /target:exe /platform:x64 /codepage:65001 /optimize+ "/out:$encoder" tools\PackVoices.cs src\VoiceData.cs
  if($LASTEXITCODE){throw 'Voice packer build failed'}
  $clips=@($voiceResources.Values)
  & $encoder $bank @clips
  if($LASTEXITCODE){throw 'Voice packing failed'}
  if(!$OriginalPng){
    $packer=Join-Path $stage 'PackSheets.exe'
    & "$fx\csc.exe" /nologo /target:exe /platform:x64 /codepage:65001 /optimize+ "/out:$packer" @refs tools\PackSheets.cs src\SheetData.cs
    if($LASTEXITCODE){throw 'Sheet packer build failed'}
    & $packer $stage @sheets
    if($LASTEXITCODE){throw 'Sheet packing failed'}
  }
  $assets=foreach($sheet in $sheets){
    $file=Get-Item -LiteralPath $sheet
    if(!$OriginalPng){
      $packed=Join-Path $stage ($file.BaseName+'.sheet')
      if(Test-Path -LiteralPath $packed){$file=Get-Item -LiteralPath $packed}
    }
    "/resource:$($file.FullName),$($file.Name)"
  }
  $assets+="/resource:$bank,voice.bank"
  $assets+='/resource:CREDITS.txt,CREDITS.txt'
  $assets+='/resource:LICENSE,LICENSE'
  $assets+='/resource:art\rei.ico,rei.ico'
  & "$fx\csc.exe" /nologo /target:winexe /platform:anycpu /codepage:65001 /optimize+ /win32icon:art\rei.ico "/out:$exe" @refs @assets @files
  if($LASTEXITCODE){throw 'C# build failed'}
} finally {
  if($stage){
    Get-ChildItem -LiteralPath $stage -File | Remove-Item
    Remove-Item -LiteralPath $stage
  }
}
Get-Item -LiteralPath $exe | Select-Object FullName,Length
