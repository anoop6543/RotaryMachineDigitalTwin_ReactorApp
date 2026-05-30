namespace RotaryMachineDigitalTwin.Models;

internal sealed record FlowControlSnapshot(
    FlowControlMode Mode,
    double RequestedFlowLpm,
    double ActualFlowLpm,
    double AnalogCurrentMilliAmps,
    AnalogSignalDiagnostic AnalogDiagnostic,
    int LeadPumpId,
    bool LeadPumpHealthy,
    int StandbyPumpId,
    bool StandbyPumpHealthy);
