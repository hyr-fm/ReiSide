param(
    [Parameter(Mandatory=$true)][string]$InputExe,
    [Parameter(Mandatory=$true)][ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Label,
    [ValidateSet('Speech','Experience','Video','VideoDetection','QuickChat','Memory','Motion','Desktop','Display','Edges','Menus','Reminders','Poses','Path','Record','Stop','Migration','Identity','Fit','Practice','Reactions','TapFlow','Actions','OutfitSwitch','Facing','Wardrobe','Chibi','Range','Seams','Icons','SingleFile','Floor','AppCategory','VoiceClips')][string]$Test='Speech',
    [switch]$Baseline,
    [string]$PreviousExe
)
$ErrorActionPreference='Stop'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase','System.Web.Extensions') | ForEach-Object {"/reference:$fx\$_.dll"}
$app=(Resolve-Path -LiteralPath $InputExe).Path
$oldApp=if($PreviousExe){(Resolve-Path -LiteralPath $PreviousExe).Path}else{''}
$run=Join-Path $PSScriptRoot $Label
[IO.Directory]::CreateDirectory($run) | Out-Null
$out=Join-Path $run "$Test.exe"
$extra=@()
if($Test -eq 'Video'){
    $meta=Join-Path $env:WINDIR 'System32\WinMetadata'
    $refs+=@("/reference:$fx\System.Runtime.dll","/reference:$meta\Windows.Foundation.winmd","/reference:$meta\Windows.Media.winmd")
}
if($Test -eq 'Memory'){$extra+=Join-Path $PSScriptRoot 'Proactive.cs'}
if($Test -eq 'Experience'){$extra+=Join-Path $PSScriptRoot 'Rhythm.cs'}
if($Test -in @('Stop','Record','Desktop','Practice','Reactions','TapFlow','Actions','Facing','Wardrobe','Chibi','Floor')){$extra+=Join-Path $PSScriptRoot 'Trip.cs'}
if($Test -eq 'QuickChat'){$refs+="/reference:$fx\WPF\UIAutomationTypes.dll"}
& "$fx\csc.exe" /nologo /optimize+ /target:exe /codepage:65001 /platform:x64 @refs "/out:$out" (Join-Path $PSScriptRoot 'Probe.cs') @extra (Join-Path $PSScriptRoot "$Test.cs")
if ($LASTEXITCODE) {throw "$Test build failed"}
Push-Location -LiteralPath $run
try {
    & $out $app $(if($Baseline){'baseline'}else{'verify'}) $oldApp | Tee-Object -FilePath "$Test.log"
    if ($LASTEXITCODE) {throw "$Test failed"}
} finally {Pop-Location}
