using System;

namespace RotaryMachineDigitalTwin.Models;

internal sealed record MachineAlarm(
    string Code,
    string Message,
    MachineAlarmSeverity Severity,
    DateTimeOffset RaisedAtUtc);
