# Simulation Assumptions and UI Scope

## Machine Topology
- Rotary assembly machine with 5 indexed stations.
- One part carrier advances one station per completed index cycle.
- Logical stations:
  1. Load
  2. Assembly
  3. Test
  4. Inspection
  5. Sort/Unload

## Execution Model
- Simulation-first backend using deterministic in-memory state transitions.
- One cycle consists of:
  - Load decision (manual or automatic)
  - Assembly operation
  - Electrical/functional test
  - Vision-like inspection
  - Good/Bad sort decision and unload
- Randomized outcomes are bounded to realistic demo behavior:
  - Test pass target ~90%
  - Inspection pass target ~93%

## Load/Unload Modes
- Manual mode: operator-triggered load and unload gates.
- Automatic mode: robot load/unload assumed available when machine is running.
- Mode may be changed while stopped; active cycle uses current selected mode.

## Pump/Flow Control Defaults
- Default mode: proportional RPM-first/basic control (per README default behavior).
- Optional mode: PID flow control.
- Lead/standby failover criteria:
  - Lead pump fault
  - Lead flow unavailable beyond timeout window
  - NE43-style analog diagnostic out-of-range indication

## UI Scope
- Dashboard sections:
  - Machine summary (state, cycle count, throughput)
  - Mode controls (manual/automatic load-unload, proportional/PID)
  - Command controls (start, stop, reset alarms, step/index)
  - Station cards with status and latest outcome
  - Alarm and event feed
  - Pump/flow telemetry and failover state

## Non-goals for this iteration
- Real PLC, fieldbus, or ABB drive communication.
- Persistent storage/history.
- Authentication/authorization layers.
