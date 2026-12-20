# Read-only QA for a transparent four-pose PNG. Bounds are inclusive and zero-based.
param(
    [Parameter(Position=0)][string]$Path = (Join-Path $PSScriptRoot 'poses.png'),
    [ValidateRange(1,255)][int]$Threshold = 32,
    [ValidateRange(1,4096)][int]$StandingHeight = 180
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
if (-not ('ReiAlphaProfile' -as [type])) {
    Add-Type -TypeDefinition @'
public sealed class ReiAlphaProfile {
    public int[] Top, Bottom, Count;
    public int Transparent, Opaque, Visible;
    public static int[] Outside(byte[] bgra, int w, int h, int[] rects) {
        int[] result = new int[5];
        for (int y=0, i=3; y<h; y++) {
            for (int x=0; x<w; x++, i+=4) {
                bool inside=false;
                for(int k=0;k<rects.Length;k+=4) {
                    if(x>=rects[k] && y>=rects[k+1] && x<=rects[k+2] && y<=rects[k+3]) {
                        inside=true; break;
                    }
                }
                int a=bgra[i];
                if (inside) {
                    if(a>=245) result[4]++;
                    continue;
                }
                result[0]++;
                if(a==0) result[1]++;
                if(a>result[2]) result[2]=a;
                result[3]+=a;
            }
        }
        return result;
    }
    public ReiAlphaProfile(byte[] bgra, int w, int h, int threshold) {
        Top = new int[w]; Bottom = new int[w]; Count = new int[w];
        for (int x=0; x<w; x++) { Top[x]=h; Bottom[x]=-1; }
        for (int y=0, i=3; y<h; y++) {
            for (int x=0; x<w; x++, i+=4) {
                byte a=bgra[i];
                if (a==0) Transparent++;
                if (a==255) Opaque++;
                if (a<threshold) continue;
                if (Count[x]++==0) Top[x]=y;
                Bottom[x]=y; Visible++;
            }
        }
    }
}
'@
}
$file = Get-Item -LiteralPath $Path
$bmp = [System.Drawing.Bitmap]::new($file.FullName)
try {
    $w = $bmp.Width
    $h = $bmp.Height
    if ($w -lt 8) { throw 'Sheet too narrow.' }
    $rect = [System.Drawing.Rectangle]::new(0,0,$w,$h)
    $bits = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly,
                          [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $data = [byte[]]::new($w * $h * 4)
        for ($y=0; $y -lt $h; $y++) {
            $ptr = [IntPtr]::Add($bits.Scan0, $bits.Stride * $y)
            [System.Runtime.InteropServices.Marshal]::Copy($ptr, $data, $w * 4 * $y, $w * 4)
        }
        $a = [ReiAlphaProfile]::new($data,$w,$h,$Threshold)
    } finally { $bmp.UnlockBits($bits) }
} finally { $bmp.Dispose() }

$area = $w * $h
$warn = @()
if ($a.Transparent -eq 0) { $warn += 'No fully transparent pixels.' }
if ($a.Visible -eq 0) { throw 'No visible pixels above threshold.' }
# Search for a clear gutter near each expected quarter. Report any ambiguous split.
$cuts = @(0)
$gutters = @()
for ($i=1; $i -le 3; $i++) {
    $target = $w * $i / 4
    $lo = [int][Math]::Ceiling($target - $w/8)
    $hi = [int][Math]::Floor($target + $w/8)
    $best = [int]$target
    $length = 0
    $start = $lo
    for ($x=$lo; $x -le $hi+1; $x++) {
        if ($x -le $hi -and $a.Count[$x] -eq 0) { continue }
        $mid = [int][Math]::Floor(($start+$x)/2)
        if (($x-$start -gt $length) -or ($x-$start -eq $length -and
            [Math]::Abs($mid-$target) -lt [Math]::Abs($best-$target))) {
            $best = $mid
            $length = $x-$start
        }
        $start = $x+1
    }
    if (!$length) { $warn += "No empty gutter at cut $i. Approximate bounds only." }
    $cuts += $best
    $gutters += $length
}
$cuts += $w
$poses = @()
$names = @('standing','chin-rest','knees','reading')
for ($i=0; $i -lt 4; $i++) {
    $xs = @($cuts[$i]..($cuts[$i+1]-1) | Where-Object { $a.Count[$_] -gt 0 })
    if (!$xs.Count) { throw "No visible pixels in slot $($i+1)." }
    $left = $xs[0]
    $right = $xs[-1]
    $top = [int]($a.Top[$xs] | Measure-Object -Minimum).Minimum
    $bottom = [int]($a.Bottom[$xs] | Measure-Object -Maximum).Maximum
    if (!$left -or !$top -or $right -eq $w-1 -or $bottom -eq $h-1) {
        $warn += "Pose $($i+1) touches canvas edge."
    }
    $width = $right-$left+1
    $height = $bottom-$top+1
    if (!$i) { $scale = $StandingHeight / $height }
    $poses += [pscustomobject]@{
        pose=$names[$i]; left=$left; top=$top; right=$right; baseline=$bottom
        width=$width; height=$height
        displayWidth=[int][Math]::Round($width*$scale)
        displayHeight=[int][Math]::Round($height*$scale)
    }
}
$rects = [int[]]@($poses | ForEach-Object { $_.left; $_.top; $_.right; $_.baseline })
$bg = [ReiAlphaProfile]::Outside($data, $w, $h, $rects)
[pscustomobject]@{
    file=$file.Name; width=$w; height=$h; alphaThreshold=$Threshold
    transparentPixels=$a.Transparent; opaquePixels=$a.Opaque
    semitransparentPixels=$area-$a.Transparent-$a.Opaque
    transparentPercent=[Math]::Round(100*$a.Transparent/$area,2)
    outsideBounds=[pscustomobject]@{
        pixels=$bg[0]; transparent=$bg[1]; nonZero=$bg[0]-$bg[1]; maxAlpha=$bg[2]
        meanAlpha=if ($bg[0]) { [Math]::Round($bg[3]/$bg[0],4) }
    }
    nearlyOpaquePixelsInsideBounds=$bg[4]
    cuts=$cuts; gutterWidths=$gutters; scale=$scale; poses=$poses; warnings=$warn
} | ConvertTo-Json -Depth 4
