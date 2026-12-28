# Support

[English](SUPPORT.md) | [简体中文](SUPPORT.zh-CN.md)

## When the app won't open

Extract the whole Windows x64 archive before running `MorphCursor.exe`. Include your app version, Windows version and OS build from `winver`, and what happens after you double-click. Redact personal paths and names from screenshots. Keep settings files and statistics private.

If the archive includes `StartupCheck.cmd`, double-click it and share the result code. The check reads your stable settings and tests DPI queries and offscreen rendering locally. It needs no administrator rights. If it passes, mention whether you see a tray icon, whether a second launch opens Settings, and any cursor recovery warnings.

## Other issues

Before opening an issue:

1. Exit older MorphCursor processes from the tray.
2. Reproduce with the latest release and a default preset.
3. Record Windows version, display scaling, monitor layout, active preset, and
   whether the target application uses a custom cursor.
4. Use `Ctrl+Alt+M` if the native cursor needs to be restored immediately.

Public issue reports must not contain credentials, private files, or personal
paths.
