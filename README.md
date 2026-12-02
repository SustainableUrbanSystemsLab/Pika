# Pika

[![Yak Release](https://github.com/SustainableUrbanSystemsLab/Pika/actions/workflows/yak-release.yml/badge.svg?branch=pre-release)](https://github.com/SustainableUrbanSystemsLab/Pika/actions/workflows/yak-release.yml)
[![Version](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fyak.rhino3d.com%2Fpackages%2FPika&query=%24.version&label=version&color=blue)](https://github.com/SustainableUrbanSystemsLab/Pika/releases)
[![Yak](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fyak.rhino3d.com%2Fpackages%2FPika&query=%24.version&suffix=%20&logo=Rhinoceros&label=Yak)](https://rhinopackages.github.io/?search=Pika&sort=2&p=Pika)
[![Yak beta](https://img.shields.io/badge/dynamic/regex?url=https%3A%2F%2Fyak.rhino3d.com%2Fversions%2FPika&search=%22version%22%3A%22%28%5B%5E%22%5D*-%5B%5E%22%5D*%29%22&replace=%241&logo=Rhinoceros&label=Yak%20beta&color=orange)](https://rhinopackages.github.io/?search=Pika&sort=2&p=Pika)
[![Downloads](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fyak.rhino3d.com%2Fpackages%2FPika&query=%24.download_count&label=downloads&color=brightgreen)](https://yak.rhino3d.com/packages/Pika)

Rhino 8 / Grasshopper components for building-mounted PV: choose a panel, lay it out on a roof or façade, calculate shading-aware solar exposure and DC energy, size inverters and AC output, and compare a household's electricity use and bill before and after PV.

## Install

Rhino 8.27+ for Mac → **Package Manager** → search **Pika** (tick *Include pre-releases*). Restart Rhino; the components appear under the **Pika** tab in Grasshopper.

## Start here

Place **Pika Templates** (Pika → 01 Inputs), click *Pick template…* and insert a connected, editable workflow:

| Template | What it builds |
|---|---|
| PV Layout | Select PV Panel → Build PV Panel → PV Candidate Layout, with sliders and an optional 6 × 4 m example roof |
| PV Generation · through DC | Layout → Weather → PV DC Energy → Exposure Map + Results Viewer. Supply an EPW file, then switch Run on |
| Full Energy & Bill | Layout + DC → inverter → AC → household energy balance → electricity bill, all in one Results Viewer |

Templates replace the earlier example `.gh` files. More detail: [layout & inverter workflow](docs/LAYOUT_INVERTER_WORKFLOW.md), [household workflow](docs/HOUSEHOLD_WORKFLOW.md), [DC / AC workflow](docs/DC-AC-workflow.md).

## Components (20)

| Tab | Component | Purpose |
|---|---|---|
| 01 Inputs | Pika Templates | Insert ready-made, connected workflows |
| 01 Inputs | Pika Select PV Panel | Catalog or custom module: dimensions and electrical specifications |
| 01 Inputs | Pika Weather | Hourly EPW weather and sun positions for the selected period |
| 01 Inputs | Pika Select Inverter | Catalog or custom inverter; preliminary module compatibility screening |
| 02 Geometry | Pika Build PV Panel | Panel geometry from dimensions |
| 02 Geometry | Pika PV Candidate Layout | Place panels on a planar mounting surface with tilt, gaps, setback and collision checks |
| 02 Geometry | Pika Select PV Layout | Keep panels above an energy threshold or exclude by ID; original IDs and filtered DC data preserved |
| 02 Geometry | Pika PV Layout Snapshot | Capture a layout + module specs that survive disconnecting inputs and reopening the file |
| 03 PV Generation | Pika PV DC Energy | Shaded solar exposure and hourly DC generation from weather and a layout |
| 03 PV Generation | Pika PV Loss Assumptions | Soiling, DC wiring and AC wiring losses shared by DC and AC calculations |
| 03 PV Generation | Pika PV Electrical Config | Assign panels to inverters and MPPT channels, with checks |
| 03 PV Generation | Pika PV AC Energy | Inverter conversion, clipping, staged losses and delivered AC energy |
| 03 PV Generation | Pika Compare Inverters | Compare inverter products on the same DC data and losses; pick a candidate |
| 04 Household Energy | Pika Select ResStock Household | Choose representative ResStock households (Georgia, 2025 AMY2018 baseline) |
| 04 Household Energy | Pika Load ResStock Profile | Download and cache hourly household electricity profiles |
| 04 Household Energy | Pika Grid Rules | Pricing / net-metering configuration per state (EIA average prices; editable research rules, not verified legislation) |
| 04 Household Energy | Pika Energy Balance | Hourly household load vs. PV AC (no battery): self-use, surplus, grid import |
| 04 Household Energy | Pika Electricity Bill | Before/after electricity cost from the energy balance and tariff |
| 05 Visualization | Pika PV Exposure Map | Colour panels or grid cells by irradiation |
| 05 Visualization | Pika Results Viewer | Interactive viewer for DC, AC, household balance and bill results, with PNG export |

Older definitions still open: previous component versions are kept as hidden legacy components. Place new instances to use the new ports.

## Main workflow

1. **Layout** — Select PV Panel → Build PV Panel → PV Candidate Layout on your roof/façade surface.
2. **DC** — Weather + layout + module specs → PV DC Energy. Solar Exposure Results → PV Exposure Map; DC Results → Select PV Layout or the AC step. Select PV Layout filters existing results and does not recalculate shading; re-run DC when removing panels changes shading. Use PV Layout Snapshot to freeze a chosen layout.
3. **AC** — Select Inverter + layout/module specs → PV Electrical Config → PV AC Energy (with the same PV Loss Assumptions). Or use Compare Inverters and select a candidate.
4. **Household** — Select ResStock Household → Load ResStock Profile; with AC results → Energy Balance; with Grid Rules → Electricity Bill.
5. **Review** — connect any results to Results Viewer.

## Requirements and calculation method

The **Weather → PV DC Energy → PV AC Energy** workflow does **not require Radiance, Ladybug or Eddy3D**.

- Geometry, shading and electrical calculations run in Rhino/Grasshopper.
- Pika Weather uses an external Python interpreter with [requirements-solar.txt](requirements-solar.txt), including pvlib for EPW parsing and sun positions. See [development setup](docs/DEVELOPMENT.md) and [deployment notes](docs/RELEASING.md).
- Direct sunlight obstruction is tested with Rhino mesh rays. Diffuse sky is isotropic and ground reflection is uniform; both assume unobstructed views. This is not a Radiance light-transport simulation.
- DC uses a PVWatts-style model and Faiman temperature estimate. AC uses a generic PVWatts part-load curve, physical-inverter output limits and explicit wiring losses.

## Building from source

The project targets .NET 8 / RhinoCommon 8.27 (Rhino 8 for Mac). See [development setup](docs/DEVELOPMENT.md) to build locally and [releasing](docs/RELEASING.md) for how Yak versions are published. Avoid loading a local build and the Package Manager version at the same time.

## Legacy compatibility

Hidden PV Solar Conditions / PV Solar Exposure / PV Electricity components remain for older GH definitions. Only that older Solar Conditions path invokes Radiance `gendaymtx` and Ladybug sky-patch definitions. These are **legacy-only dependencies**, not requirements for the current energy workflow. Its [historical workflow documentation](docs/SOLAR_WORKFLOW.md) is retained for old files.

Earlier versions of Select Inverter, PV Electrical Config, Select PV Layout, PV Layout Snapshot and the AC/DC calculators are also retained as hidden components. Place the new toolbar versions to use the new ports.

## Modeling boundaries and validation

This is a preliminary simulation tool, not an installation design certificate. Current AC simulation supports one panel per independent microinverter MPPT. Shared-string mismatch, bypass-diode behavior, detailed time-varying electrical constraints, battery sizing and grid approval are outside this workflow. Household results use representative ResStock profiles and simplified flat tariffs, not a specific home's metered data or a verified utility rate. Product screening is at STC; temperature extremes and manufacturer-specific behavior require further checks. Unknown partial-input operation and efficiency proxies are reported explicitly.

The November 12 validation passed 138 layout/inverter checks and 43 geometry checks. These cover data identity, strict threshold behavior, snapshot persistence, connection rejection, clipping, energy bookkeeping and comparison invalidation. They do not establish field accuracy. Run [the focused check runner](scripts/run_layout_inverter_checks.py) in Rhino Python 3 with Grasshopper started. The synthetic test fixtures are not measured or annual validation datasets.

## Repository map

- `src/Pika/`: component implementations, calculation engines, typed data, catalog and UI.
- `python/`: weather bridge and retained legacy sky backend.
- `scripts/`: setup, build and check runners.
- `docs/`: workflow descriptions and validation history.
- `tests/`: source checks and fixtures.
- `build/`, `dist/`, `.venv/`: local generated outputs/environments; ignored by Git.

A project license has not been selected here; public source availability alone does not establish reuse permissions.
