param(
    [string]$FramesDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) "demo\frames"),
    [string]$OutputPath = (Join-Path (Split-Path -Parent $PSScriptRoot) "docs\demo.gif")
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $OutputPath) | Out-Null

$sequence = @(
    @{ Name = "waiting.jpg"; Copies = 8; Crop = [Drawing.Rectangle]::new(0, 0, 1536, 920) },
    @{ Name = "completed.jpg"; Copies = 12; Crop = [Drawing.Rectangle]::new(0, 0, 1536, 920) },
    @{ Name = "settings.jpg"; Copies = 8; Crop = [Drawing.Rectangle]::new(0, 0, 1536, 920) },
    @{ Name = "completed.jpg"; Copies = 8; Crop = [Drawing.Rectangle]::new(0, 0, 1536, 920) }
)

$frames = [Collections.Generic.List[Drawing.Bitmap]]::new()
foreach ($item in $sequence) {
    $sourcePath = Join-Path $FramesDirectory $item.Name
    $source = [Drawing.Bitmap]::FromFile($sourcePath)
    try {
        $crop = $item.Crop
        $cropped = [Drawing.Bitmap]::new($crop.Width, $crop.Height)
        try {
            $graphics = [Drawing.Graphics]::FromImage($cropped)
            try {
                $graphics.Clear([Drawing.Color]::FromArgb(255, 17, 17, 19))
                $graphics.DrawImage($source, [Drawing.Rectangle]::new(0, 0, $crop.Width, $crop.Height), $crop, [Drawing.GraphicsUnit]::Pixel)
            }
            finally { $graphics.Dispose() }

            $frame = [Drawing.Bitmap]::new(960, 575, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
            try {
                $frameGraphics = [Drawing.Graphics]::FromImage($frame)
                try {
                    $frameGraphics.Clear([Drawing.Color]::FromArgb(255, 17, 17, 19))
                    $scale = [Math]::Min(960.0 / $cropped.Width, 575.0 / $cropped.Height)
                    $width = [int]($cropped.Width * $scale)
                    $height = [int]($cropped.Height * $scale)
                    $left = [int]((960 - $width) / 2)
                    $top = [int]((575 - $height) / 2)
                    $frameGraphics.DrawImage($cropped, [Drawing.Rectangle]::new($left, $top, $width, $height))
                }
                finally { $frameGraphics.Dispose() }
                for ($i = 0; $i -lt $item.Copies; $i++) { $frames.Add([Drawing.Bitmap]$frame.Clone()) }
            }
            finally { $frame.Dispose() }
        }
        finally { $cropped.Dispose() }
    }
    finally { $source.Dispose() }
}

$gifCodec = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq "image/gif"
$parameters = [Drawing.Imaging.EncoderParameters]::new(1)
$parameters.Param[0] = [Drawing.Imaging.EncoderParameter]::new([Drawing.Imaging.Encoder]::SaveFlag, [long][Drawing.Imaging.EncoderValue]::MultiFrame)
$first = $frames[0]
$first.Save($OutputPath, $gifCodec, $parameters)
$parameters.Param[0] = [Drawing.Imaging.EncoderParameter]::new([Drawing.Imaging.Encoder]::SaveFlag, [long][Drawing.Imaging.EncoderValue]::FrameDimensionTime)
for ($i = 1; $i -lt $frames.Count; $i++) { $first.SaveAdd($frames[$i], $parameters) }
$parameters.Param[0] = [Drawing.Imaging.EncoderParameter]::new([Drawing.Imaging.Encoder]::SaveFlag, [long][Drawing.Imaging.EncoderValue]::Flush)
$first.SaveAdd($parameters)
foreach ($frame in $frames) { $frame.Dispose() }
$parameters.Dispose()
$first.Dispose()
Write-Host "Created $OutputPath"
