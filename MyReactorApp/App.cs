using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MyReactorApp.Models;
using MyReactorApp.ViewModels;
using static Microsoft.UI.Reactor.Factories;

ReactorApp.Run<App>("MyReactorApp", width: 1380, height: 860);

class App : Component
{
    private readonly record struct PlotPoint(double X, double Y);

    public override Element Render()
    {
        var vm = UseMemo(() => new RotaryMachineViewModel());
        var (_, bumpRefresh) = UseReducer(0);
        var (autoCycle, setAutoCycle) = UseState(false);
        var (loadModeIndex, setLoadModeIndex) = UseState(0);
        var (flowModeIndex, setFlowModeIndex) = UseState(0);
        var (requestedFlow, setRequestedFlow) = UseState(40.0);
        var (leadFault, setLeadFault) = UseState(false);
        var (visualTick, setVisualTick) = UseState(0);

        UseEffect(() =>
        {
            if (!autoCycle)
            {
                return () => { };
            }

            var cts = new CancellationTokenSource();
            var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            _ = Task.Run(async () =>
            {
                while (await timer.WaitForNextTickAsync(cts.Token))
                {
                    vm.Tick(true);
                    bumpRefresh(value => value + 1);
                }
            });

            return () =>
            {
                cts.Cancel();
                timer.Dispose();
            };
        }, autoCycle);

        var snapshot = vm.Snapshot;

        UseEffect(() =>
        {
            if (!snapshot.IsRunning)
            {
                return () => { };
            }

            var cts = new CancellationTokenSource();
            var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(180));
            _ = Task.Run(async () =>
            {
                while (await timer.WaitForNextTickAsync(cts.Token))
                {
                    setVisualTick(value => value + 1);
                }
            });

            return () =>
            {
                cts.Cancel();
                timer.Dispose();
            };
        }, snapshot.IsRunning);

        var throughput = snapshot.CycleCount == 0
            ? 0.0
            : snapshot.GoodCount * 100.0 / snapshot.CycleCount;

        var phase = snapshot.IsRunning ? (visualTick % 8) / 8.0 : 0.0;

