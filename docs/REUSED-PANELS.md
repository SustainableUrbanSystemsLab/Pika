# Reused panels, AC output order and selected exposure

## Remaining Capacity (%)

Place the new Select PV Panel from the toolbar. Its final input, Remaining Capacity (%), defaults to 100. For a new panel, use 100. For a decommissioned or reused panel, enter the remaining output power as a percentage of its original rating: 85 means 85% remaining and 15% loss. Allowed range: 0–100, finite values only. This is not the module conversion efficiency or battery capacity.

Original PowerW, EfficiencyPct, Vmp, Imp, Voc and Isc are preserved. The effective rating is original PowerW × remaining percentage / 100. PV Energy Calculator uses that effective rating once; soiling is a separate existing multiplier. AC receives the reduced DC and applies its normal inverter and wiring calculation without another remaining-capacity multiplier. Original voltage/current ratings still drive preliminary inverter screening; this is not a measurement of the reused module's present electrical characteristics or an assessment of safety.

The percentage applies to the whole module group and is stored with Module Specifications, including Snapshot and selected DC results. Product text and energy reports show the assumption and effective rating. Custom module ratings already based on degraded measured performance should use 100% to avoid double-counting. Older serialized specifications default to 100%.

## PV AC Calculator output order

1. Total AC Energy
2. Monthly AC Energy
3. Hourly AC Power (array total)
4. Hourly Panel AC Power
5. Loss Breakdown
6. Report
7. Chart Data
8. AC Results (structured data for household Energy Balance)

## Selected Solar Exposure Results

Connect the original PV Energy Calculator Solar Exposure Results output to the new optional Solar Exposure Results input on Select PV Layout. Connect its Selected Solar Exposure Results output to PV Exposure Map.

The map retains only selected original panel IDs and their grid cells. Irradiation is not multiplied by Remaining Capacity: panel electrical degradation does not reduce sunlight falling on its surface. Filtering does not recalculate shading after removing panels. Recalculate the selected layout with PV Energy Calculator when assessing its final performance.

Exposure and DC must correspond to the same original layout, panel IDs and period. Older exposure data lacks the newly recorded geometry signature; recompute it with the updated energy calculator before using this selection-map connection. With no exposure input, panel selection continues to work and the exposure output remains empty.

## Upgrade

Restart Rhino. Place NEW Select PV Panel, PV AC Calculator and Select PV Layout instances, and reconnect by port name. Older GUIDs remain hidden compatibility components with their prior ports/order. The energy calculator's GUID is unchanged in this update; recompute it after restart.

Run scripts/run_capacity_checks.py in Rhino Python 3 with Grasshopper started to repeat the focused and regression checks. This build targets the running Mac Rhino .NET 10 runtime; other runtime/platform combinations require rebuilding and validation.
