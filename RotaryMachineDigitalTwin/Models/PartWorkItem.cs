namespace RotaryMachineDigitalTwin.Models;

internal sealed record PartWorkItem(
    int Serial,
    bool IsAssembled,
    bool TestPassed,
    bool InspectionPassed,
    QualityDisposition Disposition);
