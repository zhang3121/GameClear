# Third-party notices

清场 GameClear is MIT-licensed. Its Windows hardware telemetry uses the following third-party components restored through NuGet:

## LibreHardwareMonitorLib 0.9.6

- Project: https://github.com/LibreHardwareMonitor/LibreHardwareMonitor
- License: Mozilla Public License 2.0 (MPL-2.0)
- Copyright: LibreHardwareMonitor contributors
- Use here: optional CPU temperature/fan RPM hardware sensors, opened through `LibreHardwareMonitor.Hardware.Computer`. The library is used unmodified; its source is available at the project URL above.

LibreHardwareMonitorLib brings its own transitive dependencies (for example DiskInfoToolkit, HidSharp, RAMSPDToolkit-NDD, System.Management and related runtime libraries). Their license information is included in the corresponding NuGet packages referenced by `GameClear.Core/obj/project.assets.json`.

For ACPI thermal-zone fallback and Windows cooling-device enumeration, GameClear also references Microsoft's `System.Diagnostics.PerformanceCounter` and `System.Management` packages under their respective .NET runtime licenses.
