# Internal API Notes

## ViewModel commands
- `StartMachine()`
- `StopMachine()`
- `StepCycle()`
- `ResetAlarms()`
- `SetLoadMode(...)`
- `RequestManualLoad()`
- `RequestManualUnload()`
- `SetFlowMode(...)`
- `SetRequestedFlow(...)`
- `SetLeadPumpFault(...)`

## Snapshot contract
`MachineSnapshot` is the read model consumed by `App.cs`.
