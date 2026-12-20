param([switch]$OnlyRig)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('System','System.Core','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase') | ForEach-Object {"/reference:$fx\$_.dll"}
$cache=Join-Path $PSScriptRoot 'work'
[IO.Directory]::CreateDirectory($cache)|Out-Null
$tool=Join-Path $cache 'Bake.exe'
& "$fx\csc.exe" /nologo /optimize+ /target:exe /codepage:65001 /platform:x64 @refs "/out:$tool" (Join-Path $PSScriptRoot 'Cloth.cs') (Join-Path $PSScriptRoot 'RigBake.cs') (Join-Path $PSScriptRoot 'FloorBake.cs') (Join-Path $root 'src\SideModel.cs')
if ($LASTEXITCODE) {throw 'Artwork calibration tool failed to compile'}
Push-Location -LiteralPath $root
try {
    & $tool $(if ($OnlyRig){'rig'}else{'all'})
    if ($LASTEXITCODE) {throw 'Artwork calibration failed'}
    $list=Get-ChildItem -LiteralPath 'art\continuity' -File -Filter '*.png' | Sort-Object Name | ForEach-Object {
        '{0}  {1}' -f (Get-FileHash -Algorithm SHA256 -LiteralPath $_.FullName).Hash,$_.Name
    }
    [IO.File]::WriteAllLines((Join-Path $root 'art\continuity.sha256'),[string[]]$list,[Text.Encoding]::ASCII)
} finally {Pop-Location}
