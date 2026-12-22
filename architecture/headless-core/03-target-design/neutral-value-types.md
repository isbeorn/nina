---
title: Which neutral types replace WPF and GDI+ value types
tags:
  - target-design
  - types
  - contracts
area: target-design
status: active
contentType: Reference
---

# Which neutral types replace WPF and GDI+ value types

Headless code uses 6 kinds of value from WPF and GDI+: colors, 2D points and vectors, 3D vectors, images, icon geometry and integer rectangles. Each gets one neutral replacement, and the Windows layer gets conversion helpers. Type names in this note are proposed.

## Replacement per kind

One row per kind, with the places that use it today from [persisted-and-public-wpf-types](../01-current-state/persisted-and-public-wpf-types.md):

| Today | Used by | Replacement in version 4 |
| --- | --- | --- |
| `System.Windows.Media.Color` | `ColorSchema`, guider chart colors, plugin colors, `MoonInfo` | A 4-byte ARGB struct in `NINA.Core` |
| `System.Windows.Point`, `Vector` | Projection results, viewport, world coordinate system | A double-precision point and vector in `NINA.Core` |
| `Media3D.Vector3D` | `AstroUtil.Polar3DToCartesian` | A double-precision 3D vector in `NINA.Astrometry` |
| `BitmapSource`, `ImageSource` | Sky objects, sky survey, plate solve thumbnails, guider images, MGEN display | The image buffer type of `NINA.PixelCore` |
| `GeometryGroup` | Entity and panel icons | Neutral path data, see "Icons" below |
| `SolidColorBrush` | `Expression.InfoButtonColor` | A state enum; the view chooses the brush |
| `System.Drawing.Size`, `Point`, `Rectangle` | ASI, SBIG and ToupTek-family wrappers | The integer size and rectangle types of `NINA.PixelCore`, or plain integers |
| `System.Drawing.Bitmap`, `Color` | MGEN display and LED state | The pixel core image buffer and the ARGB struct |

## Rules for the new types

Four rules keep the types small:

- **Data only**: a neutral type holds values and arithmetic; it knows no brush, no dependency property and no freezing
- **Precision preserved**: points stay double-precision, because projection math depends on it; `System.Numerics` vectors are single-precision and are not used for astrometry
- **One type per meaning**: a pixel rectangle is the pixel core's type everywhere; `NINA.Core` does not define a second one
- **Stable stored form**: a neutral type that is persisted defines its stored form explicitly, independent of field layout

## Images outside the image pipeline

Four areas hold small images that are not camera frames. They follow the image pipeline's rule that headless code holds pixel buffers and the Windows layer creates bitmaps:

- **Sky object previews**: `IDeepSkyObject.Image` and its factory return a buffer or the encoded bytes
- **Sky survey tiles**: the download and cache logic returns encoded bytes or a buffer; drawing stays in the Windows layer
- **Plate solve thumbnails**: `PlateSolveProgress.Thumbnail` holds a buffer
- **Guider displays**: `PHD2Guider.Image` and `MGENGuider.Display` hold a buffer

Downloaded images and TIFF files arrive as JPEG, PNG, GIF or 16-bit TIFF. By decision HD31, headless code handles decoding, encoding, resizing and mosaic compositing with `Magick.NET-Q16` (Apache 2.0, actively maintained, shipping native `x64` and `arm64` NuGet assets for Windows, Linux and macOS). On-screen star annotations stay UI viewport overlays (image pipeline milestone `M5`), with `Magick.NET` available only if a headless export or plugin explicitly requests pixel-rasterized annotations.

## Icons

Icons on sequence entities and dockable panels are neutral vector path data (decision HD15 in [headless-decision-log](../02-decisions/headless-decision-log.md)). The type holds what a drawing layer needs and nothing from a UI framework:

- **Paths**: one or more path strings in the SVG path syntax, which WPF and other toolkits parse
- **Fill rule and view box**: stated per icon, so that every UI scales it the same way
- **No color**: the UI applies the theme color, as today

The 172 geometry resources of the application, 169 of them in `NINA.WPF.Base/Resources/StaticResources/SVGDictionary.xaml`, are converted to this form once and stored in a headless assembly. A headless icon catalog returns the data for a key. A plugin registers its icons as data when it loads.

Whether every existing geometry converts without loss is not verified; a geometry with transforms or combined shapes needs flattening first. The exact shape of the type is listed in [headless-open-questions](../05-open-items/headless-open-questions.md).

## Conversion helpers in the Windows layer

Views bind to WPF types, so the Windows layer converts at the edge:

- **Colors**: a value converter between the ARGB struct and a WPF brush or color
- **Points**: extension methods to and from `System.Windows.Point` for drawing code
- **Images**: the buffer-to-`BitmapSource` helper that the image pipeline vault defines for plugin views
- **Icons**: a converter from path data to geometry

The helpers live in `NINA.Core.WPF` and `NINA.WPF.Base`. Headless code never calls them.

## Stored values

Colors are the only kind that is stored in user files today. Version 4 stores the ARGB struct in its own form, and the migration reads the 3.x element and writes the new one, see [user-data-migration](user-data-migration.md).
