# Experimental PIV: wave–plate interaction

**Research thesis | LEAF-NL, Universidad de Chile | 2026**

[Back to portfolio](../../README.md)

I developed an experimental wave-generation platform and a planar PIV workflow to investigate how a partially submerged plate changes the flow induced by an undular bore. This case study follows the results of my December 2026 thesis report: wave repeatability, velocity/vorticity fields, circulation, temporal response, vorticity asymmetry and kinetic energy.

The angular study uses a 40 mm plate and an initial water depth of 40 mm, with six orientations: 15°, 30°, 45°, 60°, 75° and 90°.

## My contribution

- Designed and built the wave-generation mechanism using a DC motor, timing belts and 3D-printed components.
- Integrated motor actuation, angular-position and current sensing, Arduino firmware and a computer interface.
- Developed PIV processing in Python and MATLAB, including spatial calibration, image preprocessing, FFT cross-correlation, predictor-based refinement, subpixel displacement estimation and vector screening.
- Characterised wave-channel repeatability and analysed how plate orientation changes the measured flow.

## 1. Wave-generation repeatability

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

## 2. Velocity and vorticity: effect of plate orientation

The field maps show normal vorticity in colour and in-plane velocity through black arrows. The grey plate and coloured sampling lines locate the object and the velocity-profile cuts. Coordinates are normalised by the plate width. The snapshots below are selected instants from each experiment, rather than simultaneous measurements across angles; each figure retains its own time, frame pair and colour scale.

### 30°: separated structures and local velocity changes

![Velocity and vorticity field at 30 degrees from the thesis](assets/report-field-30.png)

*Report Figure 6.10: t* = 32.6, t = 2.08 s, frames 499–503. The positive structure has travelled away from the negative region near the plate. The source uses a ±3 s⁻¹ vorticity display scale.*

![Velocity profiles and sampling strips at 30 degrees](assets/report-profiles-30.png)

*Report Figure 6.11: the velocity cuts associated with the 30° field above. The transverse profile reveals successive local disturbances that are less distinct in the colour map. Profiles complement the spatial field interpretation.*

### 90°: interacting opposite-signed structures

![Velocity and vorticity field at 90 degrees from the thesis](assets/report-field-90.png)

*Report Figure 6.32: t* = 26.1, frames 400–404. The initial opposite-signed pair produces a jet perpendicular to the plate. This differs from the more separated structures at low angles and the oblique jets observed at 45° and 60°.*

<details>
<summary>Fields for the other four orientations</summary>

### 15° — Report Figure 6.2

![Report velocity and vorticity field at 15 degrees](assets/report-field-15.png)

### 45° — Report Figure 6.14

![Report velocity and vorticity field at 45 degrees](assets/report-field-45.png)

### 60° — Report Figure 6.20

![Report velocity and vorticity field at 60 degrees](assets/report-field-60.png)

### 75° — Report Figure 6.26

![Report velocity and vorticity field at 75 degrees](assets/report-field-75.png)

Each panel preserves its reported frame pair, time, sampling lines and vorticity scale. The report presents three instants and associated velocity profiles for each orientation; these are selected examples.

</details>

### Finite-core vortex-pair interpretation

![Measured vorticity and velocity profile with Lamb–Oseen fit](assets/piv-lamb-oseen-report.png)

*Report Figure 6.38: a separate 90° snapshot at t = 1.154 s (t* = 18.07), with a transverse cut at ξ = 0.384. Blue circles are PIV velocity samples and the red curve is a Lamb–Oseen vortex-pair fit with background velocity. R² = 0.984 describes this selected profile fit.*

## 3. Positive, negative and net circulation

I integrated the positive and negative vorticity over the valid region of interest (ROI), excluding the plate. The figure compares Γ+, |Γ−| and their signed net circulation.

![Positive negative and net circulation for the 90-degree run](assets/report-circulation-90.png)

*Report Figure 6.44: circulation over 0 ≤ t* ≤ 50 for one representative 90° run. Positive circulation is red, the magnitude of negative circulation is blue, and net circulation is black. The reported balance metric is EΓ = 4.40%.*

| Plate angle | Pearson r between Γ+ and magnitude of Γ− | Circulation-balance metric EΓ |
| --- | --- | --- |
| 15° | 0.998 | 2.77% |
| 30° | 0.993 | 4.04% |
| 45° | 0.992 | 4.47% |
| 60° | 0.992 | 4.22% |
| 75° | 0.994 | 5.18% |
| 90° | 0.995 | 4.40% |

*Report Table 6.1: one representative run per angle. EΓ = 100 × RMS(Γnet) / RMS(Γ+ + |Γ−|). The 45°, 60° and 90° cases were vertically reflected for consistent plate orientation, exchanging circulation-sign labels as described in the report.*

Despite different spatial structures, the two circulation contributions follow closely related time histories. A small net circulation in the measured ROI does not establish that the flow is two-dimensional or that out-of-plane motion is absent.

