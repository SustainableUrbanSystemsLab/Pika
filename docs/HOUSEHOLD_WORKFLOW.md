# Household energy and billing workflow

Four C# components extend ResStock Select/Load. All are in **Pika → 05 Household Energy**. No batteries are modeled.

## Connections

1. ResStock Select → ResStock Load **Profile** → Energy Balance **Demand**.
2. PV AC Calculator **AC Results** (new final output) → Energy Balance **PV_AC**.
3. Grid Rules **GridRules** → Energy Balance **GridRules**.
4. Energy Balance **Report** → Hourly Balance **Report** and Bill Calculator **EnergyReport**.
5. Grid Rules **Tariff** → Bill Calculator **LocalTariff**.

The existing five AC Calculator ports retain their indices. AC Results carries hourly AC power, time and weather provenance after inverter and electrical losses; Energy Balance converts W × hours / 1000 to kWh and does not apply these losses again.

## Grid Rules

Inputs: optional **PolicyFile** CSV path, optional **ConfigID** exact row ID, **Reload** boolean (false-to-true reload).
Outputs: **GridRules**, **Tariff**, **Info**, **Status**.

Click **Browse states & electricity policies…** to open the table. State and text filters show available records. Select a row, then edit export mode, control capability, export limit, purchase/export prices in cents/kWh, before/after monthly fixed charges in dollars, and optional scenario date. Blank rates remain unknown; use explicit zero where appropriate. Overrides are labeled user assumptions. ConfigID overrides the chooser; disconnect it to edit interactively. Selection snapshots persist in the GH document. Reload intentionally replaces the saved choice with the CSV record and discards overrides.

Bundled records contain only two Georgia research scenarios: assumed controlled zero export and assumed unrestricted export. They do **not** represent Georgia legislation, utility approval or actual prices. There is no automatic legal/tariff service or update scheduler. A state alone does not determine a customer's utility tariff, eligibility or export permission; custom records must describe their utility/program scope. Verified records require a source, review date and effective start, but Pika does not independently verify their contents.

**Info** includes information upload date, review date, effective dates, source, version, scope and values. Upload date is the source record's publication/upload date, not the date a GH file was opened. Preserve it when copying a record. An optional scenario date applies today's chosen rules/prices to historical weather without implying that those prices applied in the weather year. Blank scenario date checks validity against the analysis dates.

### CSV schema

Use `src/Pika/Assets/grid-rules.csv` as the template. UTF-8, comma separated, quoted cells supported. Each config_id must be unique. A local CSV replaces the bundled catalog.

| Column | Meaning / choices |
|---|---|
| config_id, version | Stable row identifier and revision |
| state, name, scope | State abbreviation, display name, utility/program/customer applicability |
| export_mode | `unrestricted`, `limited`, `zero_export` |
| export_limit_kw | Required nonnegative kW for `limited` |
| control_basis | `unknown`, `assumed`, `confirmed`; limited/zero needs assumed or confirmed |
| billing_method | Only `flat_buy_sell` currently supported |
| import_rate, export_rate | USD/kWh in CSV (chooser displays cents/kWh); blank = unknown |
| fixed_charge_before, fixed_charge_after | USD/month, blank = unknown |
| basis | `verified`, `state_average`, `user_assumption` |
| effective_from, effective_to | Optional YYYY-MM-DD; inclusive end date; start required for verified |
| source | Source URL/citation; required for verified |
| reviewed_date | YYYY-MM-DD; required for verified |
| uploaded_date | Required YYYY-MM-DD |
| scenario_date | Optional column/value, YYYY-MM-DD valuation date |

Replacing the CSV does not silently alter an existing selection; use Reload. Version records when values change. This release does not combine several tariff versions within one bill; analyze periods separately where needed.

## Energy Balance

Inputs: **Demand**, **PV_AC**, **GridRules**, optional **Period**.
Outputs: **Report** (all energy totals and hourly records), **Ratios**, **Monthly**, **Status**.

