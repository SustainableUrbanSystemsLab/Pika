# Integrated PV and household release — 2026-11-16

Canonical source: `/Users/igayeon/Documents/GitHub/Pika`.
Installed runtime: `/Users/igayeon/Library/Application Support/Pika/builds/pika-integrated-20261116/Pika.gha`.
Grasshopper Pika.ghlink and build/latest-production.txt both target this runtime. A fresh Rhino 8 process loaded this exact path and ComponentServer emitted all three current component GUIDs. Grid Rules CSV resource and all six household/ResStock types were confirmed.

## Integrated features

- Select PV Panel: Remaining Capacity (%) defaults to 100. New panels use 100; reused/decommissioned panels enter retained output as a percent, e.g. 85. Applied once in DC generation; original Vmp/Imp/Voc/Isc retained.
- PV AC Calculator outputs: Total AC Energy → Monthly AC Energy → Hourly AC Power → Hourly Panel AC Power → Loss Breakdown → Report → Chart Data → AC Results. AC Results feeds household Energy Balance PV_AC.
- Select PV Layout: optional Solar Exposure Results input and Selected Solar Exposure Results output for PV Exposure Map. Filters the original simulation by panel ID; does not recompute shading after removal. Recalculate the selected layout for final generation.
- Household Grid Rules, Energy Balance, Hourly Balance, Bill Calculator and ResStock Select/Load retained. Weather provenance passes Weather → DC → selected DC → AC.
- Existing graph/snapshot functionality retained.

## Existing definitions

Place NEW Select PV Panel, PV AC Calculator and Select PV Layout components to see new ports; reconnect by port name. Old GUIDs remain hidden compatibility components. The old household AC GUID keeps its sixth AC Results output and previous five positions, protecting saved household wires. User documents were not automatically migrated or overwritten.

## Validation

38 capacity/order/exposure checks, 53 generation/snapshot checks, 43 geometry checks, 144 layout/inverter checks and 27 household checks passed (305 total). Household tests include actual new AC output wired to Energy Balance and equality with the legacy sixth output. Production was built from the same component sources on Rhino 8 .NET 10.0.8.

ResStock annual dataset integration was attempted but could not complete because the iCloud GA.csv.gz fixture timed out. The ResStock source is unchanged from the household release; installed type discovery was verified. No full saved-user-definition reopen/migration test was performed. These limits are not counted as passed checks.

The conflicting older Yak Pika package was moved outside Rhino package scanning. Previous source files, old ghlink, marker and Yak package are preserved at `/Users/igayeon/Library/Application Support/Pika/backups/integration-20261116`. The old household build and Test Package were preserved. Only generated test native-library copies were removed.

Runtime dependencies were checked for nonempty files and SHA-256 hashes recorded in the installed SHA256SUMS.json. The build helper now copies dependencies atomically and rejects empty files to catch incomplete iCloud copies.
