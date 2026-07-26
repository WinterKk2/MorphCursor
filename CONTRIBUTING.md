# Contributing

[English](CONTRIBUTING.md) | [简体中文](CONTRIBUTING.zh-CN.md)

Before opening a large pull request, please start a discussion describing the
behavior, performance impact, compatibility impact, and recovery implications
of the change. Bug reports should include the Windows version, UI scale,
monitor layout, MorphCursor version, active preset, and reproduction steps.

## Local checks

```powershell
dotnet build MorphCursor.sln -c Release
dotnet run --project tests/MorphCursor.SmokeTests/MorphCursor.SmokeTests.csproj -c Release
dotnet src/MorphCursor.App/bin/Release/net8.0-windows/MorphCursor.dll `
  --headless-benchmark --metrics-output=artifacts/render-benchmark.json
```

Code that touches global input, cursor visibility, startup registration, or
process injection requires an explicit safety review. Process injection and
anti-cheat bypasses are outside the project scope.

Visual changes should include an updated preset preview or screenshot. Never
commit signing certificates, passwords, personal paths, or exported user
settings.
