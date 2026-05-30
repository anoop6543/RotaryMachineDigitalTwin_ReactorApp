using System.Collections.Generic;

namespace MyReactorApp.Models;

internal sealed record MachineSnapshot(
    bool IsRunning,
    int CycleCount,
    int GoodCount,
    int BadCount,
    LoadUnloadMode LoadUnloadMode,
    FlowControlMode FlowControlMode,
    double RequestedFlowLpm,
    double ActualFlowLpm,
    double AnalogCurrentMilliAmps,
    AnalogSignalDiagnostic AnalogDiagnostic,
    int LeadPumpId,
    bool LeadPumpHealthy,
    int StandbyPumpId,
    bool StandbyPumpHealthy,
    IReadOnlyList<StationSnapshot> Stations,
    IReadOnlyList<MachineAlarm> ActiveAlarms,
    IReadOnlyList<string> EventLog);
