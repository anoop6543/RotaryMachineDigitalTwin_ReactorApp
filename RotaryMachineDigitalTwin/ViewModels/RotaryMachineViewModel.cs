using RotaryMachineDigitalTwin.Models;
using RotaryMachineDigitalTwin.Services;

namespace RotaryMachineDigitalTwin.ViewModels;

internal sealed class RotaryMachineViewModel
{
    private readonly RotaryMachineService _machineService = new();
    private MachineSnapshot _snapshot;

    public RotaryMachineViewModel()
    {
        _snapshot = _machineService.GetSnapshot();
    }

    public MachineSnapshot Snapshot => _snapshot;

    public void StartMachine()
    {
        _machineService.Start();
        Refresh();
    }

    public void StopMachine()
    {
        _machineService.Stop();
        Refresh();
    }

    public void ResetAlarms()
    {
        _machineService.ResetAlarms();
        Refresh();
    }

    public void StepCycle()
    {
        _machineService.TryRunCycle();
        Refresh();
    }

    public void Tick(bool runAutomaticCycle)
    {
        if (runAutomaticCycle && _machineService.IsRunning)
        {
            _machineService.TryRunCycle();
        }

        Refresh();
    }

    public void SetLoadMode(LoadUnloadMode mode)
    {
        _machineService.SetLoadUnloadMode(mode);
        Refresh();
    }

    public void RequestManualLoad()
    {
        _machineService.RequestManualLoad();
        Refresh();
    }

    public void RequestManualUnload()
    {
        _machineService.RequestManualUnload();
        Refresh();
    }

    public void SetFlowMode(FlowControlMode mode)
    {
        _machineService.SetFlowControlMode(mode);
        Refresh();
    }

    public void SetRequestedFlow(double requestedFlowLpm)
    {
        _machineService.SetRequestedFlow(requestedFlowLpm);
        Refresh();
    }

    public void SetLeadPumpFault(bool isFaulted)
    {
        _machineService.SetLeadPumpFault(isFaulted);
        Refresh();
    }

    private void Refresh()
    {
        _snapshot = _machineService.GetSnapshot();
    }
}
