# RotaryMachineDigitalTwin - Rotary Machine Demo (UI + Backend MVVM)

This app extends the basic Microsoft.UI.Reactor starter into a structured machine simulation with separated UI and backend logic.

## What this demo includes
- 5-station rotary machine simulation:
  - Load
  - Assembly
  - Test
  - Inspection
  - Sort/Unload
- Manual vs automatic load/unload behavior.
- Good/Bad part sorting and counters.
- Reactor UI dashboard with machine commands and status.
- MVVM-style separation (`ViewModels`, `Services`, `Models`).
- Flow-control subsystem with:
  - Proportional (RPM-first/basic) default mode
  - Optional PID mode
  - Lead/standby pump failover criteria
  - NE43-style 4-20mA analog diagnostics

## Default behavior
- Load/Unload starts in **Manual** mode.
- Flow control starts in **Proportional (RPM-first/basic)** mode.
- Automatic cycle can be enabled from the dashboard (1-second indexing loop).

## Project structure
- `App.cs` - Reactor UI composition.
- `Models/` - Domain state and DTO-like records.
- `Services/` - Machine sequencing and flow/failover logic.
- `ViewModels/` - Presentation orchestration and command entry points.
- `Docs/` - assumptions and architecture docs.

## Run
From solution root:
- Build and run the `RotaryMachineDigitalTwin` project in Visual Studio, or
- `dotnet build RotaryMachineDigitalTwin.sln`

## Notes
This is a simulation-first implementation intended as a foundation for future PLC/robot integration.
