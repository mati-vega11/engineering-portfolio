# Formula 1 porpoising: coupled heave and pitch

**Numerical Methods project | Universidad de Chile | Spring semester 2025**

[Back to portfolio](../../README.md) · [Simulation notebook](porpoising_model.ipynb) · [Course presentation](porpoising_model_presentation.pptx)

A reduced-order vehicle model connects suspension motion with ride-height-dependent aerodynamic loading. I formulated and implemented the coupled heave/pitch equations in Python and MATLAB, integrated them with fourth-order Runge–Kutta (RK4), and analysed the response using time histories and FFT spectra.

![Original course results: vertical response and frequency analysis](assets/porpoising-results-overview.png)

*Original results from presentation slides 16–17. The left plot shows the initial reduction in ride height followed by sustained oscillations; the right shows the selected oscillatory time window and its FFT spectrum. The plotted dominant vertical frequency is 7.12 Hz. The panels retain the original data, axes and units.*

## Model: two degrees of freedom

The state contains vertical CG position z, pitch θ and their velocities:

$$
\mathbf{x}=[z,\dot z,\theta,\dot\theta]^T,\qquad
\dot{\mathbf{x}}=[\dot z,\ddot z,\dot\theta,\ddot\theta]^T.
$$

The equations balance suspension support, aerodynamic downforce, gravity and moments about the centre of gravity:

$$
m\ddot z=F_f+F_r-F_{\mathrm{floor}}-F_{\mathrm{fw}}-F_{\mathrm{rw}}-mg
$$

$$
I_y\ddot\theta=-aF_f+bF_r+D_{\mathrm{fw}}F_{\mathrm{fw}}
-D_{\mathrm{rw}}F_{\mathrm{rw}}-D_{\mathrm{floor}}F_{\mathrm{floor}}.
$$

Here a and b are the CG-to-axle distances, D denotes aerodynamic moment arms, and downforces are positive magnitudes. These equations follow presentation slides 5–12.

### Suspension and geometry

For the small-angle geometry used in the model:

$$
z_f=z-a\theta,\qquad z_r=z+b\theta,\qquad
x_f=z_f-L_0,\qquad x_r=z_r-L_0
$$

$$
F_f=-K_fx_f-C_f\dot x_f,\qquad
F_r=-K_rx_r-C_r\dot x_r.
$$

| Presentation parameter | Value |
| --- | --- |
| Vehicle mass m | 800 kg |
| Pitch inertia Iy | 1,000 kg·m² |
| Wheelbase L = a + b | 3.6 m |
| CG to front / rear axle | 2.0 m / 1.6 m |
| Suspension reference L0 | 0.35 m |

### Aerodynamic loading and ground-effect loss

The prescribed acceleration profile and wing loads are:

$$
v(t)=v_{\max}\left(1-e^{-t/\tau_v}\right),\qquad
F_{\mathrm{fw}}=C_{\mathrm{fw}}v^2(1+K_{\mathrm{fw}}\theta),\qquad
F_{\mathrm{rw}}=C_{\mathrm{rw}}v^2(1+K_{\mathrm{rw}}\theta).
$$

The presentation uses vmax = 330 km/h and τv = 5 s. Its floor-load relationship increases suction as ride height falls, then applies a prescribed loss below a threshold:

$$
S(h)=\frac{1}{1+\exp\left((h_{\mathrm{stall}}-h)/\Delta h\right)}
$$

$$
F_{\mathrm{floor}}(v,h)=C_{\mathrm{floor}}v^2
\left(\frac{h_{\mathrm{ref}}}{h}\right)^2 S(h),\qquad
h_{\mathrm{ref}}=L_0-\frac{mg}{K_f+K_r}.
$$

![Prescribed floor downforce as a function of ride height](assets/floor-load-height.png)

*Presentation slide 9: the imposed load–height curve illustrates the rapid loss of floor load near the specified stall height. This is a modelling function, rather than a CFD-derived aerodynamic map. The C coefficients are lumped load parameters; v² is a speed-squared factor, not dimensional dynamic pressure by itself.*

## Results from the course presentation

### Ride-height response and vertical frequency

The acceleration ramp increases aerodynamic loading and reduces the mean ride height. The original vertical trace then enters an oscillatory regime. Slide 16 reports a mean amplitude of approximately **20.5 mm**; the FFT plot on slide 17 identifies a dominant frequency of **7.12 Hz** in its selected time window.

![Vertical time window and dominant-frequency spectrum](assets/heave-spectrum.png)

*Original slide 17 plot. The displayed window begins at t ≥ 5.4 s. The spectrum characterises this simulated signal and parameter set.*

### Vertical acceleration

![Simulated vertical acceleration in units of g](assets/vertical-acceleration.png)

*Original slide 18 result over 15–20 s. Repeated positive and negative acceleration peaks make the ride oscillation visible in acceleration as well as displacement. The original g units and time axis are retained.*

### Pitch response and multiple frequency components

![Pitch angle response over the simulation](assets/pitch-response.png)

*Original slide 19: pitch changes during the initial loading transient and continues oscillating around a shifted mean angle.*

![Pitch time window and frequency spectrum](assets/pitch-spectrum.png)

*Original slide 20: the selected pitch response contains several spectral peaks. The plot shows how the angular response differs from the single dominant peak in the vertical spectrum.*

## Numerical method

The four-state system is advanced with classical RK4:

$$
\begin{aligned}
\mathbf{k}_1&=f(t_n,\mathbf{x}_n),\\
\mathbf{k}_2&=f(t_n+\Delta t/2,\mathbf{x}_n+\Delta t\mathbf{k}_1/2),\\
\mathbf{k}_3&=f(t_n+\Delta t/2,\mathbf{x}_n+\Delta t\mathbf{k}_2/2),\\
\mathbf{k}_4&=f(t_n+\Delta t,\mathbf{x}_n+\Delta t\mathbf{k}_3),\\
\mathbf{x}_{n+1}&=\mathbf{x}_n+\frac{\Delta t}{6}
(\mathbf{k}_1+2\mathbf{k}_2+2\mathbf{k}_3+\mathbf{k}_4).
\end{aligned}
$$

I used time histories to inspect the transient and oscillatory responses, and FFT analysis to identify their frequency content. The course presentation notes a time-step condition Δt < 0.05 s; a numerical convergence study is not included in the published project material.

## Interpretation and scope

The model demonstrates how a prescribed nonlinear floor-load law can interact with suspension and pitch dynamics to generate a porpoising-like response. It is an academic exploration, not a validated prediction for a particular F1 vehicle.

The equations and result figures on this page describe the course presentation. The shared notebook contains later parameter changes, including different inertia and floor-law settings, and a rear suspension velocity expression that should be checked against the stated geometry before reuse. Its current settings do not necessarily reproduce these figures. The original results were extracted from the presentation; no new simulation was run for this page.

## Files

- [Python simulation notebook](porpoising_model.ipynb)
- [Original 23-slide presentation](porpoising_model_presentation.pptx)
- [Open in Google Colab](https://colab.research.google.com/drive/1BTo0xbO4PWdxj0lQWC-oeDabNm6ygjQz)

[Figure sources](assets/README.md)
