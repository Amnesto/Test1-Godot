# PowerShell 7 on Windows. Run the exported game with its data directory in place.
param(
    [Parameter(Mandatory)][string]$Game,
    [ValidateSet("1440x900", "2560x1440")][string]$Resolution = "1440x900"
)
$ErrorActionPreference = "Stop"
$exe = (Get-Item -LiteralPath $Game).FullName
$root = Join-Path $PSScriptRoot "../../shots/foliage-$([Guid]::NewGuid().ToString('N'))"
$root = [IO.Directory]::CreateDirectory($root).FullName
Write-Output "Frames and logs in $root"

# Only for these two daylight tours without weapons, markers, water or UI.
Add-Type -AssemblyName System.Drawing
if (-not ('FoliageProbe' -as [type])) {
    Add-Type -TypeDefinition @"
public static class FoliageProbe {
    static int L(byte[] b, int p) => (b[p] + b[p+1] * 2 + b[p+2]) / 4;
    public static int Count(byte[] b, int w, int h, int stride) {
        int hits = 0;
        for (int y = 9; y < h-9; y++) for (int x = 9; x < w-9; x++) {
            int p = y * stride + x * 3;
            if (b[p] < 190 || L(b,p) < 218) continue;
            int sum = 0;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                if (i != 0 || j != 0) sum += L(b, p + 8 * (i * 3 + j * stride));
            if (L(b,p) - sum / 8 >= 36) hits++;
        }
        return hits;
    }
}
"@
}
function Measure-FoliageFrame([string]$file) {
    $image = [Drawing.Bitmap]::new($file)
    try {
        if ("$($image.Width)x$($image.Height)" -ne $Resolution) { throw "Unexpected dimensions for $file" }
        $box = [Drawing.Rectangle]::new(0,0,$image.Width,$image.Height)
        $bits = $image.LockBits($box, [Drawing.Imaging.ImageLockMode]::ReadOnly, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
        try {
            $rgb = [byte[]]::new($bits.Stride * $image.Height)
            [Runtime.InteropServices.Marshal]::Copy($bits.Scan0, $rgb, 0, $rgb.Length)
            [FoliageProbe]::Count($rgb, $image.Width, $image.Height, $bits.Stride)
        } finally { $image.UnlockBits($bits) }
    } finally { $image.Dispose() }
}

$total = 0
foreach ($map in 'm091','m145') {
    $dir = [IO.Directory]::CreateDirectory((Join-Path $root $map)).FullName
    $poses = if ($map -eq 'm091') {
        foreach ($i in 0..59) {
            $x = 320 + ($i % 20) * .19
            $step = [Math]::Floor($i / 20)
            @{n="b$i"; cam=@($x,(58-14*$step),(66.28-24*$step)); look=@($x,4,(20-12*$step)); fov=40}
        }
    } else {
        foreach ($i in 0..35) {
            $x = 210 + $i * .24
            @{n="r$i"; cam=@($x,315,72.2); look=@($x,0,-62); fov=40}
        }
    }
    ConvertTo-Json -InputObject $poses -Depth 4 -Compress | Set-Content -LiteralPath "$dir/tour.json" -Encoding utf8NoBOM
    $argsGame = '--resolution {0} --position -3500,-2500 --log-file "{1}/frames.log" -- bench=160 viewport={0} map={2} side=ya:m2,yr:m2 q=3 qfar=4 pause gap=3 "tour={1}/tour.json" "out={1}" parts=Sky,Terrain,Plant' -f $Resolution,$dir.Replace('\','/'),$map
    $p = Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -ArgumentList $argsGame -WindowStyle Hidden -PassThru
    if (!$p.WaitForExit(180000) -or $p.ExitCode -ne 0 -or (Select-String -LiteralPath "$dir/frames.log" -Pattern 'ERROR:|SHADER ERROR')) {
        throw "Capture failed for $map. See $dir/frames.log"
    }
    $hits = @(foreach ($pose in $poses) {
        $file = Join-Path $dir "$($pose.n).jpg"
        $count = Measure-FoliageFrame $file
        if ($count) { [pscustomobject]@{ Frame=$pose.n; Pixels=$count } }
    })
    $total += $hits.Count
    Write-Output "$map  $($hits.Count)/$($poses.Count) frames flagged"
    $hits | Format-Table
}
if ($total) { throw "Inspect $total flagged frames in $root" }
