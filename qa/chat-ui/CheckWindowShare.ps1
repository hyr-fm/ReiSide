param([Parameter(Mandatory=$true)][string]$InputExe)
$ErrorActionPreference = 'Stop'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = @('System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase','WPF\UIAutomationTypes','WPF\UIAutomationProvider','System.Web.Extensions') | ForEach-Object { "/reference:$fx\$_.dll" }
$app = (Resolve-Path -LiteralPath $InputExe).Path
$run = New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot ("mock-" + [Guid]::NewGuid().ToString("N")))
$probe = Join-Path $run.FullName ("Look" + [Guid]::NewGuid().ToString("N").Substring(0,10) + ".exe")
& "$fx\csc.exe" /nologo /target:exe /platform:x64 /codepage:65001 /optimize+ "/out:$probe" @refs (Join-Path $PSScriptRoot 'WindowShare.cs')
if ($LASTEXITCODE) { throw 'Window share probe build failed' }
Push-Location -LiteralPath $run.FullName
try {
    & $probe $app
    if ($LASTEXITCODE) { throw "Window share verification failed ($LASTEXITCODE)" }
} finally { Pop-Location }
