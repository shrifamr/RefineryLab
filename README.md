# RefineryLab

**English-language Windows desktop application for petroleum laboratory workflows and refinery quality decision support.**

RefineryLab helps a laboratory chemist organize the path from sample receipt to test selection, result entry, specification comparison, and documented follow-up. It is an offline-first WPF application built with C# and .NET 10. It is not a browser app, LIMS replacement, process-control system, or substitute for controlled laboratory methods.

## What it does

- Registers petroleum samples with a unique ID, sample type, source/stream, purpose, collection date, analyst, and notes.
- Recommends an editable test panel for crude, gasoline, diesel, jet fuel/kerosene, lubricants, and residual fuel.
- Maintains a method library with purpose, measurement principle, high-level lab workflow, interpretation limits, and follow-up prompts.
- Records numeric results and user-entered minimum/maximum specification limits for each test property.
- Manages versioned specification profiles and snapshots their limits into each sample at intake, so later profile edits do not rewrite old sample records.
- Captures analyst, instrument ID, method revision, completion time, and a sample-level review history.
- Calculates a transparent status: pending, in progress, specification required, pass against entered limits, or outside an entered limit.
- Provides calculators for API gravity / specific gravity, acid number, capillary viscosity, mass balance, and a sulfur mass-blend screening estimate.
- Builds rule-based next-step prompts for common failed or incomplete results.
- Presents a structured nonconformance plan: verify sample and method, confirm the result under the quality procedure, investigate test-specific contributors, review approved improvement options with qualified personnel, and retest before disposition.
- Calculates replicate mean, sample standard deviation, and relative standard deviation for laboratory QC review.
- Records peer reviewer, review notes, timestamp, and review history; result edits invalidate the review timestamp.
- Exports all sample results to one spreadsheet-ready CSV file.
- Creates SHA-256 integrity-checked workspace backups and verifies them on import. Older schema-version 1 backups remain importable.
- Autosaves valid edits locally, validates numeric entry and specification ranges, and recovers from a rolling backup when the primary local data file is unreadable.
- Exports an individual sample to CSV or JSON, or the complete workspace (samples and specification profiles) to JSON; validates and imports workspace backups with a safety copy of existing data.
- Includes a GitHub Actions matrix that publishes separate self-contained Windows x64, ARM64, and x86 executable artifacts. Tag a release `v*` to attach the three architecture-named EXEs and a SHA-256 checksum file to a GitHub Release.

## Professional workflow capabilities

1. English user interface, dialogs, method summaries, exports, and documentation.
2. Sample intake with source, purpose, collection date, analyst, and an editable suggested test plan.
3. Versioned specification profiles with a fixed per-sample snapshot and effective date.
4. Method briefs with purpose, principle, high-level steps, cautions, and test-specific follow-up prompts.
5. Rule-based conformance evaluation with explicit missing-limit and invalid-range states.
6. Step-by-step, test-specific nonconformance guidance and a clear review boundary.
7. Transparent API/SG, TAN, viscosity, material-balance, and sulfur screening calculations.
8. Replicate statistics plus peer-review records invalidated by result edits.
9. Individual CSV/JSON export, batch CSV export, and integrity-checked workspace backup and restore.
10. Offline local storage, atomic saves, rolling recovery copies, and standalone Windows builds for three CPU architectures.

## Technology

- C# / WPF
- .NET 10 LTS
- JSON local storage under `%LOCALAPPDATA%\RefineryLab\`
- No backend, database server, telemetry, or network calls from the application

## Build and publish

For development, install the .NET 10 SDK and a Windows desktop development environment. From the repository root:

```powershell
dotnet restore .\RefineryLab.Desktop\RefineryLab.Desktop.csproj
dotnet build .\RefineryLab.Desktop\RefineryLab.Desktop.csproj -c Release
dotnet publish .\RefineryLab.Desktop\RefineryLab.Desktop.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o .\artifacts\win-x64
```

The standalone executable is `artifacts\win-x64\RefineryLab.exe`. It includes the .NET runtime for Windows x64; the single-file publish may extract native runtime components to a temporary directory when launched. CI also publishes `RefineryLab-win-arm64.exe` and `RefineryLab-win-x86.exe`. Each executable is for its stated Windows architecture; one EXE cannot run on every CPU architecture or on macOS/Linux. End users do not need to install the .NET runtime. Keep `bin/`, `obj/`, and release artifacts out of ordinary source commits; publish the executable as a GitHub Release asset.

## Data and privacy

The application stores sample records and specification profiles on the current Windows user profile under `%LOCALAPPDATA%\RefineryLab\` and keeps rolling `.bak` copies on save. For a portable or isolated workspace, set `REFINERYLAB_DATA_DIR` to a folder before launching. It does not upload those records. Exported backups may contain confidential plant or customer information; protect them according to your organization’s information-handling rules.

## Decision boundaries

RefineryLab is a **rule-based laboratory workflow assistant**, not an AI process engineer. It does not connect to plant control systems, calculate unit setpoints, approve products, select a chemical additive, or produce a chemical dosing recipe. A status of “pass” means only that the entered result is within the limits manually entered by the user. The application never supplies universal default product limits.

Method briefs are summaries, not full test procedures. Use the current controlled ASTM/ISO method and the laboratory’s SOP, applicable SDS, validated instruments, quality system, and authorized review process. Before any real refinery deployment, validate calculations and decision rules against the organization’s procedures, define roles and audit requirements, and complete a formal software quality and safety review.

### Built-in calculation notes

- API gravity: `°API = 141.5 / SG(60°F/60°F) − 131.5`.
- Total acid number: `TAN = (A − B) × N × 56.1 / W`, where `A` and `B` are titration and blank volumes in mL, `N` is KOH normality in eq/L, and `W` is sample mass in g.
- Capillary viscosity: `ν = C × t`; dynamic viscosity is estimated as `μ = ρ × ν` when density is provided in g/mL.
- Material balance uses mass inputs and outputs; the difference is an unaccounted balance term, not proof of process loss.
- Sulfur blend screening uses a mass-weighted ideal balance. It is not valid as an operational blend recipe and does not model volume change, nonlinear interactions, or process constraints.

## Method references

The method IDs in the application are illustrative starting points. Confirm the active revision and applicability for the specific matrix and product specification.

- Density/API: [ASTM D4052](https://store.astm.org/standards/d4052), [ASTM D5002](https://store.astm.org/d5002-19.html)
- Crude salts: [ASTM D3230](https://store.astm.org/d3230-19.html)
- Sulfur: [ASTM D4294](https://store.astm.org/d4294-21.html)
- Kinematic viscosity: [ASTM D445](https://store.astm.org/standards/d445)
- Vapor pressure: [ASTM D5191](https://store.astm.org/d5191-22.html)
- Flash point: [ASTM D93](https://store.astm.org/standards/d93)
- Pour point: [ASTM D97](https://store.astm.org/d0097-17b.html)
- Water separability: [ASTM D1401](https://store.astm.org/standards/d1401)
- Aniline point: [ASTM D611](https://store.astm.org/standards/d611)
- Cetane number: [ASTM D613](https://store.astm.org/d0613-25a.html)
- Aviation fuel freezing point: [ASTM D2386](https://store.astm.org/standards/d2386)

## Contributing

Issues and pull requests are welcome for corrections, additional validated method summaries, accessibility improvements, and reproducible calculation examples. Please do not submit confidential plant data. Any change to a decision rule or calculation should include its source, units, assumptions, boundary conditions, and a reviewer familiar with the method. See [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md).

## License

MIT. See [LICENSE](LICENSE).
