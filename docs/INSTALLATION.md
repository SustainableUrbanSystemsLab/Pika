# Installation and templates

## Local research/development plugin

1. Build using [the development instructions](DEVELOPMENT.md).
2. Keep the output at `build/grasshopper/`. That location is also used to find the repository root and optional `.venv` environment.
3. For the Mac setup, `scripts/build_plugin.sh` writes a library link into Grasshopper's components folder. If using `scripts/build_in_rhino.py`, either retain the existing link to this output folder or create a local `.ghlink` pointing to it in your Grasshopper components folder.
4. Quit and restart Rhino after replacing a loaded plugin.
5. Place the **Pika Templates** component and insert a workflow (see below).

Do not install two copies of the main `PlugInSolar.gha`. The separate advisor review library has different IDs an## Templates

Earlier example `.gh` files were removed because they used components that are now legacy. Instead, place **Pika Templates** (Pika → 01 Inputs), click *Pick template…* and insert one of:

- **PV Layout**: Select PV Panel → Build PV Panel → PV Candidate Layout, with sliders and instructions.
- **PV Generation · through DC**: layout → PV Weather → PV Energy Calculator → exposure map and Results Viewer. Supply an EPW file, then switch DC Run on.
- **Full Energy & Bill**: layout and DC → inverter configuration → AC → household balance → bill.

Tick *Include example mounting surface* to get a 6 × 4 m roof converted to the document units. Templates insert below existing canvas content, and one Undo removes them.

All distance inputs are meters regardless of Rhino units. Right-click Candidate Layout to Flip direction or rotate the grid. Its regular arrangement checks physical fit and collisions, not solar performance.

FLOW.md) before interpreting results.

## Troubleshooting

- Missing components: rebuild/restart and check the actual library load error. Insert a current template rather than reusing old legacy definitions.
- Wrong geometry scale: distance inputs are meters regardless of Rhino model units; set model units before inserting the example surface.
- No panels: inspect Report, direction/Flip, panel dimensions, setback and obstacles.
- Missing Python/sky dependencies: only the experimental solar preparation requires them; geometry components remain independent.
- The removed legacy layout, exposure and original Python component set are not in the new build. Old definitions containing those removed components may need manual migration. The full pre-cleanup backup preserves the previous files/build.
