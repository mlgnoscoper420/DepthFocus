# DepthFocus

Kinect-guided autofocus for webcams with a manual focus motor, on Windows.

DepthFocus uses the depth sensor in a Kinect v2 to work out how far away you are, then drives your webcam’s lens to match. It checks the result against image sharpness and learns your camera’s focus curve over time. The focus engine is written in Rust, and a C# companion DLL handles the Windows UI, camera access and tracking.

## Features

- **Depth-driven focus.** Kinect distance picks the lens position, and keeps doing so when the webcam loses your face.
- **Eye and face verification.** Small probes around the predicted position are kept only if they measurably improve sharpness.
- **On-device learning.** A small regression model on the CPU learns the best motor step at each distance.
- **Held objects and cards.** Focus can move to something you hold up, or to a point you click.
- **Automatic start and stop.** It starts when another app uses your camera and releases it shortly after.
- **Exposure and brightness controls**, with rollback if a change breaks the video.
- **Local processing.** DepthFocus does not save or upload camera images. Calibration is stored as numbers only.

## Requirements

- 64-bit Windows
- .NET Framework 4.x
- Kinect v2 sensor, with its PC adapter and the Kinect for Windows v2 runtime
- A webcam listed by DirectShow with a motorized lens and manual focus control

Fixed-focus lenses, virtual cameras and capture cards generally can’t be controlled. There is no webcam-only fallback: a Kinect is required.

## Install

Download the portable ZIP or MSI installer from this repository’s **Releases** page, or [build from source](#building-from-source).

For the portable version, extract everything into one folder and run `DepthFocus.exe`. Keep `DepthFocus.exe` and `DepthFocus.Windows.dll` together with their original names.

Exit any older DepthFocus version from the tray first.

## Getting started

1. Connect the Kinect v2 and your webcam.
2. Open DepthFocus settings from the tray and choose your webcam. **Check** reads its focus range without moving the lens.
3. Open **Camera placement** and enter the real offsets and angles between the two cameras. The defaults assume the webcam is 30 in. left of and 9 in. below the Kinect, with the Kinect pointing 20° down and the webcam turned 45° toward you.
4. Leave **CPU learning** and **webcam fine-tuning** checked.
5. Start autofocus, then sit still at a normal, a closer and a farther distance, at least 6 cm apart. Wait for each calibration point to appear. Early scans may move the lens a long way.

See [`windows/Guide.txt`](windows/Guide.txt) for the full guide, including object tracking, room balancing and troubleshooting.

## Building from source

You need:

- Windows x64
- The Kinect v2 managed assembly (`Microsoft.Kinect.dll`) in the GAC
- The Windows metadata files in `System32\WinMetadata`
- The .NET Framework 64-bit C# compiler (`csc.exe`)
- A stable Rust toolchain. The tested target is `x86_64-pc-windows-gnu` with Rust 1.101.0.

There are no external Cargo dependencies. From the repository root, in PowerShell:

```powershell
.\build.ps1              # test, build, and create the portable ZIP
.\build.ps1 -Installer   # also create the MSI
```

The script runs the Rust tests, builds the engine and adapter, and runs an integration test that uses synthetic frames instead of a camera. Output goes to `target/`, and test screenshots go to `target/release/`.

## Project layout

| Path | Purpose |
|---|---|
| `src/host.rs` | Starts the Windows adapter inside the Rust process on an STA thread |
| `src/engine.rs` | Depth sampling, coordinate transforms, focus interpolation and the local model |
| `src/search.rs` | Lens positions for calibration, focus checks and refinement |
| `src/detail.rs` | Grain and sharpness scoring from NV12 or BGRA buffers |
| `src/object.rs` | Search for new texture, used to find objects |
| `exports.def` | Functions the Rust executable exports to the adapter |
| `windows/` | C# UI, device APIs, tracking, calibration files, simulation, models and installer scripts |

## Third-party models

Both models come from [OpenCV Zoo](https://github.com/opencv/opencv_zoo) and are embedded in the adapter DLL.

| Model | Used for | License |
|---|---|---|
| [MediaPipe palm detection](https://github.com/opencv/opencv_zoo/tree/main/models/palm_detection_mediapipe) (`palm_detection_mediapipe_2023feb.onnx`) | Hand detection, run with Windows ML | Apache 2.0, see [`Palm-License.txt`](windows/Palm-License.txt) |
| [YuNet](https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet) (`face_detection_yunet_2023mar.onnx`) | Eye landmarks | MIT, see [`YuNet-License.txt`](windows/YuNet-License.txt) |

The palm model file is unmodified. Its input shadow lift and anchor decoding (adapted from `mp_palmdet.py`) are handled in `windows/Palm.cs`.

Palm model SHA-256: `78ff51c38496b7fc8b8ebdb6cc8c1abb02fa6c38427c6848254cdaba57fcce7c`

## License

DepthFocus is released under the [MIT License](LICENSE). The bundled models keep their own licenses, listed above.
