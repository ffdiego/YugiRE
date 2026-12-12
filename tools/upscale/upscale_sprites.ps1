<#
.SYNOPSIS
    Reproducible sprite upscaling for the Enhanced look and feel (V49), Windows version of upscale_sprites.sh.
.DESCRIPTION
    Same pipeline, configuration (pinned.env, sprites.conf) and output layout as upscale_sprites.sh; see README.md.
    Run from the repository root:
        powershell -ExecutionPolicy Bypass -File tools\upscale\upscale_sprites.ps1
        powershell -ExecutionPolicy Bypass -File tools\upscale\upscale_sprites.ps1 -Prefix j/duel/life/,j/title/ -Gpu 0
    Requires .NET 10, ImageMagick 7 (magick.exe on PATH) and a Vulkan driver (any recent GPU driver).
.PARAMETER Prefix
    DAT path prefixes to process (default j/duel).
.PARAMETER Dat
    data.dat (default ..\passion\data.dat).
.PARAMETER Out
    Output directory (default data, ignored by git).
.PARAMETER Work
    Working directory (default scratch\upscale).
.PARAMETER Gpu
    Real-ESRGAN -g device id (default: the tool's choice).
#>
param(
    [string[]]$Prefix = @('j/duel'),
    [string]$Dat,
    [string]$Out,
    [string]$Work,
    [string]$Gpu
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # Invoke-WebRequest is very slow with a progress bar on Windows PowerShell.
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$here = $PSScriptRoot
$root = (Resolve-Path (Join-Path $here '..\..')).Path
if (-not $Dat) { $Dat = Join-Path $root '..\passion\data.dat' }
if (-not $Out) { $Out = Join-Path $root 'data' }
if (-not $Work) { $Work = Join-Path $root 'scratch\upscale' }
$Dat = (Resolve-Path $Dat).Path
$Out = [IO.Path]::GetFullPath($Out)
$Work = [IO.Path]::GetFullPath($Work)
$tools = Join-Path $root 'scratch\upscale-tools'
foreach ($command in 'dotnet', 'magick') {
    if (-not (Get-Command $command -ErrorAction SilentlyContinue)) { throw "missing $command on PATH" }
}

function Invoke-Native([string]$exe, [string[]]$arguments) {
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "$exe failed with exit code $LASTEXITCODE" }
}

function Get-Sha256([string]$path) { (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToLowerInvariant() }

function Write-Lines([string]$path, [string[]]$lines) {
    # LF and UTF-8 without BOM, as upscale_sprites.sh writes them.
    [IO.File]::WriteAllText($path, (($lines -join "`n") + "`n"), (New-Object Text.UTF8Encoding($false)))
}

# 1. The pinned upscaler, verified by checksum (recorded in pinned.env on first use).
$pinned = @{}
foreach ($line in Get-Content (Join-Path $here 'pinned.env')) {
    if ($line -match '^\s*([A-Z0-9_]+)="(.*)"\s*$') { $pinned[$Matches[1]] = $Matches[2] }
}
$url = $pinned['ESRGAN_WINDOWS_URL']
$expected = $pinned['ESRGAN_WINDOWS_SHA256']
if (-not $url) { throw 'ESRGAN_WINDOWS_URL missing in pinned.env' }
New-Item -ItemType Directory -Force $tools | Out-Null
$zip = Join-Path $tools ([IO.Path]::GetFileName($url))
if (-not (Test-Path -LiteralPath $zip)) {
    Invoke-WebRequest -Uri $url -OutFile "$zip.part" -UseBasicParsing
    Move-Item -LiteralPath "$zip.part" -Destination $zip
}
$actual = Get-Sha256 $zip
if (-not $expected) {
    Write-Host "[upscale] Downloaded $([IO.Path]::GetFileName($zip)), SHA-256:"
    Write-Host "  $actual"
    Write-Host "[upscale] Check it against the release, record it in tools\upscale\pinned.env as"
    Write-Host "  ESRGAN_WINDOWS_SHA256=`"$actual`""
    Write-Host '[upscale] and run again. Nothing was upscaled.'
    exit 2
}
if ($actual -ne $expected.ToLowerInvariant()) { throw "SHA-256 mismatch for ${zip}: $actual, expected $expected" }
$bin = Join-Path $tools ('realesrgan-win-' + $expected.Substring(0, 12))
$exe = Get-ChildItem -LiteralPath $bin -Recurse -Filter 'realesrgan-ncnn-vulkan.exe' -ErrorAction SilentlyContinue |
    Select-Object -First 1
if (-not $exe) {
    if (Test-Path -LiteralPath $bin) { Remove-Item -LiteralPath $bin -Recurse -Force }
    Expand-Archive -LiteralPath $zip -DestinationPath $bin
    $exe = Get-ChildItem -LiteralPath $bin -Recurse -Filter 'realesrgan-ncnn-vulkan.exe' | Select-Object -First 1
}
if (-not $exe) { throw "realesrgan-ncnn-vulkan.exe not found in $zip" }
$models = Join-Path $exe.DirectoryName 'models'

# 2. Inputs: the game's prepared sprites, transparent pixels bled from their neighbours (opaque PNGs).
if (Test-Path -LiteralPath $Work) { Remove-Item -LiteralPath $Work -Recurse -Force }
$native = Join-Path $Work 'native'
New-Item -ItemType Directory -Force $native | Out-Null
Invoke-Native 'dotnet' @('build', (Join-Path $root 'src\Joey.App'), '-c', 'Release', '-nologo', '-v', 'q')
$app = Join-Path $root 'src\Joey.App\bin\Release\net10.0\Joey.App.dll'
foreach ($p in $Prefix) {
    $output = & dotnet $app $Dat "--export-upscale-input=$native" "--sprite-prefix=$p"
    if ($LASTEXITCODE -ne 0) { $output | Write-Host; throw "sprite export failed for $p" }
    $output | Where-Object { $_ -like '`[upscale`]*' } | Write-Host
}

# 3. Rule per sprite (sprites.conf: first matching glob wins), grouped by model.
$rules = foreach ($line in Get-Content (Join-Path $here 'sprites.conf')) {
    $fields = -split $line
    if ($fields.Count -lt 3 -or $fields[0].StartsWith('#')) { continue }
    [pscustomobject]@{ Pattern = $fields[0]; Model = $fields[1]; Factor = $fields[2] }
}
$plan = New-Object System.Collections.Generic.List[object]
[string[]]$files = @(Get-ChildItem -LiteralPath $native -Recurse -Filter '*.png' |
    ForEach-Object { $_.FullName.Substring($native.Length + 1).Replace('\', '/') })
[Array]::Sort($files, [StringComparer]::Ordinal)   # same order as LC_ALL=C sort
foreach ($rel in $files) {
    # -clike: case-sensitive, as a bash glob.
    $rule = $rules | Where-Object { $rel -clike $_.Pattern } | Select-Object -First 1
    $model = if ($rule) { $rule.Model } else { 'realesrgan-x4plus-anime' }
    $factor = if ($rule) { $rule.Factor } else { '2' }
    if ($model -eq 'skip') { continue }
    if ($factor -notin '2', '3', '4') { throw "bad factor $factor for $rel" }
    $flat = $rel.Replace('/', '__')
    $inDir = Join-Path $Work "in\$model"
    New-Item -ItemType Directory -Force $inDir | Out-Null
    Copy-Item -LiteralPath (Join-Path $native $rel) -Destination (Join-Path $inDir $flat)
    $plan.Add([pscustomobject]@{ Rel = $rel; Model = $model; Factor = [int]$factor; Flat = $flat })
}
Write-Lines (Join-Path $Work 'plan.tsv') @($plan | ForEach-Object { "$($_.Rel)`t$($_.Model)`t$($_.Factor)`t$($_.Flat)" })

# 4. Upscale 4x once per model.
foreach ($group in $plan | Group-Object Model) {
    $model = $group.Name
    $x4 = Join-Path $Work "x4\$model"
    New-Item -ItemType Directory -Force $x4 | Out-Null
    Write-Host "[upscale] ${model}: $($group.Count) sprite(s)"
    $arguments = @('-i', (Join-Path $Work "in\$model"), '-o', $x4, '-n', $model, '-s', '4', '-f', 'png', '-m', $models)
    if ($Gpu) { $arguments += @('-g', $Gpu) }
    # The upscaler reports progress on stderr; Windows PowerShell 5.1 turns redirected stderr into errors,
    # so do not stop on them here and rely on the exit code.
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    & $exe.FullName @arguments > (Join-Path $Work "x4\$model.log") 2>&1
    $code = $LASTEXITCODE
    $ErrorActionPreference = $previous
    if ($code -ne 0) { throw "upscaler failed for $model; see $Work\x4\$model.log" }
}

# 5. Final factor at the exact multiple of the original size, into Out at the DAT path (.png).
New-Item -ItemType Directory -Force $Out | Out-Null
$magickVersion = (& magick -version | Select-Object -First 1)
$manifest = @(
    "# tools/upscale/upscale_sprites.ps1; upscaler sha256 $expected; $magickVersion",
    "# path`tmodel`tfactor`tinput-sha256`toutput-sha256"
)
foreach ($item in $plan) {
    $source = Join-Path $native $item.Rel
    $size = (& magick identify -format '%w %h' $source) -split ' '
    $width = [int]$size[0] * $item.Factor
    $height = [int]$size[1] * $item.Factor
    $dest = Join-Path $Out $item.Rel.Replace('/', '\')
    New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
    Invoke-Native 'magick' @((Join-Path $Work "x4\$($item.Model)\$($item.Flat)"), '-filter', 'Lanczos',
        '-resize', "${width}x${height}!", '-strip', '-define', 'png:exclude-chunks=date,time', $dest)
    $manifest += "$($item.Rel)`t$($item.Model)`t$($item.Factor)`t$(Get-Sha256 $source)`t$(Get-Sha256 $dest)"
}
Write-Lines (Join-Path $Out 'upscale-manifest.tsv') $manifest
Write-Host "[upscale] $($plan.Count) sprite(s) -> $Out (manifest: $(Join-Path $Out 'upscale-manifest.tsv'))"
