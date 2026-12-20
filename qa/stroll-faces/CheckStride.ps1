param([string]$InputExe=(Join-Path $PSScriptRoot '..\..\dist-v2.0.1\凌波丽桌宠.exe'),
      [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Label='stride')
$ErrorActionPreference='Stop'
# Use the same resource stream, kinematics and composite as the installed
# binary. Counting twelve unique static sprites was a 2.0-only assumption.
$runner=Join-Path $PSScriptRoot '..\continuity\Run.ps1'
foreach($test in @('Motion','Path','Seams','Stop','Floor')){
    & $runner -Label $Label -Test $test -InputExe $InputExe
}
