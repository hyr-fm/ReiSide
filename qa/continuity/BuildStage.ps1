param([Parameter(Mandatory=$true)][ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Label)
$ErrorActionPreference='Stop'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('System','System.Core','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase') | ForEach-Object {"/reference:$fx\$_.dll"}
$out=Join-Path $PSScriptRoot "$Label\Stage.exe"
if(!(Test-Path -LiteralPath (Join-Path $PSScriptRoot "$Label\凌波丽桌宠.exe"))){throw "Build a QA binary in the label directory first."}
& "$fx\csc.exe" /nologo /optimize+ /target:winexe /codepage:65001 /platform:x64 /define:PRACTICE @refs "/out:$out" (Join-Path $PSScriptRoot 'Probe.cs') (Join-Path $PSScriptRoot 'Trip.cs') (Join-Path $PSScriptRoot 'HandsOn.cs')
if ($LASTEXITCODE) {throw "Stage failed"}
Get-Item -LiteralPath $out | Select-Object -ExpandProperty FullName
