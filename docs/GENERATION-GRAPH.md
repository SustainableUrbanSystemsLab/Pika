# Snapshot and generation graphs

Restart Rhino after installation. Place NEW PV Layout Snapshot, PV Electrical Config, PV Energy Calculator and PV AC Calculator instances from the toolbar to use the updated ports. Existing instances keep their old GUIDs/ports through hidden compatibility components; reconnect by port name.

- Snapshot: connect layout and module specifications; Capture False → True stores once. A Button also works. Disconnect the source wires afterwards. A held True never overwrites on upstream edits; toggle off/on to recapture. Status shows Captured/Stored and count. Failed capture retains the prior snapshot. Saved GH files retain the snapshot and trigger state.
- Electrical Config: Inverter Summary combines count × unit rating = total W AC. Numeric configuration remains in Electrical Config.
- AC: Hourly Panel AC Power contains Panel ID | ISO timestamp | W in a branch per panel. These are allocated shares after physical-inverter conversion, clipping and wiring losses, not independent measurements.
- Both energy calculators expose Chart Data of the same type. Connect it directly to PV Generation Graph → Data. Do not route it through a text Panel. Existing text summaries remain available.

## PV Generation Graph

The graph previews in Rhino (default World XY) and supports Bake, including colored lines and text labels.

Date / Period: `07/15`, `2001-07-15`, or inclusive `07/15..07/17`. EPW timestamps use year 2001. Blank Daily uses the first supplied day; blank Period/Monthly uses all data.

View: Daily, Period or Monthly. Daily ranges overlay separate dated curves, never average them. Monthly integrates W × elapsed hours / 1000 and handles month boundaries; partial months include only supplied data.

Panel IDs: exact IDs or empty for all. Daylight Only uses solar elevation > 0°, preserving shaded zero generation. Recalculate DC with the new calculator to provide solar metadata. Monthly ignores daylight filtering to preserve energy totals.

Default: separate panels, identical scales, time on X. Overlay Panels combines selected panels with legends. Time on Y transposes axes. Title is automatic unless overridden. Plane, Width and Columns control placement; Width=0 uses 10 meters converted into document units.

Values, Sample Labels and Series outputs align for later tables/export. Values are W for Daily/Period and kWh for Monthly. No separate table component was implemented in this update.

Validation: 53 generation/snapshot checks, 141 layout/inverter checks and 43 geometry checks passed in Rhino .NET 10.0.8. Includes serialization, capture edges, monthly conservation, daylight filtering and native curve/text Bake. Native Rhino capture was inspected after the November 13 layout fix. Other runtimes/platforms require rebuilding and validation.


## Layout/performance maintenance — November 13

Titles wrap and are drawn line by line above the panel name and axis heading. Row spacing accounts for title height; long identifiers/legends are fitted to their allotted width. Preview text geometry is cached and disposed on refresh/removal. Series and legend lookups are indexed. Daily tick rounding carries minutes correctly instead of producing HH:60.

Validation: 237 existing checks passed plus six layout/performance scenarios (daily, long titles/IDs, monthly, transposed, overlay and annual). Native text bounds had no intersections in these cases; the long-title Rhino screenshot was also inspected. Synthetic 20-panel × 8,760-hour Period input retained all 175,200 numeric samples and took 0.404 seconds in the final measured solve on this Mac (not a viewport FPS or general performance guarantee). No decimation was introduced.

Hourly Panel DC Power now documents `Panel ID | ISO local timestamp | W`, branch {panel index}, interval-average power and interval-start timestamps. Existing component identities/ports are unchanged by this maintenance update; restarting Rhino loads the fixes. Separate graph windows and PDF/PNG export were not implemented.