## 4. Temporal coordination between local flow and circulation

![Normalised local streamwise velocity and circulation at 90 degrees](assets/report-flow-circulation-90.png)

*Report Figure 6.46: the left panel locates the sampling strip; the right compares normalised local streamwise velocity and positive circulation at 90°. Velocity is averaged over five PIV columns in the upper and lower thirds of the ROI, excluding the central third containing the plate.*

FFT cross-correlation gives the following peak correlations and time lags. Positive lag means the circulation follows the velocity signal.

| Angle | Peak normalised correlation | Lag (ms) |
| --- | --- | --- |
| 15° | 0.855 | 121 |
| 30° | 0.951 | 139 |
| 45° | 0.965 | 101 |
| 60° | 0.953 | 178 |
| 75° | 0.938 | 138 |
| 90° | 0.937 | 190 |

*Report Table 6.2. The lags have no systematic trend with angle. The report interprets the response as temporally modulated by the bore crests, while geometry changes the arrangement and interaction of the structures.*

## 5. Vorticity asymmetry and kinetic energy

![Vorticity asymmetry across the six plate orientations](assets/report-asymmetry.png)

*Report Figure 6.47: asymmetry index Aω from five runs per angle, with individual observations and mean ± sample standard deviation. The index compares the positive and negative vorticity extrema. The largest mean asymmetry occurs at 30° and the smallest at 90°.*

![Mean kinetic energy normalised by the 90-degree result](assets/report-energy-angle.png)

*Report Figure 6.50: mean kinetic energy per unit vertical length in valid ROI cells with |ωz| ≥ 0.8 s⁻¹, normalised by the mean at 90°. Squares show the five-run mean and error bars show one sample standard deviation. The dashed line marks the 90° reference.*

| Angle | Runs | Mean energy ± sample SD (J/m) | Mean energy / 90° mean |
| --- | --- | --- | --- |
| 15° | 5 | 0.00998 ± 0.00162 | 1.556 |
| 30° | 5 | 0.01376 ± 0.00139 | 2.144 |
| 45° | 5 | 0.00879 ± 0.00018 | 1.370 |
| 60° | 5 | 0.00749 ± 0.00060 | 1.168 |
| 75° | 5 | 0.00656 ± 0.00093 | 1.023 |
| 90° | 5 | 0.00642 ± 0.00080 | 1.000 |

*Report Table 6.3. The highest mean energy occurs at 30°, approximately 2.144 times the 90° value. A strong but localised jet at 90° can coexist with a lower spatially integrated energy.*

![Association between mean energy and vorticity asymmetry](assets/report-energy-asymmetry.png)

*Report Figure 6.51: six angular means, each obtained from five runs. Mean normalised energy and mean asymmetry have Pearson r = 0.827 (p = 0.042). The dashed line is a linear fit. This association does not establish causality.*

The measured field contains two velocity components in one horizontal plane. Energy is integrated over the selected vortical regions and expressed per unit vertical length; it is not total wave energy or dissipated energy.

## Experimental platform and PIV method

![Wave-channel experimental layout](assets/experimental-setup.png)

The 2.0 m × 0.60 m channel uses a DC-motor-driven piston, timing belts and 3D-printed components. An AS5600 encoder and ACS712 current sensor feed an Arduino Uno; a BTS7960 H-bridge drives the motor. C# desktop software configures motion, logs telemetry and coordinates recording. Arduino C++ implements the motion sequence and PID-controlled return. Torque, power and energy displayed by the controller are derived estimates from current, angle and model parameters.

Recordings are acquired at 240 fps. The report uses image pairs four frame intervals apart (Δt ≈ 16.7 ms), FFT correlation with 64×64 and 32×32 px interrogation windows, 50%/75% overlap and Gaussian subpixel peak refinement. The calibration example is 0.1948 mm/px, with an 8 px vector-grid spacing. Preprocessing uses CLAHE, illumination-background correction and percentile normalisation; plate/ROI masks and a minimum normalised correlation peak of 0.18 screen vectors.

## Code

- [PIV processor — Python](code/december-2026/procesar_piv.py)
- [Wave-channel desktop controller — C#](code/december-2026/WaveChannelController.cs)
- [Motor control and acquisition — Arduino/C++](code/december-2026/wave_channel_controller.ino)

These research-source snapshots require run-specific calibration, masks and settings. Set second-pass overlap to 75% to match the report; the script default is 50%. See the [brief source notes](code/december-2026/README.md).

## Source

Based on the December 2026 thesis report, *Estudio experimental de la interacción entre undular bore y objetos semisumergidos en un canal de olas mediante velocimetría por imágenes de partículas*, Chapters 5–7. Figures on this page are report figures or the original experimental-layout illustration. [Figure provenance](assets/README.md).

[Read the full thesis report (PDF, Spanish)](Informe%20memoria-MV.pdf)
