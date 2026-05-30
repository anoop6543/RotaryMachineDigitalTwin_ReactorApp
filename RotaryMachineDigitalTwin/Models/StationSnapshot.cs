namespace RotaryMachineDigitalTwin.Models;

internal sealed record StationSnapshot(
    RotaryStationType Station,
    StationExecutionStatus Status,
    string Detail,
    int? ActiveSerial);
