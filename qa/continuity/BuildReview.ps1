param(
    [string]$PreviousExe=(Join-Path $PSScriptRoot '..\..\release\凌波丽桌宠.exe'),
    [string]$InputExe=(Join-Path $PSScriptRoot '..\..\dist-v2.0.1\凌波丽桌宠.exe'),
    [string]$Output=(Join-Path $PSScriptRoot '..\..\dist-v2.0.1\散步与日常对照.html'),
    [switch]$Check
)
$ErrorActionPreference='Stop'
$previous=(Resolve-Path -LiteralPath $PreviousExe).Path
$current=(Resolve-Path -LiteralPath $InputExe).Path
if($previous -eq $current){throw 'Please supply distinct production releases (2.0 and 2.0.1).'}
if([IO.Path]::GetExtension($Output) -ne '.html'){throw 'An HTML output path is required.'}
& node -e "require('sharp');require('playwright');"
if ($LASTEXITCODE) {throw 'The replay generator needs Node, sharp, Playwright and Microsoft Edge.'}
& "$PSScriptRoot\Run.ps1" -InputExe $previous -Test Record -Label original -Baseline
& "$PSScriptRoot\Run.ps1" -InputExe $current -Test Record -Label current
& node "$PSScriptRoot\Pack.js" original current
if ($LASTEXITCODE) {throw 'Local VP9 encoding failed'}
& node "$PSScriptRoot\Assemble.js" current $previous $current $Output
if ($LASTEXITCODE) {throw 'Replay packaging failed'}
if($Check){
    & node "$PSScriptRoot\CheckReview.js" $Output "$PSScriptRoot\current\review-check"
    if($LASTEXITCODE){throw 'Offline replay check failed'}
}
