# Pika

[![Yak Release](https://github.com/SustainableUrbanSystemsLab/Pika/actions/workflows/yak-release.yml/badge.svg?branch=pre-release)](https://github.com/SustainableUrbanSystemsLab/Pika/actions/workflows/yak-release.yml)
[![Version](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fyak.rhino3d.com%2Fpackages%2FPika&query=%24.version&label=version&color=blue)](https://github.com/SustainableUrbanSystemsLab/Pika/releases)
[![Yak](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fyak.rhino3d.com%2Fpackages%2FPika&query=%24.version&suffix=%20&logo=Rhinoceros&label=Yak)](https://rhinopackages.github.io/?search=Pika&sort=2&p=Pika)
[![Yak beta](https://img.shields.io/badge/dynamic/regex?url=https%3A%2F%2Fyak.rhino3d.com%2Fversions%2FPika&search=%22version%22%3A%22%28%5B%5E%22%5D*-%5B%5E%22%5D*%29%22&replace=%241&logo=Rhinoceros&label=Yak%20beta&color=orange)](https://rhinopackages.github.io/?search=Pika&sort=2&p=Pika)
[![Downloads](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fyak.rhino3d.com%2Fpackages%2FPika&query=%24.download_count&label=downloads&color=brightgreen)](https://yak.rhino3d.com/packages/Pika)

Rhino 8 / Grasshopper components for placing building-mounted PV panels, evaluating solar exposure and DC generation, selecting a layout, and estimating inverter AC output.

## Integrated PV + household build (2026-11-16)

Remaining capacity, reordered/per-panel AC outputs, selected exposure maps and household/ResStock are available together. See [installation, validation and migration notes](docs/INTEGRATION-20261116.md) and [household workflow](docs/HOUSEHOLD_WORKFLOW.md). The runtime is installed locally outside iCloud; source remains in this repository. Existing definitions keep compatibility components; place new instances for the added ports.

## Start here

- [Layout selection and inverter workflow](docs/LAYOUT_INVERTER_WORKFLOW.md): current ports, connections, product selection, model limitations and migration.
- [DC / AC workflow](docs/DC-AC-workflow.md): energy calculation and earlier validation records.
- [Exposure calculation updates](docs/Async-exposure-validation.md): asynchronous calculation and caching.
- **Pika Templates** component (01 Inputs): click *Pick template…* to insert a connected, editable workflow onto the canvas — **PV Layout**, **PV Generation · through DC**, or **Full Energy & Bill** — optionally with an example 6 × 4 m mounting surface. This replaces the earlier example `.gh` files.

## Current components

| Component | Purpose |
|---|---|
| Select PV Panel | Product selection, dimensions and module electrical specifications |
| PV Geometry Generator | Panel template from dimensions |
| PV Candidate Layout | Panel placement on a mounting surface |
| PV Weather | EPW weather and midpoint sun positions for the selected period |
| PV Energy Calculator | Grid-based direct shading, solar exposure and hourly DC generation |
| PV Exposure Map | Display cell or panel irradiation |
| Select PV Layout | Exclude panels strictly below an energy threshold or by ID; preserve original IDs and filtered DC data |
| PV Layout Snapshot | Capture layout and module specifications; retain them after disconnecting inputs and saving/reopening |
| Select Inverter | Catalog or custom inverter specifications and preliminary module compatibility screening |
| PV Electrical Config | Panel-to-MPPT-to-inverter assignment and checks |
| Compare Inverter Options | Compare supported product configurations using the same hourly DC data and loss assumptions |
| PV Loss Assumptions | Explicit soiling, DC wiring and AC wiring assumptions |
| PV AC Calculator | Inverter conversion, per-inverter clipping and delivered AC energy |

## Main workflow

Connect PV Weather, a PV Layout and Module Specifications to PV Energy Calculator. Its Solar Exposure Results feed PV Exposure Map; its DC Results feed Select PV Layout or the AC workflow.

Select PV Layout returns Selected Layout and Selected DC Results. The latter filters existing results; it does not recalculate shading. Capture the selected layout and module specifications with PV Layout Snapshot for an independent starting point. Recalculate exposure/DC when removing or moving panels changes shading.

For manual inverter selection, connect Select Inverter and the same layout/module specifications to PV Electrical Config. Connect Electrical Config and matching DC Results to PV AC Calculator. Alternatively, use Compare Inverter Options and explicitly select a candidate. Reports are explanatory text, not calculation inputs.

## Requirements and calculation method

The current **PV Weather → PV Energy Calculator → PV AC Calculator** workflow does **not require Radiance, Ladybug or Eddy3D**.

- Geometry, shading and electrical calculations run in Rhino/Grasshopper.
- PV Weather uses an external Python interpreter with [requirements-solar.txt](requirements-solar.txt), including pvlib for EPW parsing and sun positions. See [development setup](docs/DEVELOPMENT.md) and [deployment notes](docs/RELEASING.md).
- Direct sunlight obstruction is tested with Rhino mesh rays. Diffuse sky is isotropic and ground reflection is uniform; both assume unobstructed views. This is not a Radiance light-transport simulation.
- DC uses a PVWatts-style model and Faiman temperature estimate. AC uses a generic PVWatts part-load curve, physical-inverter output limits and explicit wiring losses.

The source project targets .NET 8 / RhinoCommon 8.27. The November 12 local build was compiled and tested in Mac Rhino 8 running .NET 10.0.8. Do not assume this binary works in an older runtime or on an untested platform; rebuild against the target runtime when needed.

## Packages and installation

- **Pika repository:** the full development source, documentation and build scripts.
- **Pika.gha:** the compiled plugin loaded by Grasshopper. Source edits alone do not update this file; rebuild and restart Rhino.
- **Test_Package_Mac_2026-11-02:** an earlier advisor-review snapshot containing only Select PV Panel, PV Geometry Generator and PV Candidate Layout. Its `PlugInSolarAdvisor.gha` is not the current full Pika plugin.
- **Pika-layout-inverter-20261112.zip:** the newer local build package with Pika.gha, Python helpers, documentation and a synthetic example. It is not automatically the same version as a published Package Manager release.

Keep Pika.gha and its Python helpers together. A Pika.ghlink points Grasshopper to the build folder. Close Rhino before replacing a loaded build; retain a backup and avoid loading two full Pika versions. Follow the INSTALL.txt accompanying the local package. See [local integration and build audit](docs/INTEGRATION-20261112.md) for the current checkout and installed-link state. [Installation documentation](docs/INSTALLATION.md) also describes the earlier distribution setup.

## Legacy compatibility

Hidden PV Solar Conditions / PV Solar Exposure / PV Electricity components remain for older GH definitions. Only that older Solar Conditions path invokes Radiance `gendaymtx` and Ladybug sky-patch definitions. These are **legacy-only dependencies**, not requirements for the current energy workflow. Its [historical workflow documentation](docs/SOLAR_WORKFLOW.md) is retained for old files.

The old Select Inverter and PV Electrical Config identities are also retained. Place their new toolbar versions to use the new ports and multi-input inverter workflow. Compatibility code has not been deleted merely to simplify the README.

## Modeling boundaries and validation

This is a preliminary simulation tool, not an installation design certificate. Current AC simulation supports one panel per independent microinverter MPPT. Shared-string mismatch, bypass-diode behavior, detailed time-varying electrical constraints, battery sizing, household demand and grid approval are outside this workflow. Product screening is at STC; temperature extremes and manufacturer-specific behavior require further checks. Unknown partial-input operation and efficiency proxies are reported explicitly.

The November 12 validation passed 138 layout/inverter checks and 43 geometry checks. These cover data identity, strict threshold behavior, snapshot persistence, connection rejection, clipping, energy bookkeeping and comparison invalidation. They do not establish field accuracy. Run [the focused check runner](scripts/run_layout_inverter_checks.py) in Rhino Python 3 with Grasshopper started. The synthetic test fixtures are not measured or annual validation datasets.

## Repository map

- `src/Pika/`: component implementations, calculation engines, typed data, catalog and UI.
- `python/`: weather bridge and retained legacy sky backend.
- `scripts/`: setup, build and check runners.
- `docs/`: workflow descriptions and validation history.
- `tests/`: source checks and fixtures.
- `build/`, `dist/`, `.venv/`: local generated outputs/environments; ignored by Git.

A project license has not been selected here; public source availability alone does not establish reuse permissions.

## Snapshot and generation graph update

See [capture controls, panel AC data and PV Generation Graph](docs/GENERATION-GRAPH.md) for installation and usage. Restart Rhino and place new component instances to use the updated ports.
