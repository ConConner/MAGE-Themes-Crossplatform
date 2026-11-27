# Port status

Each work package maintains its own section. Use `TODO-PORT` items for anything missing.

## WP-Drawing

**Status: complete.** `src/Mage.Drawing` is fully implemented (no `NotImplementedException` left), 123 tests in
`tests/Mage.Drawing.Tests` pass (`dotnet test tests/Mage.Drawing.Tests`; perf checks can be selected / excluded with
`--filter "Category=Perf"`). `dotnet build src/Mage.Drawing -warnaserror` is clean.

Implemented
* `Bitmap`: all 7 formats in native GDI+ byte layout (stride = ((w*bpp+31)/32)*4). Pixels live in an ordinary managed
  `byte[]` (cheap for the many short-lived 8x8 tile bitmaps MAGE creates); it is pinned with a `GCHandle` only while a
  `LockBits` is active or a Graphics operation runs. `LockBits` with the native format hands out a pointer into the
  buffer (4bpp at an odd x falls back to a temp buffer), other formats use a temp buffer converted back on `UnlockBits`
  (not for `ReadOnly`). Conversions: everything -> everything non-indexed, indexed -> 32/24/16bpp through the palette,
  indexed -> same indexed format copies raw indices, anything else -> indexed throws `NotSupportedException`.
  `GetPixel/SetPixel/GetIndex/SetIndex/Palette` (copy semantics), `Clone`, `Clone(rect, fmt)`, `RotateFlip` (all 8
  variants, in place, swaps Width/Height), `MakeTransparent`, `Version`, `Dispose`.
* `CopyToBgra32` (span + pointer), `ToBgra32`, `FromBgra32`: one tight pointer loop per source format
  (5-bit expansion is the branch-free bit trick `x | ((x >> 5) & 0x070707)` which equals `(c<<3)|(c>>2)` and the 32 entry
  table; indexed formats look up a palette held as uint BGRA); images >= 1M pixels are exported with `Parallel.For`.
* `Image.FromFile/FromStream/Bitmap(string|Stream)/Bitmap.Decode` via StbImageSharp (PNG/BMP/GIF first frame/JPG/TGA ->
  Format32bppArgb); invalid data throws `ArgumentException`. `Save`: PNG and BMP (StbImageWriteSharp), JPEG (quality 90,
  bonus), GIF via our own `GifEncoder` (below). Unknown `ImageFormat` -> `NotSupportedException`.
* `GifEncoder`: GIF89a single frame, **byte layout identical to GDI+** so `mage/Utility/GifWriter.cs` works unchanged
  (`'GIF89a'`, LSD packed byte `0xF7` at offset 10, always a 256 entry global table at 13..780, always a graphic control
  extension at 781..788 (transparent flag + index), image descriptor at 789, LZW min code size 8, no local table,
  trailer `0x3B`). <=256 distinct colours are stored exactly (255 + transparent index 0 when the image has alpha < 128
  pixels), more are median-cut quantised from a 5-bit-per-channel histogram. LZW is the classic GIFCOMPR variable
  width/clear-code encoder. Verified by decoding with StbImageSharp and by a test that re-implements GifWriter's splice.
* `Graphics`: software rasteriser for every member of the contract, all non-indexed targets (indexed -> `InvalidOperationException`
  from `FromImage`). Details: `FillRectangle` x..x+w-1; `DrawRectangle` outlines (w+1)x(h+1), n-px pens use offsets
  -(n/2)..+((n-1)/2) without double blending of corner pixels; dashes follow the outline clockwise from the top-left;
  `DrawLine` is Bresenham with inclusive end points (wide pens: square brush, each pixel blended once);
  ellipse (pixel-centre test, outline = outer minus inner ellipse) and even-odd scanline polygon fill;
  `DrawImage` with nearest-neighbour scaling, mirroring for negative sizes, sub-rectangles, clipping and blending.
  Fast paths: same-format 16/24/32bpp row `memcpy` (SourceCopy, or source without alpha), Argb1555 -> 16bpp masked copy
  (only pixels with the alpha bit), Rgb555 <-> Argb1555 bit tricks; everything else converts rows through 0xAARRGGBB with
  per-destination-format generic (struct-specialised) loops. 4096 `DrawImage` calls of 16x16 Rgb555 tiles onto a
  1024x1024 Rgb555 bitmap take ~5-15 ms in Release.
  `Graphics` bumps `Bitmap.Version` once per public operation. `TranslateTransform`, `SetClip`, `Clear` (respects clip).

Deviations from GDI+ / things to know
* **DashOffset** semantics follow GDI+ (distance to the start of the pattern, i.e. pattern position = pixel index - offset).
  Ellipses ignore dash patterns.
* `TranslateTransform` is rounded to integers when applied; `SetClip` takes the rectangle in world coordinates **at the
  time of the call** (translation is applied once, then stored in device coordinates). Only one rectangular clip.
* Float overloads round to the nearest pixel (fills use pixel-centre coverage); no sub-pixel/anti-aliased output.
* `DrawImage`: only `GraphicsUnit.Pixel` (others throw `NotSupportedException`); `Graphics.DrawImage(bitmap, ...)` onto
  the same bitmap copies the source first. A destination `SourceCopy` with 16/32bpp alpha copies all source pixels.
* `MakeTransparent` converts the bitmap **in place** to Format32bppArgb (GDI+ does this by swapping the native image);
  pixels whose RGB equals the key (alpha ignored) become (0,0,0,0).
* `Bitmap` reads after `Dispose` throw `ObjectDisposedException` (GDI+: `ArgumentException`).
* Alpha blending rounds to nearest (+-1 compared to GDI+), straight alpha everywhere (GDI+ also premultiplies internally).
* Decoding always yields Format32bppArgb (GDI+ would give 8bppIndexed for palette PNG/GIF); `Save` of a 24/32bppRgb/555
  bitmap writes RGB-only PNG, of Argb formats RGBA.
* `BitmapData` got internal bookkeeping fields (still the contract's public surface).

Contract issues found (not changed)
* `Pen.DashStyle` and `Pen.DashPattern` are independent properties (setting `DashStyle` after `DashPattern` just switches the
  preset on); fine for MAGE, differs slightly from GDI+ where presets overwrite the pattern.
* `ColorPalette.Entries` is a fixed-size array: assigning a palette with another length than the bitmap's only copies
  the overlapping entries.
* `ColorPalette` has no indexer, so ported code must keep using `.Entries[i]`.

TODO-PORT: none for this package.

## WP-Core

## WP-UIFoundation

## WP-Main

## WP-Editors-Graphics

## WP-Editors-Sprites

## WP-Editors-Misc

## WP-Tools

## WP-Options
