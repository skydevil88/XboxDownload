using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using XboxDownload.Models.SpeedTest;

namespace XboxDownload.ViewModels.Dialog;

public partial class ManualImportIpDialogViewModel : ObservableObject
{
    private readonly SpeedTestViewModel _speedTestViewModel;

    public ManualImportIpDialogViewModel(SpeedTestViewModel speedTestViewModel)
    {
        _speedTestViewModel = speedTestViewModel;
        SelectedImportOption = ImportOptions.FirstOrDefault();
    }

    public Action? CloseDialog { get; init; }

    [ObservableProperty]
    private partial string Content { get; set; } = string.Empty;

    public ObservableCollection<ManualImportOption> ImportOptions { get; } =
    [
        new("Akamai", "Akamai"),
        new("XboxCn1", "Xbox CN1"),
        new("XboxCn2", "Xbox CN2"),
        new("XboxApp", "Xbox App"),
        new("Ps", "PlayStation")
    ];

    [ObservableProperty]
    private partial ManualImportOption? SelectedImportOption { get; set; }

    [RelayCommand]
    private void Confirm()
    {
        if (string.IsNullOrWhiteSpace(Content))
        {
            CloseDialog?.Invoke();
            return;
        }

        if (SelectedImportOption == null) return;
        _speedTestViewModel.ImportManualIpContent($"{SelectedImportOption.Key}{Environment.NewLine}{Environment.NewLine}{Content}");
        CloseDialog?.Invoke();
    }
}
