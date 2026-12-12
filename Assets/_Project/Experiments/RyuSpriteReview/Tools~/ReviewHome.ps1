param([string]$CharacterFolder = (Join-Path $PSScriptRoot '../../../Art/Characters/Ryu'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Collections.Generic;
public static class SpriteReview {
    // Only erase isolated alpha islands up to eight pixels. Keep attached details.
    public static int Clean(Bitmap image, Rectangle rect) {
        int width = rect.Width, height = rect.Height;
        bool[] visited = new bool[width * height];
        int[] queue = new int[visited.Length];
        int removed = 0;
        for (int start = 0; start < visited.Length; start++) {
            if (visited[start]) continue;
            int count = 1;
            queue[0] = start;
            visited[start] = true;
            if (image.GetPixel(rect.X + start % width, rect.Y + start / width).A == 0) continue;
            for (int head = 0; head < count; head++) {
                int x = queue[head] % width, y = queue[head] / width;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++) {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || nx >= width || ny < 0 || ny >= height) continue;
                        int n = ny * width + nx;
                        if (visited[n]) continue;
                        visited[n] = true;
                        if (image.GetPixel(rect.X + nx, rect.Y + ny).A > 0) queue[count++] = n;
                    }
            }
            if (count > 8) continue;
            for (int i = 0; i < count; i++)
                image.SetPixel(rect.X + queue[i] % width, rect.Y + queue[i] / width, Color.Transparent);
            removed += count;
        }
        return removed;
    }
}
"@
foreach ($variant in @('', '16FramesVer')) {
    $source = Join-Path (Join-Path $CharacterFolder $variant) 'HomeSheet.png'
    $meta = [IO.File]::ReadAllText("$source.meta")
    $outputName = if ($variant) {'Home16'} else {'Home8'}
    $output = Join-Path (Split-Path $PSScriptRoot) "$outputName.png"
    $texture = [Drawing.Bitmap]::new((Resolve-Path $source).Path)
    try {
        $rects = [regex]::Matches($meta,'(?m)^      name: (Home\d+)\s+rect:\s+serializedVersion: \d+\s+x: (\d+)\s+y: (\d+)\s+width: (\d+)\s+height: (\d+)')
        if (!$rects.Count) {throw "No sprite rectangles in $source"}
        foreach ($entry in $rects) {
            $v = $entry.Groups
            $rect = [Drawing.Rectangle]::new([int]$v[2].Value, $texture.Height - [int]$v[3].Value - [int]$v[5].Value, [int]$v[4].Value, [int]$v[5].Value)
            $removed = [SpriteReview]::Clean($texture,$rect)
            "$outputName $($v[1].Value) removed $removed isolated pixels"
        }
        if (!(Test-Path "$output.meta")) {
            $newMeta = [regex]::Replace($meta,'(?m)^guid: [a-f0-9]+',('guid: '+[guid]::NewGuid().ToString('N')))
            [IO.File]::WriteAllText("$output.meta",$newMeta)
        }
        $texture.Save($output,[Drawing.Imaging.ImageFormat]::Png)
    } finally { $texture.Dispose() }
}
