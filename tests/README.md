# Current verification

Run `scripts/run_checks_in_rhino.py` in Rhino's Python 3 ScriptEditor after opening Grasshopper, with a document window open. The wired-solve checks need `RhinoDoc.ActiveDoc`; without it they fail with "component default solve has no errors".

| Check file | Coverage |
|---|---|
| LayoutInverterChecks.cs | Layout selection, identity, snapshot persistence, inverter assignment, comparison and AC energy accounting |
| GeometryChecks.cs | Dimensions, reference planes, normal/area, units and invalid inputs |
| ProductChecks.cs | Seven products, grouped data, overrides and custom module specifications |
| DropdownChecks.cs | Product-menu interaction, persistence and external override |
| CandidateLayoutChecks.cs | Current layout engine, collisions, unit conversions, persistence and connected workflow |
| SolarWorkflowChecks.cs | Current sky exposure, cell maps, sparse-hour integration, Electricity and output interfaces |
| test_solar_conditions.py | Backend validation and rejection of removed bridge operations |
| data/sky_fixture.json | Portable small sky fixture for C# tests |

Historical cleanup verification: **260 C# checks + 10 Python tests passed**.

The November 12 layout/inverter update recorded **137 layout/inverter checks + 43 geometry checks passed** on .NET 10.0.8. Run `scripts/run_layout_inverter_checks.py` in Rhino Python 3 with Grasshopper started to repeat this focused suite. These are separate validation records; the historical count is not a fresh full-suite result for the updated code.

Obsolete tests tied to removed component interfaces have been removed from the working repository; they remain in the pre-cleanup backup. No test depends on the developer's temporary staging directory.
