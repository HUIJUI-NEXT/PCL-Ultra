param([Parameter(Mandatory=$true)][string]$Directory)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
foreach($surface in @('white','graphite')) {
    $canvas=[Drawing.Bitmap]::new(1560,650,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $canvas.SetResolution(96,96)
    $graphics=[Drawing.Graphics]::FromImage($canvas)
    $graphics.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceCopy
    try {
        $column=0
        foreach($font in @('native','noto','sarasa-ui')) {
            $source=[Drawing.Image]::FromFile((Join-Path $Directory ('font-'+$font+'-'+$surface+'.png')))
            try {
                if($source.Width -ne 520 -or $source.Height -ne 650){throw 'Unexpected WPF specimen dimensions; refusing rescale'}
                $graphics.DrawImageUnscaled($source,$column*520,0)
            } finally {$source.Dispose()}
            $column++
        }
        $canvas.Save((Join-Path $Directory ('font-comparison-'+$surface+'.png')),[Drawing.Imaging.ImageFormat]::Png)
    } finally {$graphics.Dispose();$canvas.Dispose()}
}
Write-Output 'Composed comparison PNGs from actual WPF specimens without rescaling.'
