param([string]$Project = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class RyuPortraitDetail {
    public static void Sharpen(Bitmap image) {
        var data = image.LockBits(new Rectangle(0,0,image.Width,image.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try {
            byte[] src = new byte[data.Stride * image.Height];
            Marshal.Copy(data.Scan0,src,0,src.Length);
            byte[] dst = (byte[])src.Clone();
            for (int y=1; y<image.Height-1; y++)
                for (int x=1; x<image.Width-1; x++) {
                    int i = y*data.Stride + x*4;
                    if (Math.Min(src[i+3],Math.Min(Math.Min(src[i-1],src[i+7]),Math.Min(src[i-data.Stride+3],src[i+data.Stride+3]))) < 248) continue;
                    for (int c=0; c<3; c++) {
                        int k=i+c;
                        double blur=(src[k-4]+src[k+4]+src[k-data.Stride]+src[k+data.Stride])*0.25;
                        double adjust=Math.Max(-8,Math.Min(8,(src[k]-blur)*0.8));
                        dst[k]=(byte)Math.Round(Math.Max(0,Math.Min(255,src[k]+adjust)));
                    }
                }
            Marshal.Copy(dst,0,data.Scan0,dst.Length);
        } finally {image.UnlockBits(data);}
    }
}
"@
$source=Join-Path $Project 'Experiments/RyuSpriteReview/Home8.png'
$folder=Join-Path $Project 'Art/Characters/Ryu/Refined'
[void][IO.Directory]::CreateDirectory($folder)
$out=Join-Path $folder 'HomeSheet.png'
$meta=[IO.File]::ReadAllText("$source.meta")
$original=[Drawing.Bitmap]::new($source)
$sheet=[Drawing.Bitmap]::new($original.Width*2,$original.Height*2)
$graphics=[Drawing.Graphics]::FromImage($sheet)
try {
    foreach ($r in [regex]::Matches($meta,'name: Home\d+\s+rect:\s+serializedVersion: \d+\s+x: (\d+)\s+y: (\d+)\s+width: (\d+)\s+height: (\d+)')) {
        $v=$r.Groups
        $w=[int]$v[3].Value; $h=[int]$v[4].Value
        $x=[int]$v[1].Value; $y=$original.Height-[int]$v[2].Value-$h
        $tile=$original.Clone([Drawing.Rectangle]::new($x,$y,$w,$h),[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $large=[Drawing.Bitmap]::new($w*2,$h*2)
        $g=[Drawing.Graphics]::FromImage($large)
        try {
            $g.InterpolationMode='HighQualityBicubic'
            $g.PixelOffsetMode='Half'
            $g.DrawImage($tile,[Drawing.Rectangle]::new(0,0,$large.Width,$large.Height),0,0,$w,$h,[Drawing.GraphicsUnit]::Pixel)
            [RyuPortraitDetail]::Sharpen($large)
            $graphics.DrawImageUnscaled($large,$x*2,$y*2)
        } finally {$g.Dispose();$large.Dispose();$tile.Dispose()}
    }
    $sheet.Save($out,[Drawing.Imaging.ImageFormat]::Png)
} finally {$graphics.Dispose();$sheet.Dispose();$original.Dispose()}
$guid=if(Test-Path "$out.meta"){[regex]::Match([IO.File]::ReadAllText("$out.meta"),'(?m)^guid: (\w+)').Groups[1].Value}else{[guid]::NewGuid().ToString('N')}
$meta=[regex]::Replace($meta,'(?m)^guid: \w+',("guid: "+$guid))
$meta=[regex]::Replace($meta,'(?m)^(        (?:x|y|width|height): )(\d+)',{param($m) $m.Groups[1].Value+([int]$m.Groups[2].Value*2)})
[IO.File]::WriteAllText("$out.meta",$meta.Replace('maxTextureSize: 2048','maxTextureSize: 4096').Replace('spritePixelsToUnits: 100','spritePixelsToUnits: 200'))
