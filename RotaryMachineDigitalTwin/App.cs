using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using RotaryMachineDigitalTwin.Models;
using RotaryMachineDigitalTwin.ViewModels;
using static Microsoft.UI.Reactor.Factories;

ReactorApp.Run<App>("RotaryMachineDigitalTwin", width: 1380, height: 860);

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
        var (colorBlendPercent, setColorBlendPercent) = UseState(100.0);
        var (panelDarkMode, setPanelDarkMode) = UseState(true);
        var (visualTick, bumpVisualTick) = UseReducer(0);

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
                    bumpVisualTick(value => value + 1);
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
        var colorBlend = colorBlendPercent / 100.0;

        return FlexColumn(
            TitleBar("Rotary Machine Digital Twin HMI").Flex(shrink: 0),
            Border(
                FlexRow(
                    BuildMimicView(snapshot, phase, colorBlend),
                    BuildOperatorPanel(snapshot, throughput, autoCycle, setAutoCycle,
                        loadModeIndex, setLoadModeIndex,
                        flowModeIndex, setFlowModeIndex,
                        requestedFlow, setRequestedFlow,
                        leadFault, setLeadFault,
                        colorBlendPercent, setColorBlendPercent,
                        panelDarkMode, setPanelDarkMode,
                        colorBlend,
                        vm, bumpRefresh)
                ) with { ColumnGap = 16 }
            ).Padding(16).Flex(grow: 1, basis: 0)
        ).Backdrop(BackdropKind.Mica);
    }

    private static Element BuildMimicView(MachineSnapshot snapshot, double phase, double colorBlend)
    {
        const double canvasSize = 820;
        const double center = 400;
        const double radius = 245;
        const double stationSize = 116;

        var stationPoints = GetStationPoints(center, radius);
        var canvasElements = new List<Element>
        {
            Border(TextBlock("ROTARY TABLE").TextAlignment(TextAlignment.Center))
                .Width(380).Height(380).CornerRadius(190)
                .Background(ApplyColorTransform("#243B53", colorBlend))
                .Canvas(left: center - 190, top: center - 190),
            Border(TextBlock("INDEXING").TextAlignment(TextAlignment.Center))
                .Width(280).Height(280).CornerRadius(140)
                .Background(ApplyColorTransform("#102A43", colorBlend))
                .Canvas(left: center - 140, top: center - 140)
        };

        for (var index = 0; index < snapshot.Stations.Count; index++)
        {
            var station = snapshot.Stations[index];
            var point = stationPoints[index];
            var color = ApplyColorTransform(GetStationColor(station.Status), colorBlend);

            canvasElements.Add(
                Border(
                    FlexColumn(
                        TextBlock(station.Station.ToString()).SemiBold().TextAlignment(TextAlignment.Center),
                        TextBlock(station.Detail).FontSize(12).TextAlignment(TextAlignment.Center),
                        TextBlock($"S/N: {(station.ActiveSerial?.ToString() ?? "-")}").FontSize(11).TextAlignment(TextAlignment.Center)
                    ) with { RowGap = 4 }
                ).Width(stationSize).Height(stationSize).CornerRadius(58).Background(color)
                .Canvas(left: point.X - stationSize / 2, top: point.Y - stationSize / 2));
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
            var tokenColor = ApplyColorTransform(
                station.Status == StationExecutionStatus.Faulted ? "#C62828" : "#00C853",
                colorBlend);

            canvasElements.Add(
                Border(TextBlock(station.ActiveSerial.Value.ToString()).FontSize(11).TextAlignment(TextAlignment.Center))
                    .Width(40).Height(40).CornerRadius(20).Background(tokenColor)
                    .Canvas(left: x - 20, top: y - 20));
        }

        var loadRobotActive = snapshot.LoadUnloadMode == LoadUnloadMode.Automatic && snapshot.IsRunning;
        var unloadRobotActive = loadRobotActive;
        var robotPulse = snapshot.IsRunning && (DateTime.UtcNow.Second % 2 == 0);

        canvasElements.Add(BuildRobotArm(
            stationPoints[0].X - 165,
            stationPoints[0].Y - 12,
            "LOAD ROBOT",
            loadRobotActive,
            robotPulse,
            colorBlend));

        canvasElements.Add(BuildRobotArm(
            stationPoints[4].X + 30,
            stationPoints[4].Y - 12,
            "UNLOAD ROBOT",
            unloadRobotActive,
            robotPulse,
            colorBlend));

        if (snapshot.ActiveAlarms.Count > 0)
        {
            var alarmText = string.Join(" | ", snapshot.ActiveAlarms.Take(2).Select(a => $"{a.Code}: {a.Message}"));
            canvasElements.Add(
                Border(TextBlock($"ALARM: {alarmText}").SemiBold())
                    .Padding(10)
                    .Background(ApplyColorTransform("#FFCDD2", colorBlend))
                    .CornerRadius(8)
                    .Width(760)
                    .Canvas(left: 20, top: 20));
        }

        canvasElements.Add(
            TextBlock(snapshot.IsRunning ? "MACHINE RUNNING" : "MACHINE STOPPED")
                .SemiBold()
                .Foreground(ApplyColorTransform(snapshot.IsRunning ? "#00E676" : "#FFAB00", colorBlend))
                .Canvas(left: 20, top: 772));

        return Border(
            Canvas(canvasElements.ToArray()).Width(canvasSize).Height(canvasSize)
        ).Padding(12).CornerRadius(10)
         .Background(ApplyColorTransform("#0B1F33", colorBlend))
         .Flex(grow: 1, basis: 0);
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
        double colorBlendPercent,
        Action<double> setColorBlendPercent,
        bool panelDarkMode,
        Action<bool> setPanelDarkMode,
        double colorBlend,
        RotaryMachineViewModel vm,
        Action<Func<int, int>> bumpRefresh)
    {
        var panelBackground = ApplyColorTransform(panelDarkMode ? "#1F2933" : "#D9E2EC", colorBlend);
        var panelSurface = ApplyColorTransform(panelDarkMode ? "#243B53" : "#F2F4F8", colorBlend);
        var panelTextColor = panelDarkMode ? "#F0F4F8" : "#102A43";
        var panelMutedTextColor = panelDarkMode ? "#BCCCDC" : "#334E68";

        var alarmRows = snapshot.ActiveAlarms.Count == 0
            ? [TextBlock("No active alarms.").Foreground(panelMutedTextColor)]
            : snapshot.ActiveAlarms.Select(a => TextBlock($"{a.Severity} {a.Code}").Foreground(panelTextColor)).ToArray();

        var logRows = snapshot.EventLog.Count == 0
            ? [TextBlock("No events yet.").Foreground(panelMutedTextColor)]
            : snapshot.EventLog.Take(12).Select(message => TextBlock(message).Foreground(panelTextColor)).ToArray();

        return Border(
            FlexColumn(
                TextBlock("Operator Panel").FontSize(40).SemiBold().Foreground(panelTextColor),
                TextBlock($"Status: {(snapshot.IsRunning ? "Running" : "Stopped")}").Foreground(panelMutedTextColor),
                TextBlock($"Cycles: {snapshot.CycleCount}").Foreground(panelMutedTextColor),
                TextBlock($"Good: {snapshot.GoodCount} | Bad: {snapshot.BadCount} | Yield: {throughput:F1}%").Foreground(panelMutedTextColor),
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
                ToggleSwitch(panelDarkMode, setPanelDarkMode, header: "Dark panel mode"),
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
                TextBlock($"Color transform: {(int)colorBlendPercent}% color").Foreground(panelTextColor),
                Slider(colorBlendPercent, 0, 100, value =>
                {
                    setColorBlendPercent(value);
                    bumpRefresh(current => current + 1);
                }),
                TextBlock($"Actual flow: {snapshot.ActualFlowLpm:F1} L/min").Foreground(panelTextColor),
                TextBlock($"Analog: {snapshot.AnalogCurrentMilliAmps:F2} mA ({snapshot.AnalogDiagnostic})").Foreground(panelTextColor),
                TextBlock($"Lead P{snapshot.LeadPumpId}: {snapshot.LeadPumpHealthy} | Standby P{snapshot.StandbyPumpId}: {snapshot.StandbyPumpHealthy}").Foreground(panelTextColor),
                TextBlock("Alarms").FontSize(30).SemiBold().Foreground(panelTextColor),
                FlexColumn(alarmRows) with { RowGap = 2 },
                TextBlock("Recent Events").FontSize(30).SemiBold().Foreground(panelTextColor),
                Border(
                    ScrollView(FlexColumn(logRows) with { RowGap = 2 }).Height(180)
                ).Padding(6).Background(panelSurface).CornerRadius(6)
            ) with { RowGap = 8 }
        ).Padding(12).Width(420).CornerRadius(10)
         .Background(panelBackground);
    }

    private static Element BuildRobotArm(double x, double y, string label, bool isActive, bool pulse, double colorBlend)
    {
        var activeColor = ApplyColorTransform(pulse ? "#00E5FF" : "#00BCD4", colorBlend);
        var inactiveColor = ApplyColorTransform("#627D98", colorBlend);

        return Border(
                FlexColumn(
                    TextBlock(label).FontSize(11).SemiBold(),
                    Border(TextBlock(string.Empty))
                        .Width(122)
                        .Height(16)
                        .CornerRadius(8)
                        .Background(isActive ? activeColor : inactiveColor),
                    TextBlock(isActive ? "AUTO" : "IDLE").FontSize(10)
                ) with { RowGap = 3 }
            ).Padding(4).Background(ApplyColorTransform("#102A43", colorBlend)).CornerRadius(6)
            .Canvas(left: x, top: y);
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

    private static string ApplyColorTransform(string colorHex, double colorBlend)
    {
        if (!TryParseHexColor(colorHex, out var r, out var g, out var b))
        {
            return colorHex;
        }

        colorBlend = Math.Clamp(colorBlend, 0.0, 1.0);
        var gray = (byte)Math.Clamp((int)(0.299 * r + 0.587 * g + 0.114 * b), 0, 255);

        var outR = (byte)Math.Clamp((int)(gray + ((r - gray) * colorBlend)), 0, 255);
        var outG = (byte)Math.Clamp((int)(gray + ((g - gray) * colorBlend)), 0, 255);
        var outB = (byte)Math.Clamp((int)(gray + ((b - gray) * colorBlend)), 0, 255);

        return $"#{outR:X2}{outG:X2}{outB:X2}";
    }

    private static bool TryParseHexColor(string colorHex, out byte r, out byte g, out byte b)
    {
        r = 0;
        g = 0;
        b = 0;

        if (string.IsNullOrWhiteSpace(colorHex))
        {
            return false;
        }

        var hex = colorHex.TrimStart('#');
        if (hex.Length != 6)
        {
            return false;
        }

        if (!byte.TryParse(hex[0..2], System.Globalization.NumberStyles.HexNumber, null, out r))
        {
            return false;
        }

        if (!byte.TryParse(hex[2..4], System.Globalization.NumberStyles.HexNumber, null, out g))
        {
            return false;
        }

        return byte.TryParse(hex[4..6], System.Globalization.NumberStyles.HexNumber, null, out b);
    }

    private static double Lerp(double from, double to, double amount) => from + ((to - from) * amount);
}
