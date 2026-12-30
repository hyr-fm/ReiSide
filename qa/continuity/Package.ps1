# Keep the release and the editable project separate. Never walk a test
# directory recursively. Mock chat stores and raw activity logs stay local.
[CmdletBinding(DefaultParameterSetName='Full')]
param(
    [Parameter(ParameterSetName='Full')][string]$ReleaseFolder=(Join-Path $PSScriptRoot '..\..\release-v2.0.1'),
    [Parameter(ParameterSetName='Build',Mandatory=$true)]
    [ValidatePattern('^v[0-9]+\.[0-9]+\.[0-9]+$')][string]$BuildTag,
    [Parameter(ParameterSetName='Build')][switch]$NotesOnly,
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
    # The notice above the download is also the first paragraph of both release notes.
    $readme=[IO.File]::ReadAllText((Join-Path $root 'README.md'))
    $license=[IO.File]::ReadAllText((Join-Path $root 'LICENSE')).Trim()
    $guide=[IO.File]::ReadAllText((Join-Path $root '使用说明.txt'))
    $notice=[regex]::Match($readme,'(?m)^> \*\*个人使用永久免费，禁止商用。\*\*[^\r\n]*(?:\r?\n> [^\r\n]*)*')
    $download="/releases/download/$tag/ReiSide-$tag-Windows.zip"
    if(!$license.Contains('六、侵权与法律责任') -or !$license.Contains('依法追究法律责任')){
        throw 'LICENSE 缺少侵权与法律责任条款。'
    }
    if(!$notice.Success -or !$notice.Value.Contains('[查看完整许可](LICENSE)') -or
       $readme.IndexOf($download) -lt ($notice.Index+$notice.Length)){
        throw 'README 下载链接前缺少完整的非商业使用提示，或版本链接不匹配。'
    }
    foreach($phrase in '禁止商用','倒卖','付费分发','捆绑销售','广告变现','依法追究'){
        if(!$guide.Contains($phrase) -or !$notice.Value.Contains($phrase)){
            throw "README 或使用说明缺少许可提示：$phrase"
        }
    }
    $changes=[IO.File]::ReadAllText((Join-Path $root 'CHANGELOG.md'))
    $section=[regex]::Match($changes,'(?ms)^## '+[regex]::Escape($tag)+'\r?\n(.+?)(?=^## |\z)')
    if(!$section.Success){throw "Missing CHANGELOG.md entry for $tag"}
    $notes=@{}
    $homepages=@{}
    foreach($platform in 'GitHub','Gitee'){
        $hostName=$platform.ToLowerInvariant()+'.com'
        $project="https://$hostName/hyr-fm/ReiSide"
        $homepage=$readme -replace 'https://(?:github|gitee)\.com/hyr-fm', "https://$hostName/hyr-fm"
        if($platform -eq 'Gitee'){
            $homepage=$homepage.Replace('/releases/latest)','/releases)').Replace('打开[最新版本]','打开[发行版]')
            $homepage=$homepage.Replace('开发者可选择 **Source code**。','直接使用桌宠无需下载源码。')
        }
        if(!$homepage.Contains($project+$download)){throw "Wrong $platform download link."}
        $homepages[$platform]=$homepage
        $header=$notice.Value.Replace('](LICENSE)',"]($project/blob/main/LICENSE)")
        $body=$section.Groups[1].Value.Trim() -replace 'https://(?:github|gitee)\.com/hyr-fm', "https://$hostName/hyr-fm"
        $notes[$platform]=$header+"`n`n"+$body+"`n"
        if(Test-Path -LiteralPath (Join-Path $out $platform)){throw "Output already exists: $out\$platform"}
    }
    $workflowNotes=Join-Path $out "ReiSide-$tag.md"
    if(Test-Path -LiteralPath $workflowNotes){throw "Already exists: $workflowNotes"}
    if(!$NotesOnly){
        $buildDir='local-build\'+[guid]::NewGuid().ToString('N')
        & (Join-Path $root 'build.ps1') -Destination $buildDir -RequireAutoWatch
        $edition=Join-Path $root $buildDir
    }
}else{
    if(Test-Path -LiteralPath $source){throw "Archive already exists: $source"}
    $edition=(Resolve-Path -LiteralPath $ReleaseFolder).Path
}
function Write-ReleaseMaterials {
    foreach($platform in 'GitHub','Gitee'){
        $folder=Join-Path $out $platform
        $null=New-Item -Path $folder -ItemType Directory -ErrorAction Stop
        [IO.File]::WriteAllText((Join-Path $folder 'README.md'),$homepages[$platform])
        [IO.File]::WriteAllText((Join-Path $folder '发行说明.txt'),$notes[$platform],[Text.UTF8Encoding]::new($true))
        if(!$NotesOnly){[IO.File]::Copy($win,(Join-Path $folder ([IO.Path]::GetFileName($win))))}
    }
    # release.yml reads this exact file for the GitHub tag.
    [IO.File]::WriteAllText($workflowNotes,$notes.GitHub)
}
if($NotesOnly){Write-ReleaseMaterials; return}
$program='绫波丽桌宠.exe'
# Full mode can also verify the original 2.0.1 package and its hash-bound reports.
if(!$BuildTag -and !(Test-Path -LiteralPath (Join-Path $edition $program))){$program='凌波丽桌宠.exe'}
$notices=@('LICENSE','CREDITS.txt','CHANGELOG.md')
$binary=Join-Path $edition $program
if((Get-Item -LiteralPath $binary).VersionInfo.FileVersion -ne ($tag.Substring(1)+'.0')){throw 'Unexpected executable version.'}
if($BuildTag){
    $test=Start-Process -FilePath $binary -WorkingDirectory $edition -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
    if($test.ExitCode -ne 0 -or !(Test-Path -LiteralPath (Join-Path $edition 'test-ok.txt'))){
        throw "Self-test failed. See $edition\test-failed.txt"
    }
    $share=@($program,'使用说明.txt','更新指南.txt')
    foreach($doc in '使用说明.txt','更新指南.txt'){
        $text=[IO.File]::ReadAllText((Join-Path $root $doc))
        if(!$text.Split([char]10)[0].TrimEnd().EndsWith($tag)){throw "Wrong version in $doc"}
        if($doc -eq '使用说明.txt'){
            $credits=[IO.File]::ReadAllText((Join-Path $root 'CREDITS.txt')).Trim()
            if(!$credits -or !$license){throw 'Missing credits or license.'}
            $text=$text.TrimEnd()+"`n`n制作与贡献`n$credits`n`n$license`n"
        }
        [IO.File]::WriteAllText((Join-Path $edition $doc),($text -replace '\r?\n',"`r`n"),[Text.UTF8Encoding]::new($true))
    }
}else{
    $share=@($program,'使用说明.txt','五套换装.png','互动预览.png')+$notices
    $hash=(Get-FileHash -Algorithm SHA256 -LiteralPath $binary).Hash.ToLowerInvariant()
    foreach($html in '散步与日常对照.html','AI 试玩报告.html'){
        if(![IO.File]::ReadAllText((Join-Path $edition $html)).Contains($hash)){throw "Recording does not match $hash"}
        $share+=$html
    }
}
function Get-CompanionSourceFiles {
    $files=$notices+@(
        'build.ps1','tools/PackSheets.cs','tools/PackVoices.cs','check.ps1','desk.png','poses.png','winter.png','使用说明.txt','更新指南.txt','编译说明.txt',
        'README.md','CONTRIBUTING.md','docs/v2.1.1-整合验收.md','docs/五套换装.png','docs/衣柜预览.png','docs/互动预览.png','.gitignore',
        'ChatCoreLocal.cs','ChatCoreOnline.cs','ChatTopicMemory.cs','ChatEvents.cs','ChatProactive.cs','ChatStore.cs','ChatUiAi.cs','ChatUiConversation.cs','ChatUiQuick.cs','ChatUiRecords.cs','ChatUiStyle.cs','ChatWindow.cs',
        'ChatCoreWindowShare.cs','ChatUiWindowShare.cs','WindowSource.cs',
        'qa/chat-ui/CheckChat.ps1','qa/quiet-chat/Probe.cs','qa/chat-ui/CheckWindowShare.ps1','qa/chat-ui/WindowShare.cs','qa/chat-ui/Probe.cs','qa/chat-ui/ProbeSettings.cs',
        'Eyes.cs','Life.cs','Options.cs','Shell.cs',
        'art/rei.ico','art/night.png','art/duffle.png','art/pilot.png','art/sit0.png','art/stroll.sha256','art/continuity.sha256',
        'qa/desk-loop/check-stroke.ps1','qa/desk-loop/StrokeProbe.cs','qa/desk-stability/Run.ps1','qa/desk-stability/Probe.cs',
        'qa/quiet-chat/check-touch.ps1','qa/quiet-chat/TouchProbe.cs','qa/quiet-pixels/Check.ps1','qa/quiet-pixels/Compare.cs',
        'qa/quiet-chat/check-voice.ps1','qa/quiet-chat/VoiceProbe.cs',
        'qa/stroll-faces/CheckStride.ps1'
    )
    foreach($sheet in 'Base','Daily','Face','Gift','Hands','Cozy','Seat','Turn'){
        $files+="art/chibi/q23$sheet.png"
    }
    foreach($cs in 'AppActivity','ChibiEyes','ChibiUniform','Display','PetPanels','PetPlacement','LocalVoice','VoiceData','VoiceOutput',
        'Art','BookPage','Companion','CompanionName','DailyRhythm','DeskLids','DesktopSession','Interaction','TapReplies','Gallery','Gestures','OutfitChoice','Pet','Program','ReminderWindow','Requests','SheetData','SideModel','Verification','VideoActivity','VideoSessions','WorkReminder'){
        $files+="src/$cs.cs"
    }
    $files+='art/voice.sha256'
    $voices=Get-Content -LiteralPath (Join-Path $root 'art\voice.sha256') -Encoding UTF8
    if($voices.Count -ne 33){throw 'Wrong number of built-in voices.'}
    foreach($line in $voices){
        if($line -cnotmatch '^([0-9A-F]{64})  ([\u4e00-\u9fff]+(?:-[2-5])?\.wav)$'){throw 'Invalid voice manifest.'}
        $name='art/voice/'+$Matches[2]
        if((Get-FileHash -LiteralPath (Join-Path $root $name)).Hash -cne $Matches[1]){throw "Voice changed: $name"}
        $files+=$name
    }
    $files+='art/radio-fila.sha256'
    foreach($sheet in 'base6','action6','aside6','tilt6','feel60','feel61','feel62','feel63','floor6','stride6t','stride6n','gait6'){
        $files+="art/radio-fila/$sheet.png"
    }
    $files+='art/mcd-eva.sha256'
    foreach($pose in 'base22','action22','aside22','tilt22','feel220','feel221','feel222','feel223','floor22','stride22t','stride22n','gait22'){
        $files+="art/mcd-eva/$pose.png"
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
        'README.md','Bake.ps1','BuildReview.ps1','BuildStage.ps1','Run.ps1','Package.ps1','CompareSize.ps1','SingleFile.cs',
        'Actions.cs','AppCategory.cs','Chibi.cs','Display.cs','Edges.cs','Icons.cs','Menus.cs','OutfitSwitch.cs','Reactions.cs','TapFlow.cs','VoiceClips.cs',
        'Cloth.cs','Desktop.cs','Experience.cs','Facing.cs','Fit.cs','Floor.cs','FloorBake.cs','HandsOn.cs','Memory.cs','Identity.cs','Migration.cs','Motion.cs','Path.cs',
        'Poses.cs','Practice.cs','Proactive.cs','Probe.cs','QuickChat.cs','RadioFila.cs','RadioFila.ps1','Range.cs','Record.cs','Reminders.cs','Rhythm.cs','RigBake.cs','Seams.cs','Speech.cs','Stop.cs','Trip.cs','Video.cs','VideoDetection.cs','Wardrobe.cs',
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
New-CompanionArchive $edition $share $win
if($BuildTag){Write-ReleaseMaterials}else{New-CompanionArchive $root (Get-CompanionSourceFiles) $source}
