# Automotive Powertrain Manufacturing Internship | HORSE Powertrain

**HORSE Chile SpA, HORSE Powertrain | Automotive manufacturing plant | January–February 2026**

[Back to portfolio](../../README.md)

I completed my internship at **HORSE Chile SpA, part of HORSE Powertrain**, at a plant that manufactures **gearboxes and differentials for the automotive industry**. Working in industrial maintenance, I supported the reliability of production and test equipment through vibration-based fault diagnosis, critical-spares planning and Microsoft tools for maintenance data and alerts.

## Vibration diagnosis on a gearbox test bench

The gearbox test bench showed high vibration while operating. I used an accelerometer to measure the response and analyse its frequency spectrum. The motor rotated at **40 Hz**, with the strongest reported components at **40 and 80 Hz**, corresponding to 1× and 2× rotational frequency. The dominant radial response suggested motor misalignment as a likely cause; the spectrum was a diagnostic indication requiring physical inspection.

![Vibration analyser showing measured spectrum on the test bench](assets/vibration-spectrum-instrument.png)

*Internship report, Figure 7: vibration analyser displaying the measured spectrum. The photograph is retained as recorded; the report provides the 40 Hz and 80 Hz interpretation.*

Inspection found loose motor mounting bolts and displaced height-adjustment shims. During the corrective work, the shims were reinstalled, the mounting bolts retightened and the original motor installer consulted. The report states that vibration decreased considerably and the bench continued operating after the intervention; it does not provide before/after vibration magnitudes.

## Critical-spares inventory and automatic alerts

Using approximately ten years of historical demand, I applied a continuous-review inventory approach to approximately **860 critical spare parts** whose absence could stop production. I recalculated reorder points, safety stock and order sizes. The report expresses the reorder point as:

$$R=m_L+z\sigma_L$$

where mL is average demand during lead time and zσL is safety stock based on lead-time demand variability and the selected service factor.

The existing barcode-based system updated an Excel inventory sheet. I connected the sheet to **Power Automate** to notify the purchasing manager when stock fell below the reorder point and send a further reminder if the purchase was not made within two days. The project targeted stockout risk; no measured reduction in stockouts is reported.

## Maintenance monitoring with Microsoft tools

I developed a **Power Apps** application for recording CNC equipment failures in the crankcase production area. Operators and technicians could record failure start and end times, supporting calculation and monitoring of **MTBF, MTTR and availability**. **Power Automate** sent notifications to the responsible manager when failures occurred and when monthly indicators fell below defined reference levels.

The internship also developed my familiarity with **Excel, Power Query and Power BI**. The report does not specify a separate deliverable in Power Query or Power BI, so the documented application and alert workflow are attributed to Power Apps, Power Automate and Excel.

## Cooling-system investigation: manufacturer data

The report’s Figure 6 is a manufacturer chart used in a separate investigation of a laser welder’s cooling system. A configured flow of 1,000 L/h was compared with the manufacturer’s flow requirements as cooling-water temperatures reached approximately 24–25 °C during hot periods. The chart helped assess whether the operating conditions were adequate.

![Manufacturer chart showing cooling water flow requirements](assets/cooling-manufacturer-chart.png)

*Internship report, Figure 6: manufacturer-provided water-flow requirements. Reproduced from the report for context; the chart is not my original data. The report does not identify the source document in sufficient detail to attribute it further.*

The team tightened optical supports and cleaned cooling components. Because hot-period faults persisted, a temporary operating measure increased chiller power overnight to store more cold water. According to the report, on hot days faults then began around 14:00 instead of approximately 10:00. This is an observed operational change, not a controlled comparison or a permanent design fix.

## Skills

Accelerometer measurements and frequency-spectrum interpretation; maintenance failure tracking; inventory reorder-point calculations; Excel, Power Apps and Power Automate; exposure to Power Query and Power BI.

*Source: second internship report, Sections 3.2–3.5.*
