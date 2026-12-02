# Personal catalogs and EIA prices — Mac release

Select PV Panel and Select Inverter now use **Pick product…**. Choose a built-in product or a personal record, edit the populated fields, then Confirm. Only required fields carry `*`. **Add custom model…** opens a draft editor. Confirm applies a snapshot to the component; **Save to My Library on Confirm** also saves it for future documents. Cancel does not save a product/rule. Editing a built-in creates a personal copy; existing document snapshots are independent of subsequent library updates.

New components show Remaining Capacity (panel) or Module Specifications (inverter). Right-click **Advanced inputs** to reveal specification overrides. Existing GH files retain their inputs, parameter identities, and wires. Inputs with wires or edited values cannot be hidden. An external Product ID controls product selection; external rating inputs override the selected snapshot. Overridden fields in the editor show the external value and are locked. To edit them in the dialog, disconnect/clear the external input. Remaining Capacity is an analysis assumption, not a catalog rating. Legacy Custom mode still requires its original fields.

The personal library is JSON under `~/Library/Application Support/Pika/MyLibrary/library-v1.json`. Writes replace the file atomically; malformed files are preserved and reported. Back up this folder to transfer personal records. Selection snapshots travel inside GH files, so recipients do not need the originating personal library.

## Grid Rules and prices

The existing CSV format remains supported by PolicyFile. The bundled choices cover 50 states, DC and a US reference, each with zero-export and unrestricted-export **research scenarios**. They do not certify state law, utility permission, plug-in eligibility or export compensation. EIA does not provide those rules. User rules retain scope, source, evidence type, review date, applicability dates and upload date. Official-source records require a source, review date and effective start; this records provenance, not an independent verification.

**Use stored EIA price** applies the selected state's latest bundled/downloaded residential monthly average to the current draft. **EIA updates / API key…** downloads a complete 52-location snapshot. It does not modify saved component selections: apply the stored price and Confirm to change an analysis. A key is optional for calculation and required only to refresh through the UI. Keys can be used once or explicitly saved in macOS Keychain; keys are not written to GH documents, source code, CSV, price cache or personal libraries.

Prices are from the **U.S. Energy Information Administration (EIA)**, electricity retail-sales API, residential sector RES, monthly frequency. This source attribution does not imply EIA endorsement. The release snapshot is **2026-08**, Georgia **15.9 cents/kWh**. Price period and retrieval time are distinct from rule review/upload dates. One selected price is used as a flat reference rate across the analysis; this is not historical month-by-month billing or a utility tariff.

EIA average price is revenue divided by sales and already includes fixed-charge effects. Average mode adds **no separate fixed charge**; zero in those fields means no extra charge added, not that the utility has no service charge. Actual marginal PV bill savings may differ. Manual mode supports an energy-only import rate plus fixed charges and an export credit. Missing export compensation remains unknown. The Claude CSV is accepted as user-supplied research data; its EIA-average-plus-fixed-charge combination is rejected for billing until the user applies EIA mode or supplies a genuine energy-only rate. No unverified export payment is silently adopted as state-wide law.

Failed/incomplete/older API results retain the previous cache; corrupt caches fall back to the bundled snapshot. No internet connection or API key is required for bundled prices. Existing selected tariffs retain their saved values on reopening, including after a plugin update.

For a new release, run `python3 scripts/refresh_eia_snapshot.py` before building. Optionally supply `EIA_API_KEY` in the environment. The script validates complete residential monthly data and writes `src/Pika/Assets/eia-residential.json`, which both the project and local build embed. No credential goes into the distribution. API refresh is explicit, not an automatic background check.

## ResStock chooser

Controls are explicitly labeled filters. Floor-area ranges sort numerically with Any first and preserve their order when switching units. **Household income (% of AMI)** filters `in.area_median_income`, and the results table includes it. 100% refers to area **median**, not mean, income. Filters select existing simulated dwellings and do not recalculate demand. Older user catalogs without the AMI field still load, but cannot offer that income filter.

## Verification and limits

Validated on Rhino 8 for macOS with the installed runtime. Windows is not validated in this release; Keychain storage is Mac-specific. Existing 34 component IDs and serialized input identities were compared with the prior installed build. Isolated GH checks covered library round-trips, EIA parsing and cents-to-dollar conversion, input overrides, compact/expanded layouts, snapshot reopening, household billing, and generation workflows. Popup render/Confirm/Cancel and nested custom-rule/EIA dialogs were checked in Rhino. C# downloaded and cached 52 EIA prices using the public demonstration credential; no personal key was used in validation.
