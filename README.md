# Lensa

Lensa is a lightweight Windows system tray app for drawing over your screen, inspecting pixels, grabbing text with OCR, and saving annotated screenshots.

It runs on .NET 10 with zero third-party NuGet dependencies, using WPF for the overlay, Windows Forms for tray integration and monitor bounds, Win32 APIs for global hotkeys and click-through windows, and WinRT for local OCR.

## Features

- **Per-monitor transparent overlay.** Opens on whichever monitor holds your mouse cursor and handles per-monitor DPI scaling.
- **Drawing and annotation.** Freehand pen with quadratic Bezier smoothing, translucent highlighter, line, arrow, rectangle, ellipse, inline text, auto-incrementing numbered step badges, and a hit-tested eraser.
- **Automatic shape snapping.** Rough freehand pen strokes snap to clean straight lines, rectangles, ellipses, circles, or triangles via geometric fitting and Ramer-Douglas-Peucker simplification.
- **Move and edit.** Drag any placed annotation, resize shapes with corner or endpoint handles, re-edit committed text in place, and change the color or stroke thickness of a selected shape live. Full undo and redo history tracks every add, remove, and move.
- **Screen inspection.** Includes a DPI-aware pixel ruler, an eyedropper that copies the sampled hex color and sets it as the active stroke color, and a 33x33 pixel magnifier loupe with a live hex readout.
- **Capture and local OCR.** Capture the full active monitor or drag a custom region to copy the image to the clipboard and save a PNG to `Pictures\Lensa`. Drag an OCR box over any area on screen to extract text locally with Windows `OcrEngine` and copy it to the clipboard.
- **Click-through mode.** Leave annotations pinned on screen while interacting with windows underneath.
- **System tray integration.** Enforces a single running instance, provides a dark context menu, and includes a Start with Windows toggle backed by `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Keyboard shortcuts

### Global hotkeys

| Shortcut | Action |
| --- | --- |
| `Alt+Shift+D` | Open overlay on the active monitor, or capture and close when open |
| `Shift+Esc` | Discard annotations and close the overlay |
| `Alt+Shift+P` | Toggle click-through mode while the overlay is open |

### Overlay tools and controls

| Shortcut | Action |
| --- | --- |
| `V` | Move annotations |
| `T` or double-click | Edit text or resize and restyle shapes |
| `1` | Pen with automatic shape snapping |
| `2` | Highlighter |
| `3` | Line |
| `4` | Arrow |
| `5` | Rectangle |
| `6` | Circle or ellipse |
| `7` | Inline text |
| `8` | Region capture |
| `9` | Numbered step badge |
| `E` | Eraser |
| `M` | Pixel ruler |
| `I` | Eyedropper |
| `O` | OCR text copy |
| `[` / `]` or scroll wheel | Decrease or increase stroke thickness, 1 to 24 px |
| Hold `Shift` | Snap lines, arrows, and rulers to 45 degrees, or lock boxes to squares and circles |
| Hold `Alt` | Show magnifier loupe |
| `Ctrl+Z` | Undo |
| `Ctrl+Y` or `Ctrl+Shift+Z` | Redo |
| `Delete` | Clear all annotations on the canvas |

## Requirements and build

- Windows 10 version 2004, build 19041, or later
- .NET 10 SDK

Clone the repository and run or publish with the .NET CLI:

```powershell
git clone https://github.com/geobasinas/lensa.git
cd lensa
dotnet run
```

Build a release binary:

```powershell
dotnet publish -c Release
```

Screenshots are copied to the clipboard and saved as `Lensa_YYYYMMDD_HHmmss.png` in `%USERPROFILE%\Pictures\Lensa`.

## Project layout

- `App.xaml` / `App.xaml.cs`: single-instance lifecycle, global hotkeys, and tray icon wiring
- `OverlayWindow.xaml` and `OverlayWindow.*.cs`: transparent overlay window, floating toolbar, drawing, inline text, selection and resize handles, and screen inspection tools
- `DrawingEngine.cs`: Bezier smoothing, arrow geometry, and shape builders
- `ShapeRecognizer.cs`: freehand recognition for lines, rectangles, ellipses, circles, and triangles
- `ScreenCaptureService.cs`: monitor and region PNG capture plus clipboard copy
- `ScreenInspectorService.cs`: single-pixel sampling and magnifier loupe capture
- `OcrService.cs`: Windows WinRT OCR over a captured screen region
- `TrayUi.cs`: supersampled tray icon renderer and dark WinForms context menu
- `StartupManager.cs`: Windows startup registry toggle
- `ClipboardHelper.cs`: retry-backed WPF clipboard helper
- `NativeMethods.cs`: Win32 P/Invoke declarations
