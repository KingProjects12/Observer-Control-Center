using Microsoft.Win32;
using Observer.ControlCenter.Services;
using System.Text.Json.Nodes;

internal sealed partial class Workspace
{
    private const string RegistryPath = @"Software\KingProjects12\ObserverControlCenter";
    private string themeId = "classic", language = "ru";
    private bool snow = true;
    private bool useHttps = true;
    private string ProtocolPath => Path.Combine(profile,"collector-protocol.txt");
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

    private void ReadProtocol()
    {
        try { useHttps=ReadSetting(ProtocolPath)!="http"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            useHttps=true;
            Log(UiText.T("Could not read the saved protocol. HTTPS selected.","Не удалось прочитать протокол. Выбран HTTPS."));
        }
    }

    private object SaveProtocol(JsonObject args)
    {
        bool value=args["https"]?.GetValue<bool>() ??
            throw new ArgumentException(UiText.T("Choose a protocol.","Выберите протокол."));
        if (value==useHttps) return new { accepted=true };
        Directory.CreateDirectory(profile);
        string target=ProtocolPath;
        string stage=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(stage,value ? "https" : "http");
            string current=ReadSetting(target);
            if (current is not ("" or "https" or "http") || (current!="http")!=useHttps)
                throw new InvalidOperationException(UiText.T("Check the saved connection protocol and refresh.",
                    "Проверьте сохранённый протокол подключения и обновите данные."));
            File.Move(stage,target,true);
            useHttps=value;
            Notify();
            return new { accepted=true };
        }
        finally { if(File.Exists(stage)) File.Delete(stage); }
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
        ReadViews();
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