Period format: `2018-01-01T00:00:00-05:00/2018-02-01T00:00:00-05:00`. End is exclusive; use whole-hour boundaries. Blank chooses shared coverage and flags a truncated demand period.

ResStock interval ends are converted to interval starts in fixed EST (UTC−05:00); complete native quarter-hours are summed to hours. AC timestamps carry explicit offsets. Exact matching uses actual instants, never list position. Missing hours, duplicate timestamps, changing offsets and negative/nonfinite energies are rejected.

Right-click options, off by default:

- **Allow mixed/unknown weather (reference scenario)**: acknowledge that imported demand was not resimulated for the PV EPW. Current adapters cannot independently prove identical weather, so this explicit acceptance is required.
- **Map PV year by month/day/hour (explicit scenario)**: pair different reference years using the demand's fixed offset. Requires mixed-weather acceptance. Multiple PV years and missing calendar hours, including leap-day gaps, are rejected.

For each hour, let L = demand kWh and G = available AC PV kWh:

- Direct PV use U = min(L,G).
- Grid import I = max(L−G,0).
- Surplus S = max(G−L,0).
- Export E = S for unrestricted; 0 for zero export; min(S, export limit kW × 1 hour) for limited.
- Curtailment C = S−E; delivered PV = G−C.
- Balance = G−L (positive surplus, negative deficit).

Conservation checks: L=U+I and G=U+E+C. Export limitation assumes an effective controller that curtails surplus; it does not imply a household without a controller automatically achieves zero export. Hourly averages cannot establish instantaneous compliance or exact subhourly self-consumption.

Monthly/period ratios use sums, never averages of hourly percentages:

- Self-sufficiency = 100 × sum(U)/sum(L).
- PV self-consumption = 100 × sum(U)/sum(G−C).
- PV/demand = 100 × sum(G−C)/sum(L).
- Curtailed share = 100 × sum(C)/sum(G).

Zero denominator gives N/A. Delivered and available PV are both reported so curtailment does not conceal lost generation. Monthly records expose ratios and identify partial months. No weighting or multiplication by ResStock national sample weights occurs: each selected model is one dwelling scenario.

## Hourly Balance

Inputs: **Report**, optional **ViewPeriod** within its coverage.
Outputs: **HourlyReport**, **Time**, **SelfSufficiency**, **Import**, **Export**, **SurplusPV**, **Balance**, **Status**.

Extracts the same calculation, avoiding disagreement with annual/monthly totals. Time is interval start with offset. Energies are kWh per hour, self-sufficiency is percent or N/A. HourlyReport also retains available/delivered PV, direct use and curtailment.

## Bill Calculator

Inputs: **EnergyReport**, **LocalTariff**.
Outputs: **BillReport**, **MonthlyBills**, **Status**.

For each complete calendar month:

- Before PV = sum(L) × import rate + fixed charge before.
- After PV = sum(I) × import rate − sum(E) × export rate + fixed charge after.
- Savings = before − after.

Both monthly fixed charges and purchase rate must be explicit, including zero. Export rate is required if exports occur. For partial months, energy charges are reported, but nonzero monthly fixed charges and associated total bills/savings are N/A rather than silently prorated. Explicit zero fixed charges permit a partial-period energy-cost estimate. Tariff state must match the energy report; different config/version is labeled a pricing scenario.

Initial scope is flat buy/sell pricing with uncapped export credits. No TOU, tiers, monthly/annual net-metering banking, minimum bills, taxes, riders, financing, incentives or capital costs. Negative post-PV costs are modeled credits, not promised payments. The component rejects unsupported billing methods instead of approximating them silently.

## Validation and packaging

Portable tests: `dotnet run --project tests/Household/Household.Checks.csproj`.
Live isolated Grasshopper checks: `scripts/run_household_checks_in_rhino.py`.
The local package targets the installed Mac Rhino runtime; see HOUSEHOLD_VALIDATION.md for actual results and limitations.
