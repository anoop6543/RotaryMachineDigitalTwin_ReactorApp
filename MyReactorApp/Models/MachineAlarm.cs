using System;

namespace MyReactorApp.Models;

internal sealed record MachineAlarm(
    string Code,
    string Message,
    MachineAlarmSeverity Severity,
    DateTimeOffset RaisedAtUtc);
