# Pika 2026 release update

## Categories and component names

|Category|Components|
|---|---|
|01 Inputs|Pika Templates; Pika Weather; Pika Select PV Panel; Pika Select Inverter|
|02 Geometry|Pika Build PV Panel; Pika PV Candidate Layout; Pika Select PV Layout; Pika PV Layout Snapshot|
|03 PV Generation|Pika PV Loss Assumptions; Pika PV Electrical Config; Pika PV DC Energy; Pika PV AC Energy; Pika Compare Inverters|
|04 Household Energy|Pika Select ResStock Household; Pika Load ResStock Profile; Pika Grid Rules; Pika Energy Balance; Pika Electricity Bill|
|05 Visualization|Pika PV Exposure Map; Pika Results Viewer|

The supplied 24px icons are embedded, one per component. The supplied 48px and 24px originals remain under Assets. There are 20 visible components. Generation Graph has been removed entirely; old definitions containing it will report a missing component. Other existing GUIDs and output indexes are retained. Hourly Balance remains deserializable and functional for existing definitions but is hidden from the toolbar. Its hourly results are available in the Viewer.

## Results workflow

Connect the appended Viewer Data output of DC Energy, AC Energy, Energy Balance, Electricity Bill or Load ResStock Profile directly to Results Viewer. Several sources may connect to the matching Viewer Data input. Existing DC Results, AC Results, Report, BillReport and Profile also work, though older DC Results do not contain the separate solar-exposure summaries. Text Panels do not preserve structured results.

Open Viewer to choose the result source and purpose. Overview shows selected-period totals; Chart shows temporal comparisons or panel distributions; Table provides searchable, sortable, paginated numeric records; Notes retains assumptions and metric definitions. Monthly bill data have monthly/total controls only. Support tables such as loss ledgers and solar exposure explicitly cover the full calculation period.

Panel layouts of any size retain all data in the table. Distributions use at most 20 bins. At most eight selected panels are overlaid; Top/Bottom 5 controls support quick inspection. Per-area and per-capacity normalization appears only when that source supplies the required values. AC panel contributions are allocations, not independent panel measurements.

Date controls preserve the source local time convention; no browser timezone conversion is applied. The end date is inclusive, hour end exclusive. For subhourly demand profiles, hourly energy sums the original intervals. Energy is summed; power is averaged over equal-duration samples; ratios are recalculated from summed numerator and denominator. Missing or undefined values remain N/A. Billing does not fabricate daily costs or prorate missing fixed charges.

Pin a named result before changing GH inputs to compare with the updated source. Pinned values are independent copies. Save/load comparison sessions as JSON to retain them across windows. Comparisons never add unrelated results together. Check the Notes for weather and scenario assumptions. Total overlays require identical interval timestamp coverage. PNG exports the chart; CSV exports the selected table with all filtered rows, not just the visible page.

## Compatibility and installation

This update adds outputs at the end of existing components; it does not repurpose old ports. No simulation physics or pricing algorithms were replaced. Reopen saved definitions after loading the updated plugin; existing wiring should be retained. Restart Rhino to load the new assembly; do not try to replace the assembly already loaded in a running process.

Use scripts/install_release.py to apply source changes and select the prebuilt plugin for the next Rhino start. It retains the old plugin and backs up the ghlink. Save your open documents and restart Rhino afterward. For source changes only, use scripts/apply_release.py from the prepared release directory to apply only changed source files to the original checkout. It checks every original SHA-256 against the recorded baseline, stops on concurrent changes, and backs up each changed file before replacing it. It does not commit, push, publish, or install the plugin.

## Verification

Results checks cover data conservation, serialization, immutable comparison copies, undefined costs, interval-start conversion, old output positions, naming, categories and icons. Existing household and generation data/snapshot suites exercise wiring, exports, calculator agreement, snapshots and legacy components. WebView checks cover weighted ratios, date/hour filtering, 240-panel distribution, top/bottom selection, comparison sessions and PNG/CSV generation.

## Scope boundaries

Spatial color maps remain in Rhino via Pika PV Exposure Map; the Viewer contains irradiation summaries and tables. It does not recolor or select Rhino geometry. Hourly Balance's old raw GH outputs remain usable through saved components; this release does not add dynamic optional sockets. Comparison snapshots are saved through the Viewer session controls, not embedded into the GH document. User-provided icons are used as supplied, without new core-engine borders.

PV self-consumption defaults to direct use / available AC PV before curtailment. Self-sufficiency and curtailment are the other default ratio metrics. After-curtailment self-consumption is available under Exact values & reports. The existing SelfConsumption property retains its delivered-PV semantics for compatibility; AvailableSelfConsumption is the explicit new field.

Port names: Load ResStock Profile Demand Profile → Energy Balance Demand Profile; PV AC Energy AC Power Data → Energy Balance AC Power Data; all Viewer Data outputs → Results Viewer Viewer Data. Output indexes and types remain unchanged. Saved legacy port names refresh on the next solution.

## Pika Templates

Find Pika Templates under 01 Inputs. Click Pick template, select PV Layout, PV Generation (through DC), or Full Energy & Bill, optionally include the 6 × 4 m mounting surface, then Insert into canvas. Templates are bundled and do not require downloading or a token. Inserted objects appear selected below existing canvas content; one Undo removes the entire insertion.

Templates contain ordinary editable Pika components, named Surface/Brep/File Path parameters, connected sliders, groups, and numbered Scribbles explaining each button and setup order. Example geometry converts meters to document units. DC Run and household AutoLoad start False. Supply EPW weather, choose a compatible panel/inverter, select and load a household, and review Grid Rules and tariff before calculating. Optional layout refinement, snapshots and inverter comparisons can be added separately.

Template controls: tilt and North use integer degrees; distances use two decimals. Solar exposure grid size defaults to 0.10 m. Specification ports use Module Specs and Inverter Specs. Household sequence: Prepare household catalog → Pick household model → Load profiles.
