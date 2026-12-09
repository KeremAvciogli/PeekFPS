using System.Windows;
using System.Windows.Controls;
using LibreHardwareMonitor.Hardware;
using static System.FormattableString;

namespace FPSMonitor;

/// <summary>Advanced mode: pick any LibreHardwareMonitor sensor (per-core, clocks, power, fans, voltages...).</summary>
public partial class SensorsPanel : UserControl
{
    public class Row
    {
        public required string Id { get; init; }
        public required string Hardware { get; init; }
        public required string Name { get; init; }
        public required string Value { get; init; }
        public bool Selected { get; set; }
    }

    /// <summary>One kind of sensor (Lang key Kind_*) of one device; Rows are the ones the search lets through.</summary>
    public class Group
    {
        public required string Kind { get; init; }
        public required List<Row> All { get; init; }
        public List<Row> Rows { get; set; } = [];
        public bool IsExpanded { get; set; }
        public string Title => $"{Lang.Current[Kind]} ({Rows.Count})";
    }

    public record Device(string Name, List<Group> Groups);

    // Display order of the groups; temperatures and power start open, the long per-core load lists closed.
    static readonly string[] Kinds = ["Kind_Temp", "Kind_Power", "Kind_Clock", "Kind_Load", "Kind_Memory", "Kind_Other"];
    static readonly string[] OpenAtStart = ["Kind_Temp", "Kind_Power"];

    public static string KindOf(SensorType t) => t switch
    {
        SensorType.Temperature => "Kind_Temp",
        SensorType.Power => "Kind_Power",
        SensorType.Clock or SensorType.Frequency => "Kind_Clock",
        SensorType.Load => "Kind_Load",
        SensorType.Data or SensorType.SmallData => "Kind_Memory",
        _ => "Kind_Other",
    };

    // CPU, then GPUs, then RAM (the only hardware HardwareSource opens).
    static int Order(HardwareType t) => t switch
    {
        HardwareType.Cpu => 0,
        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => 1,
        HardwareType.Memory => 2,
        _ => 3,
    };

    List<Device> devices = [];
    Settings? s;

    public SensorsPanel()
    {
        InitializeComponent();
        Lang.Current.Changed += Show; // group titles
    }

    /// <summary>Shows the sensors with their current values (a snapshot; App reloads it when the window opens).</summary>
    public void Load(IEnumerable<ISensor> sensors, Settings settings)
    {
        s = settings;
        devices = sensors.GroupBy(x => x.Hardware).OrderBy(h => Order(h.Key.HardwareType)).Select(h => new Device(h.Key.Name,
            h.GroupBy(x => KindOf(x.SensorType)).OrderBy(k => Array.IndexOf(Kinds, k.Key)).Select(k => new Group
            {
                Kind = k.Key,
                IsExpanded = OpenAtStart.Contains(k.Key),
                All = k.Select(x => new Row
                {
                    Id = x.Identifier.ToString(),
                    Hardware = x.Hardware.Name,
                    Name = x.Name,
                    Value = Format(x),
                    Selected = settings.AdvancedSensors.Contains(x.Identifier.ToString()),
                }).ToList(),
            }).ToList())).ToList();
        Filter();
    }

    // The ticked list takes effect at once; MainWindow saves and refreshes the overlay on the bubbling Checked/Unchecked.
    void Check_Click(object sender, RoutedEventArgs e) =>
        s!.AdvancedSensors = devices.SelectMany(d => d.Groups).SelectMany(g => g.All).Where(r => r.Selected).Select(r => r.Id).ToList();

    void Search_TextChanged(object sender, TextChangedEventArgs e) => Filter();

    /// <summary>The search also looks inside closed groups and opens the ones with a match.</summary>
    void Filter()
    {
        var q = Search.Text.Trim();
        foreach (var g in devices.SelectMany(d => d.Groups))
        {
            g.Rows = g.All.Where(r => q.Length == 0 || r.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                                                  || r.Hardware.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            if (q.Length > 0 && g.Rows.Count > 0) g.IsExpanded = true;
        }
        Show();
    }

    // New containers each time: they read Rows, Title and IsExpanded again (the groups keep their open state).
    void Show() => List.ItemsSource = devices.Select(d => d with { Groups = d.Groups.Where(g => g.Rows.Count > 0).ToList() })
                                             .Where(d => d.Groups.Count > 0).ToList();

    public static string Format(ISensor x) => x.Value is not float v ? "—" : x.SensorType switch
    {
        SensorType.Temperature => Invariant($"{v:0}°C"),
        SensorType.Load or SensorType.Control or SensorType.Level or SensorType.Humidity => Invariant($"{v:0}%"),
        SensorType.Clock => Invariant($"{v:0} MHz"),
        SensorType.Power => Invariant($"{v:0.0} W"),
        SensorType.Voltage => Invariant($"{v:0.000} V"),
        SensorType.Current => Invariant($"{v:0.00} A"),
        SensorType.Fan => Invariant($"{v:0} RPM"),
        SensorType.Data => Invariant($"{v:0.0} GB"),
        SensorType.SmallData => Invariant($"{v:0} MB"),
        SensorType.Throughput => Invariant($"{v / 1048576:0.0} MB/s"),
        SensorType.Frequency => Invariant($"{v:0} Hz"),
        _ => Invariant($"{v:0.##}"),
    };
}
