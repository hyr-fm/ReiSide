param(
    [string]$InputExe = (Join-Path $PSScriptRoot '..\..\dist-v2.1.12\绫波丽桌宠.exe'),
    [string]$Label = 'current',
    [switch]$Quick,
    [switch]$Overlay
)
$ErrorActionPreference = 'Stop'
if ($Label -notmatch '^[a-zA-Z0-9_-]+$') { throw 'Please supply a plain run label.' }
$inputPath = (Resolve-Path -LiteralPath $InputExe).Path
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = @('System','System.Core','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase') |
    ForEach-Object { "/reference:$fx\$_.dll" }
$out = Join-Path $PSScriptRoot $Label
[IO.Directory]::CreateDirectory($out) | Out-Null
$exe = Join-Path $out 'Compare.exe'
$cs = Join-Path $PSScriptRoot 'Compare.cs'
& "$fx\csc.exe" /nologo /target:exe /optimize+ /codepage:65001 "/out:$exe" @refs $cs
if ($LASTEXITCODE) { throw 'Compilation failed.' }
Push-Location -LiteralPath $out
try {
    & $exe $inputPath $(if($Overlay){'overlay'}elseif($Quick){'quick'}else{'full'})
    if ($LASTEXITCODE) { throw 'See report.txt for details.' }
} finally { Pop-Location }

