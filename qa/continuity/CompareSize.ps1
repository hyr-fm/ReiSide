# Compare two trusted builds of the same art on the same Windows host.
# Compare all active art and in-place interactions. Pre-04 walking recordings
# can be reproduced with the scripts at the corresponding earlier revision.
param(
    [Parameter(Mandatory=$true)][string]$PreviousExe,
    [Parameter(Mandatory=$true)][string]$InputExe,
    [switch]$Quick
)
$ErrorActionPreference='Stop'
$run='size-'+[guid]::NewGuid().ToString('N').Substring(0,12)
$checks=@('SingleFile','Floor')
if(!$Quick){$checks+=@('Poses','Chibi','Practice')}

function Invoke-SizeChecks([string]$Source,[string]$Label){
    $file=Get-Item -LiteralPath $Source
    $dir=Join-Path $PSScriptRoot $Label
    $bin=New-Item -ItemType Directory -Path (Join-Path $dir 'bin')
    $copy=Copy-Item -LiteralPath $file.FullName -Destination $bin.FullName -PassThru
    $hash=(Get-FileHash -Algorithm SHA256 -LiteralPath $copy.FullName).Hash
    Write-Host "$Label  $($copy.Length) bytes  $hash"
    foreach($test in $checks){
        & (Join-Path $PSScriptRoot 'Run.ps1') -Test $test -Label $Label -InputExe $copy.FullName | Out-Host
    }
    [pscustomobject]@{Folder=$dir;Bytes=$copy.Length;Sha256=$hash}
}

$before=Invoke-SizeChecks $PreviousExe ($run+'-before')
$after=Invoke-SizeChecks $InputExe ($run+'-after')
function Compare-ResultFile([string]$Name){
    $old=(Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $before.Folder $Name)).Hash
    $new=(Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $after.Folder $Name)).Hash
    if($old -ne $new){throw "Mismatch: $Name"}
}
foreach($item in 'frames.tsv','floor.csv'){Compare-ResultFile $item}
$previews=@(Get-ChildItem -LiteralPath $before.Folder -Filter '*.png' -File)
if(!$previews.Count -or $previews.Count -ne @(Get-ChildItem -LiteralPath $after.Folder -Filter '*.png' -File).Count){
    throw 'Missing or extra visual comparisons'
}
foreach($picture in $previews){Compare-ResultFile $picture.Name}
$frames=Join-Path $after.Folder 'frames.tsv'
$report=[pscustomobject]@{
    Before=$before;After=$after;SavedBytes=($before.Bytes-$after.Bytes)
    SavedPercent=[Math]::Round(100.0*($before.Bytes-$after.Bytes)/$before.Bytes,2)
    Below100MB=($after.Bytes -lt 100000000)
    FrameRows=((Get-Content -LiteralPath $frames).Count-1)
    FrameManifestSha256=(Get-FileHash -Algorithm SHA256 -LiteralPath $frames).Hash
    EqualPreviews=$previews.Count
}
$report | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $after.Folder 'size.json') -Encoding UTF8
$report
