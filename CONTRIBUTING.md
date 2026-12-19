# Contributing

Thank you for helping improve RefineryLab.

## Before opening an issue or pull request

- Do not include confidential plant, customer, personal, or real sample data.
- For a calculation or decision-rule change, include the source, units, assumptions, validity limits, and an example that can be independently checked.
- Do not reproduce copyrighted standards or controlled procedures. Link to the official source and provide only a concise, original summary.
- Preserve the application's offline behavior and its boundary against process control, product release, and chemical dosing instructions.

## Local build

Use the .NET 10 SDK on Windows:

```powershell
dotnet build .\RefineryLab.Desktop\RefineryLab.Desktop.csproj -c Release
```

Changes to a calculation or conformance rule should receive review from someone familiar with the applicable method and laboratory quality system before operational use.
