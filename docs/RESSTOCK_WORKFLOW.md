# ResStock Select and Load

This implementation adds two C# components in **Pika → 05 Household Energy**. It does not implement grid rules, energy balance or billing yet.

## Supported data

- ResStock **2025 Release 1 / AMY2018 / baseline (upgrade 0)**.
- **Georgia**, individual dwelling models, not real addresses.
- Successful records with `in.has_pv=No` and `in.battery=None` only.
- The release/weather/scenario are pinned and displayed, not editable unsupported dropdowns.
- Data source: https://resstock.nlr.gov/datasets
- Release root: https://oedi-data-lake.s3.amazonaws.com/nrel-pds-building-stock/end-use-load-profiles-for-us-building-stock/2025/resstock_amy2018_release_1/

## Select

Place **Pika ResStock Select**. Click **Prepare household catalog…**. The download and parsing run in the background. Once Status says ready, click **Choose household…**.

The chooser filters county, dwelling type, floor-area category, heating system, vintage, cooling and water-heating fuel. Options and counts come from matching catalog records. Area labels can use m² or ft²; filtering retains the original category. Incompatible selections remain visible with zero matches instead of silently changing. Select one or several rows and choose **Use selected households**. Existing selections are saved in the GH document together with a snapshot of the selected metadata and source hash; reopening can restore those selections without fetching the catalog.

Inputs:

| Input | Behavior |
|---|---|
| ModelIDs | Optional exact IDs override the chooser selection. IDs must exist in the eligible catalog. |
| CatalogPath | Optional CSV, TSV, ordinary gzip CSV, or the published TAR-in-gzip CSV. Must use the supported baseline schema/year. Refresh after editing a file in place. |
| Refresh | False→true reloads the local file or redownloads the official catalog. Right-click Refresh catalog also works. |

Outputs: **Models**, **Summary**, **MatchCount**, **Status**. MatchCount describes saved filters, while explicit IDs override the chosen models. A supplied local file's release provenance is the user's responsibility; its schema, state, scenario and simulation year are checked.

The official `GA_upgrade0.csv.gz` contains a TAR archive, despite its filename. The loader streams the CSV member directly without extracting archive paths. Large source files are not embedded in the GH document or plugin package.

## Load

Connect Models to **Pika ResStock Load**. Click **Load profiles / retry**, or set Load=True. Use a text Panel containing `Hourly` (default) or `Native` for Resolution. Offline=True requires existing cached profile files. Data is retrieved once per input configuration; changing PV geometry does not redownload it. Set Load=False when automatic retrieval after model changes is not desired.

Outputs, with one branch `{i}` per selected household:

| Output | Meaning |
|---|---|
| Profile | Structured `ResStockProfileData`, retaining model identity, weather, timestamps, interval length, energy and provenance. |
| Demand | kWh **per interval**, not kW. |
| Time | ISO interval-end timestamps with explicit fixed `-05:00` offset. |
| AnnualDemand | Full-year energy sum in kWh. |
| Metadata | JSON source/model/units/time information, for inspection. |
| Status | Loading/error state and interpretation notes. |

Read column `out.electricity.total.energy_consumption..kwh`, never the net-electricity column. Verify the `bldg_id` column against the selected model. Require exactly 35,040 consecutive 15-minute interval ends from 2018-01-01 00:15 through 2019-01-01 00:00. Missing, duplicate, nonfinite, negative, or wrong-year data is rejected, not filled with zero. Hourly output sums each four intervals into 8,760 values. Annual totals differing from metadata by more than max(1 kWh, 0.5%) are reported in Status.

Source timestamps are fixed EST; no DST conversion or machine-local-time conversion occurs. Selecting another EPW does **not** recalculate demand. No ResStock stock weights are applied to household demand.

The pinned Parquet.Net reader cannot decode DELTA_BINARY_PACKED directly into DateTime. Pika reads the physical INT64 timestamp column and converts its declared millisecond/microsecond/nanosecond unit. A small synthetic Zstd/delta-encoded multi-row-group fixture and a public real profile verify this path.

## Cache and failure recovery

Default cache: `Environment.SpecialFolder.LocalApplicationData/Pika/ResStock/2025-amy2018-r1` (platform-specific). The official catalog is `GA_upgrade0.csv.gz`; profiles are `profiles/<ID>-0.parquet`.

Downloads use per-file locks, cancellation, temporary `.part` files and atomic replacement after transfer completion. Offline mode does not request network data. Right-click **Cancel / reset pending request** suspends the request; click the action button to retry. Closing/removing components cancels pending work. If a cached source is corrupt, remove only that source file from the cache and retry; metadata can also be refreshed from the component. Previously selected metadata is retained in saved projects until explicitly reloaded.

Network access to the public OEDI S3 host is required for first downloads. No AWS credentials or paid query service is required.

## Building

The project references Parquet.Net 5.2.0 and copies its runtime dependencies. Keep all generated dependency DLLs and `runtimes/` beside the `.gha`; do not distribute Pika.gha alone.

SDK build uses NuGet. The existing SDK-free Rhino build first requires:

```sh
python3 scripts/restore_resstock_dependencies.py
```

Then run `scripts/build_in_rhino.py` using the established Rhino workflow. The restore helper places pinned packages in ignored `build/resstock-dependencies/`; no Python dependency is needed by the ResStock components at runtime.

The installed Rhino's WinForms assemblies currently require .NET 10 while the existing project defaults to net8.0. The local validation build uses `scripts/build_resstock_local.py` against installed Rhino runtime assemblies without changing the project target or installed plugin. That binary is for the tested Mac Rhino/.NET 10 environment, not a claim of .NET 8 or Windows binary compatibility.

## Checks

Portable data tests (requires a .NET 8 SDK):

```sh
dotnet run --project tests/ResStock/ResStock.Checks.csproj
```

Optional real-data checks accept a folder containing the public Georgia archive named `GA.csv.gz` and model profile `100010-0.parquet`:

```sh
dotnet run --project tests/ResStock/ResStock.Checks.csproj -- /path/to/research-files
```

Live Rhino checks are available in `scripts/run_resstock_checks_in_rhino.py` (requires the two research files above). They use an isolated GH document and an Eto timer, so the UI thread never waits synchronously on asynchronous I/O. See RESSTOCK_VALIDATION.md for completed checks and remaining manual release QA.
