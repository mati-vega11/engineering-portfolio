# December 2026 source snapshots

Selected source files copied without modification from the author-supplied Memoria project on 14 December 2026. These are research snapshots, not a packaged release.

- `procesar_piv.py`: Python PIV processor with CLAHE/background normalisation, FFT correlation, displacement refinement and export.
- `WaveChannelController.cs`: C# desktop control, serial telemetry parsing, plots and Android/ADB recording coordination.
- `wave_channel_controller.ino`: Arduino motor control, encoder/current acquisition, binary telemetry and return controller.

The PIV defaults specify 64/32 px windows and 50% overlap in both passes. The report documents 75% in the second pass: set that explicitly to reproduce its 8 px grid. Calibration, ROI, masks and run-specific inputs must also be supplied. This collection does not include a complete C# build project, Arduino dependencies, raw recordings or all data-analysis scripts. The controller contains a configurable example ADB executable path; update it for the local installation.

The source files were inspected, not executed, during portfolio preparation. Neither maximum configured sampling rate nor report-result reproduction was benchmarked here.

## Snapshot integrity

| File | SHA-256 |
| --- | --- |
| `procesar_piv.py` | `6cdcec1d10d0fdc9f2bb7ed8a8a837e121e09692465129e33ed0d700917f210e` |
| `WaveChannelController.cs` | `a526514dd684e42b7b9f602173971206ece8fcab2984ea3b20e3e0bd774ca6ec` |
| `wave_channel_controller.ino` | `6a0e4dd3098e13c2fa8fde5a9dc0204ac6b50cc6ac755185ec72f42a00e5dc64` |
