# Keep the release and the editable project separate. Never walk a test
# directory recursively. Mock chat stores and raw activity logs stay local.
[CmdletBinding(DefaultParameterSetName='Full')]
param(
    [Parameter(ParameterSetName='Full')][string]$ReleaseFolder=(Join-Path $PSScriptRoot '..\..\release-v2.0.1'),
    [Parameter(ParameterSetName='Build',Mandatory=$true)]
    [ValidatePattern('^v[0-9]+\.[0-9]+\.[0-9]+$')][string]$BuildTag,
    [string]$ArchiveFolder=(Join-Path $PSScriptRoot '..\..')
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$out=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ArchiveFolder)
$null=[IO.Directory]::CreateDirectory($out)
$tag=if($BuildTag){$BuildTag}else{'v2.0.1'}
$win=Join-Path $out "ReiSide-$tag-Windows.zip"
$source=Join-Path $out "ReiSide-$tag-Source.zip"
if(Test-Path -LiteralPath $win){throw "Archive already exists: $win"}
if($BuildTag){
    $buildDir='local-build\'+[guid]::NewGuid().ToString('N')
    & (Join-Path $root 'build.ps1') -Destination $buildDir
    $edition=Join-Path $root $buildDir
}else{
    if(Test-Path -LiteralPath $source){throw "Archive already exists: $source"}
    $edition=(Resolve-Path -LiteralPath $ReleaseFolder).Path
}
$share=@('凌波丽桌宠.exe','使用说明.txt','五套换装.png','互动预览.png')
$binary=Join-Path $edition $share[0]
if((Get-Item -LiteralPath $binary).VersionInfo.FileVersion -ne ($tag.Substring(1)+'.0')){throw 'Unexpected executable version.'}
if($BuildTag){
    $test=Start-Process -FilePath $binary -WorkingDirectory $edition -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
    if($test.ExitCode -ne 0 -or !(Test-Path -LiteralPath (Join-Path $edition 'test-ok.txt'))){
        throw "Self-test failed. See $edition\test-failed.txt"
    }
    Copy-Item -LiteralPath (Join-Path $root '使用说明.txt') -Destination $edition
    $changes=[IO.File]::ReadAllText((Join-Path $root 'CHANGELOG.md'))
    $section=[regex]::Match($changes,'(?ms)^## '+[regex]::Escape($tag)+'\r?\n(.+?)(?=^## |\z)')
    if(!$section.Success){throw "Missing CHANGELOG.md entry for $tag"}
    [IO.File]::WriteAllText((Join-Path $out "ReiSide-$tag.md"),$section.Groups[1].Value.Trim())
}else{
    $hash=(Get-FileHash -Algorithm SHA256 -LiteralPath $binary).Hash.ToLowerInvariant()
    foreach($html in '散步与日常对照.html','AI 试玩报告.html'){
        if(![IO.File]::ReadAllText((Join-Path $edition $html)).Contains($hash)){throw "Recording does not match $hash"}
        $share+=$html
    }
}
$notices=@('LICENSE','CREDITS.txt','CHANGELOG.md')
function Get-CompanionSourceFiles {
    $files=$notices+@(
        'build.ps1','check.ps1','desk.png','poses.png','winter.png','使用说明.txt','编译说明.txt',
        'README.md','CONTRIBUTING.md','docs/五套换装.png','docs/互动预览.png','.gitignore',
        'ChatCoreLocal.cs','ChatCoreOnline.cs','ChatStore.cs','ChatUiAi.cs','ChatUiConversation.cs','ChatUiRecords.cs','ChatUiStyle.cs','ChatWindow.cs',
        'Eyes.cs','Life.cs','Options.cs','Shell.cs','Stride.cs',
        'art/rei.ico','art/night.png','art/duffle.png','art/pilot.png','art/sit0.png','art/stroll.sha256','art/continuity.sha256',
        'qa/desk-loop/check-stroke.ps1','qa/desk-loop/StrokeProbe.cs','qa/desk-stability/Run.ps1','qa/desk-stability/Probe.cs',
        'qa/quiet-chat/check-touch.ps1','qa/quiet-chat/TouchProbe.cs','qa/quiet-pixels/Check.ps1','qa/quiet-pixels/Compare.cs',
        'qa/stroll-faces/CheckStride.ps1'
    )
    foreach($cs in 'Art','BookPage','Companion','DeskLids','Gait','Gallery','Pet','Program','Requests','SideModel','Trail','Verification'){
        $files+="src/$cs.cs"
    }
    foreach($id in 0..5){
        foreach($p in 'action','aside','dream','tilt'){$files+="art/$p$id.png"}
        if($id -ge 2){$files+="art/base$id.png"}
        foreach($j in 0..3){if($id -gt 0 -or $j -lt 3){$files+="art/feel$id$j.png"}}
        foreach($p in 'a','b','c','t','n'){$files+="art/stride$id$p.png"}
    }
    $manifest=Get-Content -LiteralPath (Join-Path $root 'art\continuity.sha256')
    if($manifest.Count -ne 38){throw 'Wrong number of calibrated sheets.'}
    foreach($line in $manifest){
        if($line -notmatch '^([0-9A-F]{64})  ((?:stride[0-5][tn]|gait[0-5]|floor[0-5]|aside[0-5]|sit0|feel[1-5]3|winter|duffle)\.png)$'){throw 'Invalid image manifest.'}
        $name='art/continuity/'+$Matches[2]
        if((Get-FileHash -LiteralPath (Join-Path $root $name) -Algorithm SHA256).Hash -ne $Matches[1]){throw "Art changed: $name"}
        $files+=$name
    }
    foreach($file in @(
        'README.md','Bake.ps1','BuildReview.ps1','BuildStage.ps1','Run.ps1','Package.ps1',
        'Cloth.cs','Desktop.cs','Experience.cs','Fit.cs','Floor.cs','FloorBake.cs','HandsOn.cs','Migration.cs','Motion.cs','Path.cs',
        'Poses.cs','Practice.cs','Probe.cs','Range.cs','Record.cs','RigBake.cs','Seams.cs','Speech.cs','Stop.cs','Trip.cs',
        'Assemble.js','CheckNotes.js','CheckReview.js','Pack.js','PublishNotes.js','WebM.js','Report.html.in','Review.html.in'
    )){$files+="qa/continuity/$file"}
    $files
}
function New-CompanionArchive([string]$Base,[string[]]$Files,[string]$Destination){
    if($Files.Count -ne @($Files|Sort-Object -Unique).Count){throw 'Duplicate archive entry.'}
    $paths=@{}
    foreach($name in $Files){
        $folder=if($name -in $notices){$root}else{$Base}
        $file=Get-Item -LiteralPath (Join-Path $folder $name)
        if($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "Expected a file: $name"}
        $paths[$name]=$file.FullName
    }
    $pending=$Destination+'.'+[guid]::NewGuid().ToString('N')+'.partial'
    $zip=[IO.Compression.ZipFile]::Open($pending,[IO.Compression.ZipArchiveMode]::Create,[Text.Encoding]::UTF8)
    try{
        foreach($name in $Files){
            $null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$paths[$name],$name,[IO.Compression.CompressionLevel]::Optimal)
        }
    }finally{$zip.Dispose()}
    $zip=[IO.Compression.ZipFile]::OpenRead($pending)
    try{
        if($zip.Entries.Count -ne $Files.Count){throw 'Incomplete archive.'}
        foreach($name in $Files){
            $stream=$zip.GetEntry($name).Open()
            try{$digest=(Get-FileHash -Algorithm SHA256 -InputStream $stream).Hash}finally{$stream.Dispose()}
            if($digest -ne (Get-FileHash -LiteralPath $paths[$name] -Algorithm SHA256).Hash){throw "Archive mismatch: $name"}
        }
    }finally{$zip.Dispose()}
    [IO.File]::Move($pending,$Destination)
    [PSCustomObject]@{Name=[IO.Path]::GetFileName($Destination);Count=$Files.Count;Bytes=(Get-Item -LiteralPath $Destination).Length;Sha256=(Get-FileHash -LiteralPath $Destination).Hash}
}
New-CompanionArchive $edition ($share+$notices) $win
if(!$BuildTag){New-CompanionArchive $root (Get-CompanionSourceFiles) $source}
