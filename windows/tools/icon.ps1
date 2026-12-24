Add-Type -AssemblyName System.Drawing
$images=foreach($size in 16,24,32,48,64,128,256){
 $bmp=[Drawing.Bitmap]::new($size,$size)
 $g=[Drawing.Graphics]::FromImage($bmp)
 $g.SmoothingMode='AntiAlias';$g.ScaleTransform(($size/128),($size/128))
 $p=[Drawing.Drawing2D.GraphicsPath]::new()
 $p.AddArc(2,2,54,54,180,90);$p.AddArc(72,2,54,54,270,90);$p.AddArc(72,72,54,54,0,90);$p.AddArc(2,72,54,54,90,90);$p.CloseFigure()
 $bg=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,0),[Drawing.Point]::new(94,124),[Drawing.Color]::FromArgb(67,139,255),[Drawing.Color]::FromArgb(31,66,202))
 $g.FillPath($bg,$p)
 $pen=[Drawing.Pen]::new([Drawing.Color]::White,10);$pen.StartCap='Round';$pen.EndCap='Round'
 $g.DrawArc($pen,21,21,86,86,-47,290)
 $g.FillPolygon([Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(126,255,221)),[Drawing.Point[]]@([Drawing.Point]::new(75,14),[Drawing.Point]::new(40,72),[Drawing.Point]::new(61,72),[Drawing.Point]::new(53,99),[Drawing.Point]::new(90,55),[Drawing.Point]::new(69,55)))
 $stream=[IO.MemoryStream]::new();$bmp.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
 [pscustomobject]@{Size=$size;Data=$stream.ToArray()}
 $stream.Dispose();$g.Dispose();$bmp.Dispose();$p.Dispose();$bg.Dispose();$pen.Dispose()
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PWD 'work\logo.ico')))
$writer.Write([int16]0);$writer.Write([int16]1);$writer.Write([int16]$images.Count)
$offset=6+16*$images.Count
foreach($img in $images){
 $writer.Write([byte]($img.Size%256));$writer.Write([byte]($img.Size%256));$writer.Write([int16]0)
 $writer.Write([int16]1);$writer.Write([int16]32);$writer.Write([int]$img.Data.Length);$writer.Write([int]$offset);$offset+=$img.Data.Length
}
foreach($img in $images){$writer.Write([byte[]]$img.Data)}
$writer.Close()
