# Upscaled sprites (Enhanced look and feel)

`upscale_sprites.sh` turns the DAT's BMP sprites into upscaled PNGs that `Joey.App --enhanced` draws instead of
the originals. Every step is pinned or derived from the repository, and generated files are never versioned.
Run it from the repository root:

```sh
tools/upscale/upscale_sprites.sh                         # j/duel (default)
tools/upscale/upscale_sprites.sh j/duel/life/ j/title/   # DAT path prefixes
OUT=data GPU=0 tools/upscale/upscale_sprites.sh          # output directory, Vulkan device
dotnet run --project src/Joey.App -- ../passion/data.dat --enhanced
```

Requirements: .NET 10, ImageMagick 7 (`magick`), curl, unzip, a Vulkan driver (any GPU; Mesa's llvmpipe works
on the CPU, slowly).

### Windows

`upscale_sprites.ps1` does the same with the Windows build of the same Real-ESRGAN release (Windows PowerShell 5.1
or PowerShell 7; .NET 10 and ImageMagick 7 with `magick.exe` on PATH; any recent GPU driver provides Vulkan):

```powershell
powershell -ExecutionPolicy Bypass -File tools\upscale\upscale_sprites.ps1
powershell -ExecutionPolicy Bypass -File tools\upscale\upscale_sprites.ps1 -Prefix j/duel/field/fie_normal,j/duel/life/ -Gpu 0
dotnet run --project src\Joey.App -- ..\passion\data.dat --enhanced
```

The Windows build's hash is pinned on first use. While `ESRGAN_WINDOWS_SHA256` is empty in `pinned.env`, the
script downloads the zip, prints its SHA-256 and stops. Check it, record it in `pinned.env` (and commit it), then
run again; from then on every run verifies it.

## Pipeline

1. **Upscaler**: `pinned.env` fixes the Real-ESRGAN ncnn Vulkan release (BSD-3-Clause) and its SHA-256. It is
   downloaded once into `scratch/upscale-tools/` and checked on every run.
2. **Input**: `Joey.App --export-upscale-input=DIR --sprite-prefix=P` writes each sprite as prepared by the game
   itself (key colours, RGB565 compares), with transparent pixels filled from the nearest opaque colour. That stops
   the model from blending a key colour (green, black) into the edges. The script needs no transparency rules.
3. **Rules**: `sprites.conf` picks the model and final factor per sprite (first matching glob). The default is
   `realesrgan-x4plus-anime` at 2x.
4. **Upscale**: each model runs once at 4x. Factors 2 and 3 are Lanczos reductions of that output, which is
   cleaner than a native 2x model.
5. **Output**: `OUT/<DAT path>.png` (default `data/`, ignored by git) and `OUT/upscale-manifest.tsv`, with the
   model, factor and SHA-256 of every input and output.

## In the game

With `--enhanced`, a PNG at a BMP sprite's path in `data/` (or `--data-overlay=DIR`) replaces it:

- **Size**: the PNG must be a uniform whole multiple (2x or more, ±1 px) of the original; otherwise the original
  is used and a warning is printed.
- **Geometry**: the texture reports the original dimensions, so positions, atlas cells and vertices do not change;
  only the texel density does. The 800x600 scene is rendered up to 4x larger.
- **Transparency**: alpha comes from the native mask, bilinearly resampled, unless the PNG has its own alpha.
  Hit tests (e.g. the coin pick) keep the native mask.
- **Filtering**: mipmaps and trilinear filtering. Original sprites keep point filtering.
- **Not covered yet**: YGA sprites (packed animations), and textures composed at runtime from several images.

## Factor and memory

2x matches a 1080p or 1440p window; 4x only adds detail near 4K. With mipmaps, the duel's sprites (`j/duel`,
about 9 Mpx) take about 195 MB at 2x and 780 MB at 4x, so keep 4x for sprites that dominate the screen.

## Reproducibility

The same upscaler build and models with the same inputs give the same result on the same GPU and driver. Other
GPUs or drivers can change a few low bits (fp16 inference), so compare `upscale-manifest.tsv` against the same
machine. Changing `pinned.env` or `sprites.conf` changes the outputs: record it in the history of V49.
