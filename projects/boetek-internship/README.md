# Industrial internship: boiler measurements and monitoring | Boetek

**Mechanical engineering internship | Santiago, Chile | January–February 2025**

[Back to portfolio](../../README.md)

At Boetek, I worked on industrial thermal systems, combining combustion measurements, operating-data analysis and remote monitoring interfaces for modular boiler rooms.

## Combustion measurements and boiler performance

I measured flue gases using a **Testo 330-2 LL combustion analyser** on a boiler under inspection before delivery. I placed the probe in the flue, waited for operating conditions to stabilise, recorded the analyser readings and compared operating points at different boiler power settings and temperatures. The report lists O₂, CO and CO₂ among the reported combustion parameters; the analyser provided a combustion-efficiency estimate.

![Boiler combustion efficiency against temperature for three power settings](assets/boiler-efficiency.png)

*Internship report, Figure 9. Combustion efficiency reported by the analyser against temperature at nominal power settings of 17%, 50% and 100%. The original graph and units are retained. The curves include values above 100%; the report does not specify the analyser’s fuel configuration, efficiency basis or calculation method.*

For domestic hot water near 60 °C, the report identifies **50% power** as the preferred operating point for the tested boiler based on this comparison. Other boilers were subsequently configured using the same operating logic. This finding is specific to the reported equipment and tested conditions.

**Lower heating value (LHV):** combustion efficiency can be reported using LHV as its reference basis, but the report does not establish which basis or settings the analyser used. The work documented here is flue-gas measurement and analysis of the instrument’s efficiency readings; it does not document a direct measurement or calculation of fuel LHV.

## Remote monitoring synoptics

I programmed operator menus for a new boiler installation, taking into account the communication and data-transfer protocols used by the control system. The synoptic interfaces provided access to:

- Equipment temperatures, including storage tanks and heat exchangers.
- Pump states and operating-hour counters.
- Boiler operating settings, including PID constants and operating schedules.

The interfaces supported remote monitoring and adjustment by the engineering team. The internship report identifies these functions but does not name the interface software or communication protocol.

## Predictive-maintenance call and SMS alerts

I built a Python notification service for the existing boiler fault-prediction workflow. Every 20 minutes, it received the reported boiler states, selected the on-call technician by weekday and initiated a phone call and SMS with the boiler, fault and site details. The predictive model itself was developed by the engineering lead. I used Termux on an Android phone and an SSH connection to run the alert service without adding phone-system costs.

## Additional experience

- Assisted with building-site boiler inspections using an ultrasonic flow meter and a thermal camera.
- Designed a component and prepared a technical drawing for an adapted tube-pressing tool; the component was manufactured externally and assembled to the press.

**Tools and skills:** combustion-gas analyser, Python, thermal instrumentation, operating-point comparison, data visualisation, remote monitoring interfaces, control-system parameters and automation.

*Source: first internship report, Sections 3.2.1, 3.2.3–3.2.5. The reported work was performed during January and February 2025.*
