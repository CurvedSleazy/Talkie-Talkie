# Personal VI prototype

A lightweight Windows information VI. It opens as an always-on-top overlay in the upper-right corner displaying **VI active!**. Click the banner to access:

- named timers with spoken completion alerts;
- current weather for a chosen city;
- configurable automatic spoken weather updates (enabled every 30 minutes by default);
- three current BBC World headlines;
- system-drive free space and uptime;
- mute, collapse, and exit controls.

## Run

Launch `dist\PersonalVI.exe`. No installer or administrator rights are required.

## Build

From Windows PowerShell:

```powershell
.\build.ps1
```

The build uses the C# compiler included with Windows .NET Framework.

## Security boundary

The prototype has no command shell, file editor, delete/rename operation, browser automation, microphone, or arbitrary tool interface. It reads only basic system-drive statistics. Weather and news are fetched over HTTPS from `wttr.in` and BBC RSS respectively.

Its only file write is private application state at `%LOCALAPPDATA%\PersonalVI\settings.txt`. It does not enumerate or alter user documents. Timers currently remain in memory and end when the application exits.

The **AUTO** checkbox controls recurring weather announcements. The adjacent number is the interval in minutes, from 5 minutes to 24 hours. Changes are saved automatically.

This is an application-level boundary, not an OS sandbox. A future version can run its data broker under a dedicated restricted Windows identity for defense in depth.
