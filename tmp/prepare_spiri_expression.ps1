param(
    [Parameter(Mandatory = $true)][string]$Source156,
    [Parameter(Mandatory = $true)][string]$Draft1254,
    [Parameter(Mandatory = $true)][string]$Output156,
    [Parameter(Mandatory = $true)][string]$Output1248
)

Add-Type -AssemblyName System.Drawing

function Get-NearestPaletteColor {
    param(
        [System.Drawing.Color]$Color,
        [System.Collections.Generic.List[System.Drawing.Color]]$Palette
    )

    $best = $Palette[0]
    $bestDistance = [double]::PositiveInfinity
    foreach ($candidate in $Palette) {
        $dr = $Color.R - $candidate.R
        $dg = $Color.G - $candidate.G
        $db = $Color.B - $candidate.B
        $distance = ($dr * $dr) + ($dg * $dg) + ($db * $db)
        if ($distance -lt $bestDistance) {
            $bestDistance = $distance
            $best = $candidate
        }
    }
    return $best
}

$source = [System.Drawing.Bitmap]::FromFile($Source156)
$draft = [System.Drawing.Bitmap]::FromFile($Draft1254)
$result = New-Object System.Drawing.Bitmap 156, 156, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)

$palette = New-Object 'System.Collections.Generic.List[System.Drawing.Color]'
$seen = @{}
for ($y = 0; $y -lt 156; $y++) {
    for ($x = 0; $x -lt 156; $x++) {
        $pixel = $source.GetPixel($x, $y)
        if ($pixel.A -ge 128) {
            $key = '{0:X2}{1:X2}{2:X2}' -f $pixel.R, $pixel.G, $pixel.B
            if (-not $seen.ContainsKey($key)) {
                $seen[$key] = $true
                $palette.Add([System.Drawing.Color]::FromArgb(255, $pixel.R, $pixel.G, $pixel.B))
            }
        }
    }
}

for ($y = 0; $y -lt 156; $y++) {
    for ($x = 0; $x -lt 156; $x++) {
        $sourcePixel = $source.GetPixel($x, $y)
        $finalPixel = $sourcePixel

        # The generated draft supplies only the eye/mouth expression. Everything
        # outside this face rectangle remains byte-for-byte source-derived.
        if ($x -ge 58 -and $x -le 94 -and $y -ge 56 -and $y -le 80 -and $sourcePixel.A -ge 128) {
            $draftX = [Math]::Min($draft.Width - 1, [int][Math]::Floor(($x + 0.5) * $draft.Width / 156))
            $draftY = [Math]::Min($draft.Height - 1, [int][Math]::Floor(($y + 0.5) * $draft.Height / 156))
            $draftPixel = $draft.GetPixel($draftX, $draftY)
            $nearest = Get-NearestPaletteColor -Color $draftPixel -Palette $palette
            $finalPixel = [System.Drawing.Color]::FromArgb($sourcePixel.A, $nearest.R, $nearest.G, $nearest.B)
        }

        $result.SetPixel($x, $y, $finalPixel)
    }
}

$out156Directory = Split-Path -Parent $Output156
$out1248Directory = Split-Path -Parent $Output1248
New-Item -ItemType Directory -Force -Path $out156Directory | Out-Null
New-Item -ItemType Directory -Force -Path $out1248Directory | Out-Null
$result.Save($Output156, [System.Drawing.Imaging.ImageFormat]::Png)

$large = New-Object System.Drawing.Bitmap 1248, 1248, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$graphics = [System.Drawing.Graphics]::FromImage($large)
$graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
$graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
$graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
$graphics.DrawImage($result, (New-Object System.Drawing.Rectangle 0, 0, 1248, 1248), 0, 0, 156, 156, [System.Drawing.GraphicsUnit]::Pixel)
$graphics.Dispose()
$large.Save($Output1248, [System.Drawing.Imaging.ImageFormat]::Png)

$large.Dispose()
$result.Dispose()
$draft.Dispose()
$source.Dispose()
