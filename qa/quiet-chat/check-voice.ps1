$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$run = New-Item -ItemType Directory -Path (Join-Path $root ('qa-voice-' + [Guid]::NewGuid().ToString('N')))
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = @('System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase','WPF\UIAutomationTypes','WPF\UIAutomationProvider','System.Web.Extensions','System.Security','System.Net.Http') | ForEach-Object { "/reference:$fx\$_.dll" }
$files = Get-ChildItem -LiteralPath $root,(Join-Path $root 'src') -File -Filter '*.cs' | Select-Object -ExpandProperty FullName
$out = Join-Path $run.FullName 'VoiceProbe.exe'
& "$fx\csc.exe" /nologo /target:exe /main:VoiceProbe /codepage:65001 "/out:$out" @refs @files (Join-Path $PSScriptRoot 'VoiceProbe.cs')
if ($LASTEXITCODE) { throw 'Voice probe build failed' }
$report = Join-Path $run.FullName 'review.md'
& $out | Tee-Object -Variable review
if ($LASTEXITCODE) { throw 'Voice probe failed' }
Set-Content -LiteralPath $report -Value $review -Encoding utf8
Write-Output $report
