<p align="center">
  <img src="Assets/LogoBig.png" alt="ClipForge" width="440">
</p>

<h1 align="center">Capture it. Shape it. Share it.</h1>

<p align="center">
  A Windows desktop tool for recording your screen, taking screenshots, and editing captures in one place.
</p>

<p align="center">
  <a href="#getting-started">Get started</a> ·
  <a href="#capture-and-edit">Capture and edit</a> ·
  <a href="#settings-and-storage">Settings and storage</a>
</p>

<p align="center">
  <img src="docs/screenshots/capture-bar.png" alt="ClipForge capture bar with recording and screenshot controls">
</p>

---

## What you can do

- **Capture the right area:** choose a display, a window, or a freeform or preset region.
- **Record or take a screenshot:** start from the compact capture bar and pause or stop recordings from the floating toolbar.
- **Refine your captures:** split a recording into segments, remove sections, and preview the result. Crop screenshots and draw shapes, lines, and arrows.
- **Keep work organized:** browse the local capture library and group recordings into projects.
- **Export for sharing:** save recordings as GIF or MP4, and screenshots as PNG, JPG, or BMP.

## Getting started

### Requirements

- Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- [FFmpeg](https://ffmpeg.org/download.html) for MP4 export. Make `ffmpeg.exe` available on your `PATH` or place it next to the application executable.

### Run from source

```powershell
git clone https://github.com/kasuken/clipforge.git
Set-Location clipforge
dotnet run --project .\ClipForge.csproj
```

The capture bar opens when the app starts. Use its library button to open the editor, or use the ClipForge notification-area icon for quick capture, library, and settings actions.

## Capture and edit

1. Choose **REC** or **SNAP** on the capture bar, then select a screen, window, or region.
2. Start the capture and choose the target. For a recording, use the floating toolbar to pause, resume, or stop.
3. In the editor, preview the capture. Cut and delete recording segments, or crop a screenshot and add annotations.
4. Choose an export format and a destination. To revisit saved captures, open the library and select a project.

> [!NOTE]
> MP4 export requires FFmpeg; GIF export does not.

## Settings and storage

Open **Settings** from the capture bar or notification-area menu to adjust the frame rate, default capture mode, cursor recording, countdown, region presets, frame-number display, and export quality options.

Settings are stored in `%LocalAppData%\ClipForge\settings.json`. The local capture library is stored under `%LocalAppData%\ClipForge\Recordings`. Captures may contain sensitive screen content; review them before sharing.

## Build

```powershell
dotnet build .\ClipForge.csproj --configuration Release
```

ClipForge is a .NET WPF application. `Views` contains the capture and settings windows, `ViewModels` coordinates the workflows, and `Services` handles capture, export, settings, and the local library.
