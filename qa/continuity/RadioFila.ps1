param([Parameter(Mandatory=$true)][string]$InputExe)
$ErrorActionPreference='Stop'
$app=(Resolve-Path -LiteralPath $InputExe).Path
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase') | ForEach-Object {"/reference:$fx\$_.dll"}
$run=Join-Path $PSScriptRoot ("radio-fila-"+[Guid]::NewGuid().ToString("N"))
[IO.Directory]::CreateDirectory($run) | Out-Null
Write-Output "RadioFila output: $run"
$out=Join-Path $run 'RadioFila.exe'
& "$fx\csc.exe" /nologo /optimize+ /target:exe /codepage:65001 /platform:x64 @refs "/out:$out" (Join-Path $PSScriptRoot 'Probe.cs') (Join-Path $PSScriptRoot 'Trip.cs') (Join-Path $PSScriptRoot 'RadioFila.cs')
if ($LASTEXITCODE) {throw 'RadioFila build failed'}
Push-Location -LiteralPath $run
try {
    foreach($stage in 'save','reload'){
        & $out $app verify $stage | Tee-Object -FilePath 'RadioFila.log' -Append
        if ($LASTEXITCODE) {throw "RadioFila $stage failed"}
    }
} finally {Pop-Location}
