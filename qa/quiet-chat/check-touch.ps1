$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = @('System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase','WPF\UIAutomationTypes','WPF\UIAutomationProvider','System.Web.Extensions','System.Security','System.Net.Http') | ForEach-Object { "/reference:$fx\$_.dll" }
$files = Get-ChildItem -LiteralPath $root,(Join-Path $root 'src') -File -Filter '*.cs' | Select-Object -ExpandProperty FullName
$probe = Join-Path $PSScriptRoot 'TouchProbe.cs'
$out = Join-Path $PSScriptRoot 'TouchProbe.exe'
& "$fx\csc.exe" /nologo /target:exe /main:TouchProbe /codepage:65001 "/out:$out" @refs @files $probe
if ($LASTEXITCODE) {throw 'Touch probe build failed'}
& $out
if ($LASTEXITCODE) {throw 'Touch probe assertion failed'}
