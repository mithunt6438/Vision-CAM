# Vision CAM

[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/)
[![Platform: Windows 10/11](https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D6)](#requirements)

**Vision CAM** (solely built, owned, and published by **MITHUN6438**) turns your built-in laptop webcam, external USB camera, or **pre-recorded looping video** into a virtual camera (**DirectShow Softcam**) for Google Meet, Microsoft Teams, Zoom, Discord, and OBS—complete with GPU-accelerated AI background replacement and **17 teleport animations**.

---

## Key Features

- **Pre-Recorded Video Mode (`P`):** One-click toggle between your live camera and any looping `.mp4`, `.mov`, `.avi`, `.mkv`, or `.webm` video file (supports Unicode/OneDrive paths via automatic short-path resolution).
- **Local Webcams:** Use built-in laptop cameras or external USB webcams alongside rotate (`90°` left/right) and mirror controls.
- **Virtual Camera Output (`1280×720 @ 30 fps`):** Exposes **DirectShow Softcam** directly to video-calling and streaming apps.
- **AI Background Replacement:** Real-time person segmentation powered by **ONNX Runtime + DirectML (GPU)** or CPU fallback, bundled with **11 curated studio/office/scenic backgrounds** plus custom image/video background uploads.
- **17 Teleport Effects (`T`):** Disappear and reappear with cinematic effects across anime, comics, and sci-fi—including **4 custom effects** (**Quantum Glitch**, **Ember Snap**, **Voxel Dissolve**, **Transporter Beam**) plus 13 classic styles.
- **11 UI Languages:** Instant language switching without restarting.

---

## Built-in Backgrounds

Vision CAM ships ready to use with 11 curated `1280×720` backgrounds in `src/Vision.Desktop/Assets/Backgrounds/`:
`Modern Office`, `Home Workspace`, `Glass Conference`, `Minimal Studio`, `Studio Loft`, `Lounge Library`, `Cozy Living Room`, `Tech Desk`, `City Night`, `Mountain Valley`, and `Ocean Sunset` (plus `black.png`).

---

## Teleport Animations (17 Styles)

| Effect | Style | Inspiration |
|---|---|---|
| **Quantum Glitch** *(New)* | Chromatic RGB split + scanline slices | Spider-Verse |
| **Ember Snap** *(New)* | Diagonal ember & ash disintegration | Avengers: Infinity War |
| **Voxel Dissolve** *(New)* | 8-bit pixel mosaic + glowing voxel burst | Tron |
| **Transporter Beam** *(New)* | Shimmering cyan/gold energy column | Star Trek |
| Instant Transmission | Rapid blink vanish | Dragon Ball Z |
| Karasu Bunshin | Crow flock burst | Naruto |
| Ranger Teleport | Vertical beam (6 selectable colors) | Power Rangers |
| Kawarimi no Jutsu | Smoke + substitution log | Naruto |
| Kamui | Spiral vortex distortion | Naruto |
| BAMF! | Purple smoke burst | X-Men |
| Hiraishin no Jutsu | Golden flash dash | Naruto |
| Sling Ring | Rotating spark portal | Doctor Strange |
| Shunshin no Jutsu | Swirling leaf storm | Naruto |
| Apparition | Twist & snap vanish | Harry Potter |
| Mjölnir | Lightning strike | Thor |
| Speed Force | Speed trail streak | The Flash |
| Jack Out | Digital rain dissolve | The Matrix |

---

## Requirements

| Component | Requirement |
|---|---|
| **Desktop OS** | Windows 10 or Windows 11 (64-bit) |
| **Build SDK** | [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`10.0.403+` per `global.json`) |
| **GPU Background Matting** | DirectX 12 compatible GPU (falls back to CPU if unavailable) |

---

## Build & Run from Source

```powershell
git clone https://github.com/mithunt6438/Vision-CAM.git
cd Vision-CAM

# Run protocol tests
dotnet test tests/Vision.Protocol.Tests/Vision.Protocol.Tests.csproj

# Build & publish Windows Desktop app
dotnet publish src/Vision.Desktop/Vision.Desktop.csproj -c Release -r win-x64 --self-contained false -o artifacts/pc
```

### Register the Virtual Camera (One-Time, Administrator)

```powershell
regsvr32 artifacts\pc\softcam.dll
```

Then launch `artifacts\pc\Vision.exe`.

### Using **DirectShow Softcam** in Google Meet & Microsoft Teams (Windows 11)

Modern Chromium browsers (Chrome / Edge) on Windows 11 default to MediaFoundation capture, which hides DirectShow-only virtual cameras:

1. Open `chrome://flags/#enable-media-foundation-video-capture` (or `edge://flags/#enable-media-foundation-video-capture`).
2. Set **MediaFoundation Video Capture** to **Disabled**.
3. Fully close and reopen Chrome/Edge **while Vision CAM is running**, then select **DirectShow Softcam** in Google Meet or Teams Web video settings.

*(OBS, Zoom, Discord, and Firefox detect DirectShow Softcam without changing browser flags.)*

---

## Keyboard Shortcuts & Controls

- **`P`** — Toggle **Pre-recorded** looping video mode on/off (click the folder icon next to it to pick/change the video file).
- **`T`** — Trigger **Teleport** animation (requires an active background).

---

## Repository Structure

```text
src/
  Vision.Desktop/    Windows WPF app, DirectShow Softcam wrapper, ONNX matting, 17 teleport effects
  Vision.Protocol/   Shared frame & UDP discovery protocol
tests/
  Vision.Protocol.Tests/
tools/
  Vision.TestSender/ Test JPEG frame sender
third_party/
  softcam/           DirectShow Softcam binary & license
installer/           Inno Setup Windows installer script
```

---

## Support

If you find **Vision CAM** useful, you can support **MITHUN6438** directly via instant UPI inside **Settings → ☕ Buy me a coffee**, or online at:
**[https://vision-coffee-pay.vercel.app](https://vision-coffee-pay.vercel.app)**

---

## Owner & License

© 2026 **MITHUN6438** — Sole Author, Owner & Publisher.

**Vision CAM** is licensed under the **[GNU General Public License v3.0](LICENSE)**.

Third-party library and model notices are provided in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
