using Microsoft.Win32;
using Observer.ControlCenter.Services;
using System.Text.Json.Nodes;

internal sealed partial class Workspace
{
    private const string RegistryPath = @"Software\KingProjects12\ObserverControlCenter";
    private string themeId = "classic", language = "ru";
    private bool snow = true;
    private object[] themes = [];
    private string updateStatus = "", releaseNotes = "";
    private readonly UpdateSettings stableUpdates = UpdateSettingsStore.Load();

    private void ReadPreferences()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
            language = UiText.ResolveRussian(key?.GetValue("Language") as string) ? "ru" : "en";
            themeId = ThemeCatalog.Get(key?.GetValue("AppearanceTheme") as string).Id;
            snow = key?.GetValue("ThemeSnow") is not int flag || flag != 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { Log(UiText.T("Interface settings are unavailable.","Настройки интерфейса недоступны.")); }
        UiText.ApplyLanguage(language);
        themes = ThemeCatalog.All.Select(theme => new {
            id = theme.Id, name = theme.Name, accent = theme.Accent, panel = theme.Panel, field = theme.Field,
            bg = theme.Background, secondary = theme.Secondary, stroke = theme.Stroke, end = theme.End, snow = theme.HasSnow
        }).ToArray();
    }

    private object SavePreferences(JsonObject args)
    {
        string id = ReadArg(args,"theme"), culture = ReadArg(args,"language");
        if (!ThemeCatalog.All.Any(theme => theme.Id == id) || culture is not ("ru" or "en"))
            throw new ArgumentException(UiText.T("Select a theme and a language from the list.","Выберите тему и язык из списка."));
        bool enableSnow = args["snow"]?.GetValue<bool>() ?? snow;
        using var key = Registry.CurrentUser.CreateSubKey(RegistryPath);
        if (id != themeId) key.SetValue("AppearanceTheme",id,RegistryValueKind.String);
        if (enableSnow != snow) key.SetValue("ThemeSnow",enableSnow ? 1 : 0,RegistryValueKind.DWord);
        if (culture != language) key.SetValue("Language",culture == "ru" ? "russian" : "english",RegistryValueKind.String);
        ReadPreferences();
        Notify();
        return new { accepted = true };
    }

    private object CheckReleases() => Start("updates.check",(ct,progress) =>
    {
        progress(UiText.T("Checking GitHub", "Проверка GitHub"),0,0);
        var found = GitHubReleaseClient.CheckAsync(UpdateInstaller.OfficialRepository,ct).GetAwaiter().GetResult();
        lock (gate)
        {
            updateStatus = found == null
                ? UiText.T("No newer stable version found.", "Более свежих стабильных версий нет.")
                : UiText.T("Available: ", "Доступно: ") + found.Tag;
            releaseNotes = found == null ? "" : UiText.SelectNotes(found.Notes,UiText.IsRussian);
            Log(updateStatus);
        }
        return null;
    });
}
