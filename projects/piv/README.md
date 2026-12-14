# Experimental PIV and wave-channel development

**Research thesis | LEAF-NL, Universidad de Chile | March 2026–present**

[Back to portfolio](../../README.md)

## Engineering objective

Develop and evaluate a controlled wave-generation platform and a planar PIV workflow to study an undular bore interacting with a partially submerged plate. The December 2026 thesis report documents six orientations (15°, 30°, 45°, 60°, 75° and 90°), velocity and vorticity fields, velocity profiles, signed circulation and kinetic-energy analysis.

## My contribution

- Designed and built the wave-generation mechanism using a DC motor, timing belts and 3D-printed components.
- Integrated motor actuation, angular-position and current sensing, Arduino firmware and a computer interface.
- Developed PIV processing in Python and MATLAB, including spatial calibration, image preprocessing, FFT cross-correlation, predictor-based refinement, subpixel displacement estimation and vector screening.
- Characterised wave-channel repeatability and analysed how plate orientation changes the measured flow.

## Wave channel: mechanics, instrumentation and control

![Longitudinal and top views of the experimental wave channel](assets/experimental-setup.png)

*Experimental layout from the thesis material. The channel is 2.0 m long and 0.60 m wide; the plate width is 40 mm. The angular comparison uses an initial water depth of 40 mm. Original Spanish labels are retained.*

The DC motor drives a moving wall/piston through a belt transmission. An AS5600 magnetic encoder measures shaft angle over I²C, while an ACS712 measures motor current. An Arduino Uno commands a BTS7960 H-bridge through PWM and direction signals.

The C# desktop application configures piston motion and acquisition, receives telemetry in the background, displays time histories and coordinates recording with the movement command. Communication uses USB serial at 500,000 baud, ASCII commands and 22-byte binary telemetry packets containing timestamp, encoder position, current and experiment state.

Arduino firmware is written in C++. Its motion sequence comprises idle, forward, pause and return. Forward motion uses the configured PWM; a PID controller uses encoder position and velocity to return to the initial reference. Encoder wrap tracking supports motion spanning more than one revolution. The acquisition interval is configurable from 1 ms to 1 s; the report illustrates operation at 50 Hz. This configuration range is not a claim of independently verified performance at every sampling rate.

Current and angle are measured; linear motion is derived from the transmission geometry. Torque, mechanical/electrical power and energy are model-based estimates computed by the desktop application.

![Bore-front speed repeatability at three water depths](assets/wave-repeatability-report.png)

*Report Figure 6.1: five individual runs per depth (black squares), with mean and sample standard deviation (red circles and error bars). Original axes, units and values are preserved.*

### Measured wave repeatability

Five runs were analysed at each initial water depth. Bore-front speed was obtained by fitting the approximately linear portion of crest position versus time; all fits had R² ≥ 0.9974.

| Initial depth | Bore-front speed, mean ± sample SD | Froude number, mean ± sample SD | Speed coefficient of variation |
| --- | --- | --- | --- |
| 2 cm | 43.44 ± 3.68 cm/s | 0.981 ± 0.083 | 8.48% |
| 4 cm | 68.87 ± 1.75 cm/s | 1.099 ± 0.028 | 2.54% |
| 6 cm | 85.92 ± 5.33 cm/s | 1.120 ± 0.070 | 6.21% |

The 4 cm condition used for the angular study closely reproduced the design target Fr = 1.10. Its 95% confidence interval, [1.065, 1.134], includes that target. These statistics describe wave-generation repeatability, rather than PIV measurement uncertainty.

## PIV workflow documented in the December report

1. Convert each image to grayscale; improve local contrast with CLAHE (8×8 tile grid, clip limit 2).
2. Estimate the illumination background with Gaussian smoothing (σ = 9 px), apply weighted particle enhancement and normalise using the 1st and 99th intensity percentiles.
3. Estimate displacement using FFT cross-correlation normalised by interrogation-window energy.
4. Interpolate the first-pass field to predict second-pass displacement, estimate a residual correction and refine the correlation peak with a local Gaussian subpixel fit.
5. Exclude plate/ROI masks, non-finite displacements and correlation peaks below 0.18; convert accepted displacements to physical velocity, correcting the image-axis direction.
6. Calculate normal vorticity, integrate positive and negative circulation separately and extract velocity profiles and time histories.

