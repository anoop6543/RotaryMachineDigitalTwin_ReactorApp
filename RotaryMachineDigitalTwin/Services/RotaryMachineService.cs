using System;
using System.Collections.Generic;
using RotaryMachineDigitalTwin.Models;

namespace RotaryMachineDigitalTwin.Services;

internal sealed class RotaryMachineService
{
    private readonly Random _random = new();
    private readonly FlowControlService _flowControl = new();
    private readonly List<MachineAlarm> _activeAlarms = [];
    private readonly List<string> _eventLog = [];
    private readonly PartWorkItem?[] _stationSlots = new PartWorkItem?[5];

    private int _nextSerial = 1000;
    private int _cycleCount;
    private int _goodCount;
    private int _badCount;
    private bool _isRunning;
    private bool _manualLoadRequested;
    private bool _manualUnloadRequested;

    public LoadUnloadMode LoadUnloadMode { get; private set; } = LoadUnloadMode.Manual;

    public bool IsRunning => _isRunning;

    public FlowControlMode FlowControlMode => _flowControl.Mode;

    public void SetLoadUnloadMode(LoadUnloadMode mode)
    {
        LoadUnloadMode = mode;
        AddEvent($"Load/unload mode set to {mode}.");
    }

    public void Start()
    {
        if (_isRunning)
        {
            return;
        }

        _isRunning = true;
        ClearTransientAlarms();
        AddEvent("Machine started.");
    }

    public void Stop()
    {
        if (!_isRunning)
        {
            return;
        }

        _isRunning = false;
        AddEvent("Machine stopped.");
    }

    public void RequestManualLoad()
    {
        _manualLoadRequested = true;
        AddEvent("Manual load requested.");
    }

    public void RequestManualUnload()
    {
        _manualUnloadRequested = true;
        AddEvent("Manual unload requested.");
    }

    public void ResetAlarms()
    {
        _activeAlarms.Clear();
        _flowControl.ClearFaults();
        AddEvent("Active alarms reset.");
    }

    public void SetFlowControlMode(FlowControlMode mode)
    {
        _flowControl.SetMode(mode);
        AddEvent($"Flow mode set to {mode}.");
    }

    public void SetRequestedFlow(double requestedFlowLpm)
    {
        _flowControl.SetRequestedFlow(requestedFlowLpm);
        AddEvent($"Requested flow set to {_flowControl.RequestedFlowLpm:F1} L/min.");
    }

    public void SetLeadPumpFault(bool isFaulted)
    {
        _flowControl.SetLeadPumpFault(isFaulted);
        AddEvent(isFaulted ? "Lead pump fault injected." : "Lead pump fault cleared.");
    }

    public bool TryRunCycle()
    {
        if (!_isRunning)
        {
            RaiseAlarm("MACHINE_STOPPED", "Cannot run cycle while machine is stopped.", MachineAlarmSeverity.Warning);
            return false;
        }

        if (!CanUnloadCurrentPart())
        {
            RaiseAlarm("UNLOAD_WAIT", "Manual unload required at Sort/Unload station.", MachineAlarmSeverity.Warning);
            return false;
        }

        if (!CanLoadNewPart())
        {
            RaiseAlarm("LOAD_WAIT", "Manual load request required at Load station.", MachineAlarmSeverity.Warning);
            return false;
        }

        ProcessStationOperations();
        CompleteSortAndUnload();
        IndexRotaryTable();
        LoadNewPartIfAvailable();

        _cycleCount++;
        ClearAlarm("UNLOAD_WAIT");
        ClearAlarm("LOAD_WAIT");
        AddEvent($"Cycle {_cycleCount} completed.");
        return true;
    }

    public MachineSnapshot GetSnapshot()
    {
        var flow = _flowControl.TickAndGetSnapshot(_isRunning);
        ApplyFlowDiagnostics(flow);

        var stations = new List<StationSnapshot>(5)
        {
            BuildStationSnapshot(RotaryStationType.Load, _stationSlots[0]),
            BuildStationSnapshot(RotaryStationType.Assembly, _stationSlots[1]),
            BuildStationSnapshot(RotaryStationType.Test, _stationSlots[2]),
            BuildStationSnapshot(RotaryStationType.Inspection, _stationSlots[3]),
            BuildStationSnapshot(RotaryStationType.SortUnload, _stationSlots[4])
        };

        return new MachineSnapshot(
            _isRunning,
            _cycleCount,
            _goodCount,
            _badCount,
            LoadUnloadMode,
            flow.Mode,
            flow.RequestedFlowLpm,
            flow.ActualFlowLpm,
            flow.AnalogCurrentMilliAmps,
            flow.AnalogDiagnostic,
            flow.LeadPumpId,
            flow.LeadPumpHealthy,
            flow.StandbyPumpId,
            flow.StandbyPumpHealthy,
            stations,
            _activeAlarms.AsReadOnly(),
            _eventLog.AsReadOnly());
    }

    private bool CanUnloadCurrentPart()
    {
        if (LoadUnloadMode == LoadUnloadMode.Automatic)
        {
            return true;
        }

        return _stationSlots[4] is null || _manualUnloadRequested;
    }

