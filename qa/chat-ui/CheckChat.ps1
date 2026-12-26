param([switch]$Window)
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$ErrorActionPreference='Stop'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = @('System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase','WPF\UIAutomationTypes','WPF\UIAutomationProvider','System.Web.Extensions','System.Security','System.Net.Http') | ForEach-Object { "/reference:$fx\$_.dll" }
$files = Get-ChildItem -LiteralPath $root,(Join-Path $root 'src') -File -Filter '*.cs' | Select-Object -ExpandProperty FullName
foreach($name in @("ProbeSettings","Probe","LocalChat")){
 $work=Join-Path $PSScriptRoot ("mock-$name-"+[Guid]::NewGuid().ToString("N"))
 $run=New-Item -ItemType Directory -Path $work
 New-Item -ItemType Directory -Path "$work\qa\chat-ui" | Out-Null
 $out = Join-Path $run.FullName 'ChatCheck.exe'
 $entry=if($name -eq 'LocalChat'){'Probe'}else{'ChatWindow'}
 $test=if($name -eq 'LocalChat'){Join-Path $root 'qa\quiet-chat\Probe.cs'}else{Join-Path $PSScriptRoot "$name.cs"}
 & "$fx\csc.exe" /nologo /target:exe "/main:$entry" /codepage:65001 "/out:$out" "/resource:$root\desk.png,desk.png" "/resource:$root\art\rei.ico,rei.ico" @refs @files $test
 if($LASTEXITCODE) {throw "Build failed: $name"}
 Push-Location $work
 try{
  $argsForTest=if($Window){'--window'}else{'--mock'}
  & $out $argsForTest *> report.txt
  Write-Output "$work exit=$LASTEXITCODE"
  Get-Content -LiteralPath report.txt -Tail 5
  if($LASTEXITCODE){throw "Chat check failed: $name"}
 }finally{Pop-Location}
}
