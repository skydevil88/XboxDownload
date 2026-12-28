using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.Input;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using DynamicData;
using XboxDownload.Helpers.Network;
using XboxDownload.Helpers.Resources;
using XboxDownload.Helpers.System;
using XboxDownload.Helpers.UI;
using XboxDownload.Services;

namespace XboxDownload.ViewModels;

public partial class MainWindowViewModel(
    TrayIconService trayIconService,
    ServiceViewModel serviceViewModel,
    SpeedTestViewModel speedTestViewModel,
    HostViewModel hostViewModel,
    CdnViewModel cdnViewModel,
    StorageViewModel storageViewModel,
    StoreViewModel storeViewModel,
    ToolsViewModel toolsViewModel)
    : ObservableObject
{
    private TrayIconService TrayIconService { get; } = trayIconService;
    private ServiceViewModel ServiceViewModel { get; } = serviceViewModel;
    private SpeedTestViewModel SpeedTestViewModel { get; } = speedTestViewModel;
    public HostViewModel HostViewModel { get; } = hostViewModel;
    public CdnViewModel CdnViewModel { get; } = cdnViewModel;
    public StorageViewModel StorageViewModel { get; } = storageViewModel;
    private StoreViewModel StoreViewModel { get; } = storeViewModel;
    private ToolsViewModel ToolsViewModel { get; } = toolsViewModel;

    [ObservableProperty]
    public partial int SelectedTabIndex { get; set; }

    public static bool IsWindows => OperatingSystem.IsWindows();

    partial void OnSelectedTabIndexChanged(int value)
    {
        if (value == 5)
        {
            StoreViewModel.ReloadGamePass();
        }
        else if (value == 6)
        {
            if (ToolsViewModel.DrivePaths.Count == 0)
                _ = ToolsViewModel.RefreshDrives();
            ToolsViewModel.EnableUsbWatcherIfNeeded();
        }
    }


    [RelayCommand]
    private void SwitchLanguage(string language)
    {
        if (Application.Current is not App app || string.Equals(App.Settings.Language, language))
            return;

        var dictionaries = app.Resources.MergedDictionaries;

        var oldLang = dictionaries
            .OfType<ResourceInclude>()
            .FirstOrDefault(x => x.Source?.ToString().Contains("/Resources/Languages/") == true);

        if (oldLang != null)
            dictionaries.Remove(oldLang);

        var langDict = new ResourceInclude(new Uri($"resm:Styles?assembly={nameof(XboxDownload)}"))
        {
            Source = new Uri($"avares://{nameof(XboxDownload)}/Resources/Languages/{language}.axaml")
        };

        dictionaries.Add(langDict);

        App.Settings.Language = language;
        SettingsManager.Save(App.Settings);

        // 更新 ObservableCollection 语言
        foreach (var filter in SpeedTestViewModel.LocationFilters)
        {
            filter.Display = ResourceHelper.GetString($"SpeedTest.{filter.Key}");
        }

        foreach (var option in SpeedTestViewModel.ImportOptions)
        {
            option.Display = ResourceHelper.GetString($"SpeedTest.ImportIp.{option.Key}.Display");
            option.Hint = ResourceHelper.GetString($"SpeedTest.ImportIp.{option.Key}.Hint");

            if (option.Key != SpeedTestViewModel.SelectedImportOption?.Key) continue;
            SpeedTestViewModel.HeaderText = option.Display;
            SpeedTestViewModel.WatermarkText = option.Hint;
        }

        foreach (var file in SpeedTestViewModel.SpeedTestFiles)
        {
            file.Display = ResourceHelper.GetString($"SpeedTest.TestFile.{file.Key}");
        }

        SpeedTestViewModel.LanguageChanged();

        if (string.IsNullOrEmpty(SpeedTestViewModel.SelectedImportOption?.Target))
        {
            SpeedTestViewModel.IpSource.Clear();
            SpeedTestViewModel.TargetTestUrl = string.Empty;
            foreach (var option in SpeedTestViewModel.LocationFilters)
            {
                option.IsVisible = App.IsSimplifiedChinese
                    ? option.Key is "ChinaTelecom" or "ChinaUnicom" or "ChinaMobile"
                    : option.Key is not ("ChinaTelecom" or "ChinaUnicom" or "ChinaMobile");
            }
        }

        ServiceViewModel.LanguageChanged();
        SpeedTestViewModel.IsUploadAkamaiIpsVisible = SpeedTestViewModel.SelectedImportOption!.Key.StartsWith("Akamai") && App.IsSimplifiedChinese;
        SpeedTestViewModel.IsLockChinaCdnVisible = SpeedTestViewModel.SelectedImportOption!.Key == "XboxCn1" && App.IsSimplifiedChinese && OperatingSystem.IsWindows();
        StoreViewModel.LanguageChanged();
        ToolsViewModel.LanguageChanged();

        App.TrayIconService.UpdateToolTip();
    }

    [RelayCommand]
    private void SwitchTheme(string theme)
    {
        if (Application.Current is App app)
        {
            var themeVariant = theme switch
            {
                "Light" => ThemeVariant.Light,
                "Dark" => ThemeVariant.Dark,
                _ => ThemeVariant.Default
            };

            app.RequestedThemeVariant = themeVariant;
        }

        App.Settings.Theme = theme;
        SettingsManager.Save(App.Settings);

        foreach (var item in StoreViewModel.PlatformDownloadInfo)
        {
            item.NotifyThemeChanged();
        }
    }

    [RelayCommand]
    private static async Task InstallRootCertificateAsync()
    {
        if (!OperatingSystem.IsWindows() && !Program.UnixUserIsRoot())
        {
            await DialogHelper.ShowInfoDialogAsync(
                ResourceHelper.GetString("Menu.RootCertificate.DialogInstallTitle"),
                ResourceHelper.GetString("Menu.RootCertificate.DialogFailedMessage"),
                Icon.Error);
            return;
        }

        await CertificateHelper.CreateRootCertificate(true);

        if (File.Exists(CertificateHelper.RootPfxPath) && File.Exists(CertificateHelper.RootCrtPath))
        {
            await DialogHelper.ShowInfoDialogAsync(
                ResourceHelper.GetString("Menu.RootCertificate.DialogInstallTitle"),
                ResourceHelper.GetString("Menu.RootCertificate.DialogInstallMessage"),
                Icon.Success);
        }
        else
        {
            await DialogHelper.ShowInfoDialogAsync(
                ResourceHelper.GetString("Menu.RootCertificate.DialogInstallTitle"),
                ResourceHelper.GetString("Menu.RootCertificate.DialogInstallFailedMessage"),
                Icon.Error);
        }
    }

    [RelayCommand]
    private static async Task UninstallRootCertificateAsync()
    {
        if (!OperatingSystem.IsWindows() && !Program.UnixUserIsRoot())
        {
            await DialogHelper.ShowInfoDialogAsync(
                ResourceHelper.GetString("Menu.RootCertificate.DialogUninstallTitle"),
                ResourceHelper.GetString("Menu.RootCertificate.DialogFailedMessage"),
                Icon.Error);
            return;
        }

        await CertificateHelper.DeleteRootCertificateAsync();

        await DialogHelper.ShowInfoDialogAsync(
            ResourceHelper.GetString("Menu.RootCertificate.DialogUninstallTitle"),
            ResourceHelper.GetString("Menu.RootCertificate.DialogUninstallMessage"),
            Icon.Success);
    }

    [RelayCommand]
    public async Task ExitAsync()
    {
        if (Application.Current?.ApplicationLifetime 
            is IClassicDesktopStyleApplicationLifetime desktop)
        {
            await OnShutdownAsync();
            desktop.Shutdown();
        }
    }

    public async Task OnShutdownAsync()
    {
        if (ServiceViewModel.IsListening)
            await ServiceViewModel.ToggleListeningAsync();
        
        ToolsViewModel.Dispose();
        TrayIconService.Dispose();
    }

    [RelayCommand]
    private static async Task CheckUpdate()
    {
        await UpdateService.Start();
    }

    [RelayCommand]
    private static async Task AppDownload(string parameter)
    {
        await HttpClientHelper.OpenUrlAsync(parameter);
    }
}
