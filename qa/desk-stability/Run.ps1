param(
    [string]$InputExe = (Join-Path $PSScriptRoot '..\..\dist-v2.1.11\绫波丽桌宠.exe'),
    [string]$Label = 'current',
    [switch]$Brief
)
$ErrorActionPreference='Stop'
if($Label -notmatch '^[A-Za-z0-9_\-]+$'){throw 'Invalid run label.'}
$out=Join-Path $PSScriptRoot $Label
[IO.Directory]::CreateDirectory($out)|Out-Null
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('System','System.Core','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase') | ForEach-Object {"/reference:$fx\$_.dll"}
$code=Join-Path $PSScriptRoot 'Probe.cs'
$exe=Join-Path $out 'Probe.exe'
$inputPath=(Resolve-Path -LiteralPath $InputExe).Path
& "$fx\csc.exe" /nologo /optimize+ /target:exe /platform:anycpu /codepage:65001 @refs "/out:$exe" $code
if($LASTEXITCODE){throw 'Build failed.'}
Push-Location -LiteralPath $out
try {
    & $exe $inputPath $(if($Brief){'brief'}else{'all'})
    if($LASTEXITCODE){throw 'Test aborted. See report.txt.'}
} finally { Pop-Location }

