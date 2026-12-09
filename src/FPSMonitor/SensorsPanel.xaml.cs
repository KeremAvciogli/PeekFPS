using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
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

    List<Row> rows = [];
    Settings? s;

    public SensorsPanel() => InitializeComponent();

    /// <summary>Shows the sensors with their current values (a snapshot; App reloads it when the window opens).</summary>
    public void Load(IEnumerable<ISensor> sensors, Settings settings)
    {
        s = settings;
        rows = sensors.Select(x => new Row
        {
            Id = x.Identifier.ToString(),
            Hardware = x.Hardware.Name,
            Name = x.Name,
            Value = Format(x),
            Selected = settings.AdvancedSensors.Contains(x.Identifier.ToString()),
        }).ToList();
        Grid.ItemsSource = rows;
        CollectionViewSource.GetDefaultView(rows).GroupDescriptions.Add(new PropertyGroupDescription(nameof(Row.Hardware)));
        Filter();
    }

    // The ticked list takes effect at once; MainWindow saves and refreshes the overlay on the bubbling Checked/Unchecked.
    void Check_Click(object sender, RoutedEventArgs e) =>
        s!.AdvancedSensors = rows.Where(r => r.Selected).Select(r => r.Id).ToList();

    void Search_TextChanged(object sender, TextChangedEventArgs e) => Filter();

    void Filter()
    {
        var q = Search.Text.Trim();
        CollectionViewSource.GetDefaultView(rows).Filter = o => q.Length == 0
            || ((Row)o).Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || ((Row)o).Hardware.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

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
