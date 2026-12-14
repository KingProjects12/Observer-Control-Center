using System.Windows;
using System.Windows.Controls;
using KeeneticObserver;
using Observer.ControlCenter.Services;

namespace Observer.ControlCenter;

internal sealed class NetworkFilterEditor : StackPanel
{
    internal TextBox Input { get; }
    internal string Text { get => Input.Text; set => Input.Text = value; }

    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ObserverControlCenter.FineGridPreview");
    internal static string NatPath => Path.Combine(SettingsDirectory, "nat-network-filters.txt");
    internal static string AnalysisPath => Path.Combine(SettingsDirectory, "analysis-network-filters.txt");

    internal NetworkFilterEditor(string path, string? initialValue = null)
    {
        Children.Add(new TextBlock { Text = UiText.T("Destination networks (IPv4 CIDR)", "Сети назначения (IPv4 CIDR)") });
        var row = new WrapPanel();
        Children.Add(row);
        Input = new TextBox { MinWidth = 225, Margin = new Thickness(0, 3, 8, 3) };
        row.Children.Add(Input);
        var save = new Button { Content = UiText.T("Save filters", "Сохранить фильтры"),
            Margin = new Thickness(0, 3, 0, 3) };
        save.SetResourceReference(StyleProperty, "FlatButton");
        row.Children.Add(save);
        var hint = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        Children.Add(hint);
        string help = UiText.T("Separate networks with commas. Leave blank for all destinations.",
            "Введите сети через запятую. Пустое поле показывает все назначения.");
        hint.Text = help;
        Input.TextChanged += (_, _) => hint.Text = help;
        try { Text = initialValue ?? (File.Exists(path) ? File.ReadAllText(path).Trim() : ""); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { hint.Text = ex.Message; }
        save.Click += (_, _) =>
        {
            string? temporary = null;
            try
            {
                string normalized = NetworkFilters.Parse(Text).Text;
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(temporary, normalized);
                File.Move(temporary, path, true);
                Text = normalized;
                hint.Text = normalized.Length == 0 ? UiText.T("Saved. All destinations.", "Сохранено. Все назначения.")
                    : UiText.T("Filters saved.", "Фильтры сохранены.");
            }
            catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException) { hint.Text = ex.Message; }
            finally
            {
                if (temporary != null && File.Exists(temporary))
                    try { File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        };
    }
}
