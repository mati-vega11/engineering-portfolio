# Research source files

- `procesar_piv.py`: PIV processing in Python; requires NumPy, SciPy, OpenCV and Matplotlib, plus the recording, calibration and ROI/masks.
- `WaveChannelController.cs`: C# desktop interface for channel control, telemetry and recording coordination.
- `wave_channel_controller.ino`: Arduino C++ motor control, encoder/current acquisition and PID return.

Snapshots copied from the author’s Memoria project. Configure paths, hardware parameters and experiment settings locally. The report uses 75% overlap in the second PIV pass; the script default is 50%. These files are research sources, not a complete packaged build. The desktop controller expects `adb.exe` on PATH; alternatively, enter its full executable path in the interface.
