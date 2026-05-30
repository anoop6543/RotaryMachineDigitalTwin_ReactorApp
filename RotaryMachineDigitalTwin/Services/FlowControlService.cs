using System;
using RotaryMachineDigitalTwin.Models;

namespace RotaryMachineDigitalTwin.Services;

internal sealed class FlowControlService
{
    private const double MaxFlowLpm = 100.0;

    private int _insufficientFlowCycles;
    private bool _leadPumpFaulted;

    public FlowControlMode Mode { get; private set; } = FlowControlMode.ProportionalRpmFirst;

    public double RequestedFlowLpm { get; private set; } = 40.0;

    public double ActualFlowLpm { get; private set; }

    public int LeadPumpId { get; private set; } = 1;

    public int StandbyPumpId => LeadPumpId == 1 ? 2 : 1;

    public bool LeadPumpHealthy => !_leadPumpFaulted;

    public bool StandbyPumpHealthy { get; private set; } = true;

    public void SetMode(FlowControlMode mode)
    {
        Mode = mode;
    }

    public void SetRequestedFlow(double requestedFlowLpm)
    {
        RequestedFlowLpm = Math.Clamp(requestedFlowLpm, 5.0, MaxFlowLpm);
    }

    public void SetLeadPumpFault(bool isFaulted)
    {
        _leadPumpFaulted = isFaulted;
    }

    public void ClearFaults()
    {
        _leadPumpFaulted = false;
        _insufficientFlowCycles = 0;
    }

    public FlowControlSnapshot TickAndGetSnapshot(bool machineRunning)
    {
        UpdateActualFlow(machineRunning);

        var analogCurrent = CalculateAnalogMilliAmp(ActualFlowLpm);
        var analogDiagnostic = EvaluateAnalogSignal(analogCurrent, _leadPumpFaulted);

        if (ShouldFailover(analogDiagnostic))
        {
            FailoverToStandby();
            analogCurrent = CalculateAnalogMilliAmp(ActualFlowLpm);
            analogDiagnostic = EvaluateAnalogSignal(analogCurrent, _leadPumpFaulted);
        }

        return new FlowControlSnapshot(
            Mode,
            RequestedFlowLpm,
            ActualFlowLpm,
            analogCurrent,
            analogDiagnostic,
            LeadPumpId,
            LeadPumpHealthy,
            StandbyPumpId,
            StandbyPumpHealthy);
    }

    private void UpdateActualFlow(bool machineRunning)
    {
        if (!machineRunning)
        {
            ActualFlowLpm = 0;
            _insufficientFlowCycles = 0;
            return;
        }

        if (_leadPumpFaulted)
        {
            ActualFlowLpm = 1.5;
            _insufficientFlowCycles++;
            return;
        }

        ActualFlowLpm = Mode == FlowControlMode.ProportionalRpmFirst
            ? RequestedFlowLpm * 0.96
            : RequestedFlowLpm * 0.99;

        if (ActualFlowLpm < RequestedFlowLpm * 0.8)
        {
            _insufficientFlowCycles++;
        }
        else
        {
            _insufficientFlowCycles = 0;
        }
    }

    private static double CalculateAnalogMilliAmp(double actualFlowLpm)
    {
        return 4.0 + Math.Clamp(actualFlowLpm / MaxFlowLpm, 0.0, 1.0) * 16.0;
    }

    private static AnalogSignalDiagnostic EvaluateAnalogSignal(double milliAmp, bool sensorFault)
    {
        if (sensorFault)
        {
            return AnalogSignalDiagnostic.UnderRangeFault;
        }

        if (milliAmp < 3.8)
        {
            return AnalogSignalDiagnostic.UnderRangeFault;
        }

        if (milliAmp > 20.5)
        {
            return AnalogSignalDiagnostic.OverRangeFault;
        }

        if (milliAmp < 4.0)
        {
            return AnalogSignalDiagnostic.LowWarning;
        }

        if (milliAmp > 20.0)
        {
            return AnalogSignalDiagnostic.HighWarning;
        }

        return AnalogSignalDiagnostic.Healthy;
    }

    private bool ShouldFailover(AnalogSignalDiagnostic analogDiagnostic)
    {
        return _leadPumpFaulted
            || _insufficientFlowCycles >= 3
            || analogDiagnostic is AnalogSignalDiagnostic.UnderRangeFault or AnalogSignalDiagnostic.OverRangeFault;
    }

    private void FailoverToStandby()
    {
        LeadPumpId = StandbyPumpId;
        _leadPumpFaulted = false;
        _insufficientFlowCycles = 0;
    }
}