| Parameter | Reported configuration |
| --- | --- |
| Recording rate | 240 frames/s |
| Image-pair separation | 4 frame intervals; Δt ≈ 16.7 ms |
| Spatial calibration example | 40 mm reference over approximately 205.4 px; 0.1948 mm/px |
| First interrogation pass | 64×64 px; 50% overlap |
| Second interrogation pass | 32×32 px; 75% overlap |
| Final vector-grid spacing | 8 px, approximately 1.56 mm |
| Second-pass window extent | Approximately 6.23 mm |
| Minimum normalised correlation peak | 0.18 |

Vector-grid spacing describes sampling density; the interrogation-window size also limits spatial resolution. The settings above are those documented in the December report and supersede the earlier 64→48 px configuration previously featured here.

## Selected analysis and results

![Vorticity field and transverse velocity profile with Lamb–Oseen fit](assets/piv-lamb-oseen-report.png)

*Report Figure 6.38: the 90° case at t = 1.154 s (t* = 18.07). The left panel shows measured normal vorticity and the profile location; the right compares PIV velocity samples with a finite-core vortex-pair fit (R² = 0.984). Original scales and annotations are retained.*

- **Six-angle flow comparison:** velocity profiles complement field maps and reveal local changes that may be difficult to identify from vorticity maps alone. At larger orientations, nearby opposite-signed structures form dipoles and directed jets.
- **Finite-core vortex modelling:** a Lamb–Oseen vortex-pair fit to one 90° velocity profile at t = 1.154 s achieved R² = 0.984. This supports the interpretation of that selected profile; it is not an independent validation of the complete PIV field.
- **Signed circulation:** representative runs gave Pearson correlations of 0.992–0.998 between positive circulation and the magnitude of negative circulation. The reported circulation-balance metric ranged from 2.77% to 5.18%.
- **Temporal response:** normalised FFT cross-correlation between local streamwise velocity and positive circulation exceeded 0.9 for 30°–90°, and reached 0.855 at 15°.
- **Orientation-dependent energy:** mean kinetic energy in the selected vortical regions was greatest at 30° (0.01376 J/m), approximately 2.144 times the 90° value. Integration uses valid cells with |ωz| ≥ 0.8 s⁻¹ and excludes the plate.

The measurements resolve two velocity components in one horizontal plane. Circulation refers to the observed ROI. The energy quantity is per unit vertical length (J/m); it does not represent total wave energy or dissipated energy. Correlations and fit statistics describe the reported comparisons and do not establish causality or three-dimensional flow structure.

## Earlier visual examples

![Matched velocity and vorticity fields around a 90-degree plate at t = 1.250 seconds](assets/velocity-vorticity-90deg-t1.250s.png)

*Earlier processing output: matched frame pair 300→304 at t = 1.250 s. Velocity uses a 0–195 mm/s colour scale and fixed-length direction arrows; the original overlay reports 93.7% valid vectors. Vorticity uses a saturated ±9 s⁻¹ display scale, Gaussian σ = 3 vector nodes and a |ωz| < 1 s⁻¹ display mask. Original field colours and colour bars are retained; the composition crops video borders/top text and adds 1.36× detail insets. These processing/display choices belong to this earlier illustration and are distinct from the December report's energy-integration threshold.*

![Earlier nine-sample vorticity sequence for the 90-degree case](assets/vorticity-sequence-90deg.webp)

*Earlier time-sequence illustration retained for context. Its shared scale is −5.64 to +5.53 s⁻¹. It is not presented as a newly generated figure from the December report.*

## Code and source documentation

- [Selected PIV processor](code/procesar_piv.py).
- [Post-processing sources and configuration](code/README.md).
- [Earlier processing record](processing-record.json).
- [Figure provenance](assets/README.md).

[December source snapshots](code/december-2026/README.md) include the PIV processor, C# desktop controller and Arduino C++ firmware found in the supplied G: project folder. The earlier sources remain available for the historical examples. The current PIV script defaults to 50% overlap in its second pass; reproducing the report requires explicitly setting the documented 75% overlap. Source inspection confirms implementation features, but these snapshots have not been executed or used to regenerate the published results here.

This page was updated from the December 2026 thesis report, *Estudio experimental de la interacción entre undular bore y objetos semisumergidos en un canal de olas mediante velocimetría por imágenes de partículas*, especially Sections 5.1–5.7, 6.1–6.6 and 7.1–7.2. The report documents the results; formal degree completion is not asserted here.

## Tools

Python (NumPy, SciPy FFT, OpenCV, Matplotlib), MATLAB, C#, Arduino/C++, serial telemetry, I²C, PWM motor actuation, PID return control, encoder/current sensing, spatial calibration and planar PIV.
