# DepthFocus 1.7.33 Rust

DepthFocus

Kinect-guided autofocus for webcams with a manual focus motor, on Windows.

DepthFocus uses the depth sensor in a Kinect v2 to work out how far away you are, then drives your webcam’s lens to match. It checks the result against image sharpness and learns your camera’s focus curve over time. The focus engine is written in Rust, and a C# companion DLL handles the Windows UI, camera access and tracking.

Features
Depth-driven focus. Kinect distance picks the lens position, and keeps doing so when the webcam loses your face.
Eye and face verification. Small probes around the predicted position are kept only if they measurably improve sharpness.
On-device learning. A small regression model on the CPU learns the best motor step at each distance.
Held objects and cards. Focus can move to something you hold up, or to a point you click.
Automatic start and stop. It starts when another app uses your camera and releases it shortly after.
Exposure and brightness controls, with rollback if a change breaks the video.
Local processing. DepthFocus does not save or upload camera images. Calibration is stored as numbers only.
Requirements
64-bit Windows
.NET Framework 4.x
Kinect v2 sensor, with its PC adapter and the Kinect for Windows v2 runtime
A webcam listed by DirectShow with a motorized lens and manual focus control

Fixed-focus lenses, virtual cameras and capture cards generally can’t be controlled. There is no webcam-only fallback: a Kinect is required.
