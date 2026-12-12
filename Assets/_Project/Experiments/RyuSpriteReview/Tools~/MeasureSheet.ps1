param([Parameter(Mandatory)][string]$Sheet)
Add-Type -AssemblyName System.Drawing
$bitmap = [Drawing.Bitmap]::new((Resolve-Path $Sheet).Path)
try {
    $meta = [IO.File]::ReadAllText((Resolve-Path "$Sheet.meta"))
    $rects = [regex]::Matches($meta,'(?m)^      name: (\S+)\s+rect:\s+serializedVersion: \d+\s+x: (\d+)\s+y: (\d+)\s+width: (\d+)\s+height: (\d+)')
    $samples = foreach ($rect in $rects) {
        $v = $rect.Groups
        $w = [int]$v[4].Value
        $h = [int]$v[5].Value
        $slice = $bitmap.Clone([Drawing.Rectangle]::new([int]$v[2].Value,$bitmap.Height-[int]$v[3].Value-$h,$w,$h),[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try { [Drawing.Bitmap]::new($slice,48,48) } finally { $slice.Dispose() }
    }
    for ($i=0; $i -lt $samples.Count; $i++) {
        $next = ($i+1)%$samples.Count
        $difference=0.0
        $shape=0
        for ($y=0; $y -lt 48; $y++) {
            for ($x=0; $x -lt 48; $x++) {
                $a=$samples[$i].GetPixel($x,$y)
                $b=$samples[$next].GetPixel($x,$y)
                if (($a.A -gt 127) -ne ($b.A -gt 127)) { $shape++ }
                foreach ($channel in 'R','G','B') {
                    $difference += [math]::Abs(($a.$channel*$a.A-$b.$channel*$b.A)/255.0)
                }
            }
        }
        [pscustomobject]@{Frame=$rects[$i].Groups[1].Value; Next=$rects[$next].Groups[1].Value; SilhouettePercent=[math]::Round(100*$shape/2304,1); MeanRGBChange=[math]::Round($difference/6912,2)}
    }
} finally {
    foreach ($sample in $samples) { $sample.Dispose() }
    $bitmap.Dispose()
}