    private bool CanLoadNewPart()
    {
        if (LoadUnloadMode == LoadUnloadMode.Automatic)
        {
            return true;
        }

        return _manualLoadRequested;
    }

    private void ProcessStationOperations()
    {
        if (_stationSlots[1] is { } assemblyPart && !assemblyPart.IsAssembled)
        {
            _stationSlots[1] = assemblyPart with { IsAssembled = true };
            AddEvent($"Serial {assemblyPart.Serial}: assembly complete.");
        }

        if (_stationSlots[2] is { } testPart && testPart.IsAssembled && !testPart.TestPassed)
        {
            var passed = _random.NextDouble() <= 0.90;
            _stationSlots[2] = testPart with { TestPassed = passed };
            AddEvent($"Serial {testPart.Serial}: test {(passed ? "pass" : "fail")}.");
        }

        if (_stationSlots[3] is { } inspectionPart && inspectionPart.TestPassed && !inspectionPart.InspectionPassed)
        {
            var passed = _random.NextDouble() <= 0.93;
            _stationSlots[3] = inspectionPart with { InspectionPassed = passed };
            AddEvent($"Serial {inspectionPart.Serial}: inspection {(passed ? "pass" : "fail")}.");
        }
    }

    private void CompleteSortAndUnload()
    {
        var sortPart = _stationSlots[4];
        if (sortPart is null)
        {
            _manualUnloadRequested = false;
            return;
        }

        var disposition = sortPart.TestPassed && sortPart.InspectionPassed
            ? QualityDisposition.Good
            : QualityDisposition.Bad;

        if (disposition == QualityDisposition.Good)
        {
            _goodCount++;
        }
        else
        {
            _badCount++;
        }

        AddEvent($"Serial {sortPart.Serial}: sorted as {disposition}.");
        _manualUnloadRequested = false;
    }

    private void IndexRotaryTable()
    {
        for (var index = _stationSlots.Length - 1; index > 0; index--)
        {
            _stationSlots[index] = _stationSlots[index - 1];
        }

        _stationSlots[0] = null;
    }

    private void LoadNewPartIfAvailable()
    {
        if (LoadUnloadMode == LoadUnloadMode.Manual && !_manualLoadRequested)
        {
            return;
        }

        _stationSlots[0] = new PartWorkItem(
            _nextSerial++,
            IsAssembled: false,
            TestPassed: false,
            InspectionPassed: false,
            Disposition: QualityDisposition.Unknown);

        _manualLoadRequested = false;
    }

    private StationSnapshot BuildStationSnapshot(RotaryStationType station, PartWorkItem? part)
    {
        if (part is null)
        {
            return new StationSnapshot(station, StationExecutionStatus.Idle, "No part", null);
        }

        var detail = station switch
        {
            RotaryStationType.Load => "Ready for indexing",
            RotaryStationType.Assembly => part.IsAssembled ? "Assembly complete" : "Assembly pending",
            RotaryStationType.Test => part.TestPassed ? "Test pass" : "Test pending/fail",
            RotaryStationType.Inspection => part.InspectionPassed ? "Inspection pass" : "Inspection pending/fail",
            RotaryStationType.SortUnload => "Awaiting disposition",
            _ => "Unknown"
        };

        var status = StationExecutionStatus.Completed;
        if (detail.Contains("pending", StringComparison.OrdinalIgnoreCase))
        {
            status = StationExecutionStatus.Running;
        }

        return new StationSnapshot(station, status, detail, part.Serial);
    }

    private void ApplyFlowDiagnostics(FlowControlSnapshot flow)
    {
        if (flow.AnalogDiagnostic is AnalogSignalDiagnostic.UnderRangeFault or AnalogSignalDiagnostic.OverRangeFault)
        {
            RaiseAlarm("FLOW_SIGNAL_FAULT", "NE43 analog signal diagnostic indicates out-of-range fault.", MachineAlarmSeverity.Critical);
        }
        else
        {
            ClearAlarm("FLOW_SIGNAL_FAULT");
        }

        if (!flow.LeadPumpHealthy)
        {
            RaiseAlarm("LEAD_PUMP_FAULT", "Lead pump unhealthy. Standby failover expected.", MachineAlarmSeverity.Critical);
        }
        else
        {
            ClearAlarm("LEAD_PUMP_FAULT");
        }
    }

    private void RaiseAlarm(string code, string message, MachineAlarmSeverity severity)
    {
        if (_activeAlarms.Exists(alarm => alarm.Code == code))
        {
            return;
        }

        _activeAlarms.Add(new MachineAlarm(code, message, severity, DateTimeOffset.UtcNow));
        AddEvent($"ALARM {code}: {message}");
    }

    private void ClearAlarm(string code)
    {
        _activeAlarms.RemoveAll(alarm => alarm.Code == code);
    }

    private void ClearTransientAlarms()
    {
        ClearAlarm("MACHINE_STOPPED");
    }

    private void AddEvent(string message)
    {
        var timestamp = DateTimeOffset.UtcNow.ToString("HH:mm:ss");
        _eventLog.Insert(0, $"[{timestamp}] {message}");

        if (_eventLog.Count > 40)
        {
            _eventLog.RemoveAt(_eventLog.Count - 1);
        }
    }
}