        return FlexColumn(
            TitleBar("Rotary Machine Digital Twin HMI").Flex(shrink: 0),
            Border(
                FlexRow(
                    BuildMimicView(snapshot, phase),
                    BuildOperatorPanel(snapshot, throughput, autoCycle, setAutoCycle,
                        loadModeIndex, setLoadModeIndex,
                        flowModeIndex, setFlowModeIndex,
                        requestedFlow, setRequestedFlow,
                        leadFault, setLeadFault,
                        vm, bumpRefresh)
                ) with { ColumnGap = 16 }
            ).Padding(16).Flex(grow: 1, basis: 0)
        ).Backdrop(BackdropKind.Mica);
    }

    private static Element BuildMimicView(MachineSnapshot snapshot, double phase)
    {
        const double canvasSize = 820;
        const double center = 400;
        const double radius = 245;
        const double stationSize = 116;

        var stationPoints = GetStationPoints(center, radius);
        var canvasElements = new List<Element>
        {
            Place(center - 190, center - 190,
                Border(TextBlock("ROTARY TABLE").CenterHorizontal().CenterVertical())
                    .Width(380).Height(380).CornerRadius(190).Background("#243B53")),
            Place(center - 140, center - 140,
                Border(TextBlock("INDEXING").CenterHorizontal().CenterVertical())
                    .Width(280).Height(280).CornerRadius(140).Background("#102A43"))
        };

        for (var index = 0; index < snapshot.Stations.Count; index++)
        {
            var station = snapshot.Stations[index];
            var point = stationPoints[index];
            var color = GetStationColor(station.Status);

            canvasElements.Add(Place(
                point.X - stationSize / 2,
                point.Y - stationSize / 2,
                Border(
                    FlexColumn(
                        TextBlock(station.Station.ToString()).SemiBold().CenterHorizontal(),
                        TextBlock(station.Detail).FontSize(12).CenterHorizontal(),
                        TextBlock($"S/N: {(station.ActiveSerial?.ToString() ?? "-")}").FontSize(11).CenterHorizontal()
                    ) with { RowGap = 4 }
                ).Width(stationSize).Height(stationSize).CornerRadius(58).Background(color)));
        }

        for (var index = 0; index < snapshot.Stations.Count; index++)
        {
            var station = snapshot.Stations[index];
            if (!station.ActiveSerial.HasValue)
            {
                continue;
            }

            var from = stationPoints[index];
            var to = stationPoints[(index + 1) % stationPoints.Length];
            var x = Lerp(from.X, to.X, phase);
            var y = Lerp(from.Y, to.Y, phase);
            var tokenColor = station.Status == StationExecutionStatus.Faulted ? "#C62828" : "#00C853";

            canvasElements.Add(Place(
                x - 20,
                y - 20,
                Border(TextBlock(station.ActiveSerial.Value.ToString()).FontSize(11).CenterHorizontal().CenterVertical())
                    .Width(40).Height(40).CornerRadius(20).Background(tokenColor)));
        }

        var loadRobotActive = snapshot.LoadUnloadMode == LoadUnloadMode.Automatic && snapshot.IsRunning;
        var unloadRobotActive = loadRobotActive;
        var robotPulse = snapshot.IsRunning && (DateTime.UtcNow.Second % 2 == 0);

        canvasElements.Add(BuildRobotArm(
            stationPoints[0].X - 165,
            stationPoints[0].Y - 12,
            "LOAD ROBOT",
            loadRobotActive,
            robotPulse));

        canvasElements.Add(BuildRobotArm(
            stationPoints[4].X + 30,
            stationPoints[4].Y - 12,
            "UNLOAD ROBOT",
            unloadRobotActive,
            robotPulse));

        if (snapshot.ActiveAlarms.Count > 0)
        {
            var alarmText = string.Join(" | ", snapshot.ActiveAlarms.Take(2).Select(a => $"{a.Code}: {a.Message}"));
            canvasElements.Add(Place(
                20,
                20,
                Border(TextBlock($"ALARM: {alarmText}").SemiBold())
                    .Padding(10)
                    .Background("#FFCDD2")
                    .CornerRadius(8)
                    .Width(760)));
        }

        canvasElements.Add(Place(
            20,
            772,
            TextBlock(snapshot.IsRunning ? "MACHINE RUNNING" : "MACHINE STOPPED")
                .SemiBold()
                .Foreground(snapshot.IsRunning ? "#00E676" : "#FFAB00")));

        return Border(
            Canvas(canvasElements.ToArray()).Width(canvasSize).Height(canvasSize)
        ).Padding(12).CornerRadius(10).Background("#0B1F33").Flex(grow: 1, basis: 0);
    }

    private static Element BuildOperatorPanel(
        MachineSnapshot snapshot,
        double throughput,
        bool autoCycle,
        Action<bool> setAutoCycle,
        int loadModeIndex,
        Action<int> setLoadModeIndex,
        int flowModeIndex,
        Action<int> setFlowModeIndex,
        double requestedFlow,
        Action<double> setRequestedFlow,
        bool leadFault,
        Action<bool> setLeadFault,
        RotaryMachineViewModel vm,
        Action<Func<int, int>> bumpRefresh)
    {
        var alarmRows = snapshot.ActiveAlarms.Count == 0
            ? [TextBlock("No active alarms.")]
            : snapshot.ActiveAlarms.Select(a => TextBlock($"{a.Severity} {a.Code}")).ToArray();

        var logRows = snapshot.EventLog.Count == 0
            ? [TextBlock("No events yet.")]
            : snapshot.EventLog.Take(12).Select(TextBlock).ToArray();

        return Border(
            FlexColumn(
                Heading("Operator Panel"),
                TextBlock($"Status: {(snapshot.IsRunning ? "Running" : "Stopped")}"),
                TextBlock($"Cycles: {snapshot.CycleCount}"),
                TextBlock($"Good: {snapshot.GoodCount} | Bad: {snapshot.BadCount} | Yield: {throughput:F1}%"),
                FlexRow(
                    Button(snapshot.IsRunning ? "Stop" : "Start", () =>
                    {
                        if (snapshot.IsRunning)
                        {
                            vm.StopMachine();
                        }
                        else
                        {
                            vm.StartMachine();
                        }

                        bumpRefresh(value => value + 1);
                    }),
                    Button("Step", () =>
                    {
                        vm.StepCycle();
                        bumpRefresh(value => value + 1);
                    }),
                    Button("Reset Alarms", () =>
                    {
                        vm.ResetAlarms();
                        bumpRefresh(value => value + 1);
                    })
                ) with { ColumnGap = 8 },
                ToggleSwitch(autoCycle, setAutoCycle, header: "Auto Index"),
                ComboBox(["Manual", "Automatic"], loadModeIndex, index =>
                {
                    setLoadModeIndex(index);
                    vm.SetLoadMode(index == 0 ? LoadUnloadMode.Manual : LoadUnloadMode.Automatic);
                    bumpRefresh(value => value + 1);
                }),
                FlexRow(
                    Button("Manual Load", () =>
                    {
                        vm.RequestManualLoad();
                        bumpRefresh(value => value + 1);
                    }),
                    Button("Manual Unload", () =>
                    {
                        vm.RequestManualUnload();
                        bumpRefresh(value => value + 1);
                    })
                ) with { ColumnGap = 8 },
                ComboBox(["Proportional (RPM-first)", "PID"], flowModeIndex, index =>
                {
                    setFlowModeIndex(index);
                    vm.SetFlowMode(index == 0 ? FlowControlMode.ProportionalRpmFirst : FlowControlMode.Pid);
                    bumpRefresh(value => value + 1);
                }),
                NumberBox(requestedFlow, value =>
                {
                    setRequestedFlow(value);
                    vm.SetRequestedFlow(value);
                    bumpRefresh(value => value + 1);
                }, header: "Flow setpoint (L/min)"),
                ToggleSwitch(leadFault, value =>
                {
                    setLeadFault(value);
                    vm.SetLeadPumpFault(value);
                    bumpRefresh(current => current + 1);
                }, header: "Inject lead pump fault"),
                TextBlock($"Actual flow: {snapshot.ActualFlowLpm:F1} L/min"),
                TextBlock($"Analog: {snapshot.AnalogCurrentMilliAmps:F2} mA ({snapshot.AnalogDiagnostic})"),
                TextBlock($"Lead P{snapshot.LeadPumpId}: {snapshot.LeadPumpHealthy} | Standby P{snapshot.StandbyPumpId}: {snapshot.StandbyPumpHealthy}"),
                SubHeading("Alarms"),
                FlexColumn(alarmRows) with { RowGap = 2 },
                SubHeading("Recent Events"),
                Border(
                    ScrollView(FlexColumn(logRows) with { RowGap = 2 }).Height(180)
                ).Padding(6).Background("#F2F4F8").CornerRadius(6)
            ) with { RowGap = 8 }
        ).Padding(12).Width(420).CornerRadius(10).Background("#D9E2EC");
    }

    private static Element BuildRobotArm(double x, double y, string label, bool isActive, bool pulse)
    {
        var activeColor = pulse ? "#00E5FF" : "#00BCD4";
        var inactiveColor = "#627D98";

        return Place(x, y,
            Border(
                FlexColumn(
                    TextBlock(label).FontSize(11).SemiBold(),
                    Border()
                        .Width(122)
                        .Height(16)
                        .CornerRadius(8)
                        .Background(isActive ? activeColor : inactiveColor),
                    TextBlock(isActive ? "AUTO" : "IDLE").FontSize(10)
                ) with { RowGap = 3 }
            ).Padding(4).Background("#102A43").CornerRadius(6));
    }

    private static PlotPoint[] GetStationPoints(double center, double radius)
    {
        var points = new PlotPoint[5];
        for (var index = 0; index < 5; index++)
        {
            var angle = -Math.PI / 2 + index * (Math.PI * 2 / 5);
            points[index] = new PlotPoint(
                center + Math.Cos(angle) * radius,
                center + Math.Sin(angle) * radius);
        }

        return points;
    }

    private static string GetStationColor(StationExecutionStatus status)
    {
        return status switch
        {
            StationExecutionStatus.Completed => "#2E7D32",
            StationExecutionStatus.Running => "#0288D1",
            StationExecutionStatus.Faulted => "#C62828",
            _ => "#546E7A"
        };
    }

    private static double Lerp(double from, double to, double amount) => from + ((to - from) * amount);

    private static Element Place(double x, double y, Element element)
    {
        return element.Set(c =>
        {
            Canvas.SetLeft((UIElement)c, x);
            Canvas.SetTop((UIElement)c, y);
        });
    }
}
