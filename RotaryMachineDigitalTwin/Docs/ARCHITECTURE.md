# Architecture - RotaryMachineDigitalTwin Rotary System

## Overview
The solution follows a light MVVM pattern suitable for Reactor apps:
- **View**: `App.cs` (Reactor component tree)
- **ViewModel**: `RotaryMachineViewModel`
- **Model**: immutable records/enums under `Models/`
- **Backend Services**: deterministic simulation behavior under `Services/`

## Layer responsibilities

### View (`App.cs`)
- Renders dashboard sections (commands, modes, flow, stations, alarms, log).
- Forwards user interactions to the view-model.
- Uses a periodic effect for automatic indexing mode.

### ViewModel (`ViewModels/RotaryMachineViewModel.cs`)
- Orchestrates backend calls and snapshot refresh.
- Exposes command methods as the single UI interaction surface.
- Keeps UI independent from service internals.

### Domain Models (`Models/*.cs`)
- Encodes machine state with enums/records:
  - `LoadUnloadMode`, `FlowControlMode`
  - `RotaryStationType`, `StationExecutionStatus`
  - `MachineSnapshot`, `StationSnapshot`, `MachineAlarm`
- Uses immutable-style records for predictable UI updates.

### Machine sequencing (`Services/RotaryMachineService.cs`)
- Owns 5-slot rotary index state and part progression.
- Enforces manual mode gating for load/unload.
- Executes assembly/test/inspection/sort transitions each cycle.
- Tracks yield counters, alarms, and event log.

### Flow and failover (`Services/FlowControlService.cs`)
- Controls requested vs actual flow.
- Supports proportional RPM-first/default and PID mode selection.
- Applies failover criteria:
  - Lead pump fault
  - sustained low-flow condition
  - NE43 out-of-range analog diagnostics
- Maintains lead/standby pump identity.

## Data flow
1. User action from view.
2. ViewModel command invocation.
3. Service state transition.
4. Snapshot rebuild (`MachineSnapshot`).
5. View re-render based on snapshot.

## Extension points
- Replace simulation in `RotaryMachineService` with PLC/fieldbus drivers.
- Add persistent event/alarm history repository.
- Move timing/profile settings into config files.
- Add dedicated unit tests per service and view-model behavior.
