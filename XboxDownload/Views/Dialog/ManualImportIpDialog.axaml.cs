using Avalonia.Controls;
using XboxDownload.ViewModels;
using XboxDownload.ViewModels.Dialog;

namespace XboxDownload.Views.Dialog;

public partial class ManualImportIpDialog : Window
{
    public ManualImportIpDialog()
    {
        InitializeComponent();
    }

    public ManualImportIpDialog(SpeedTestViewModel speedTestViewModel)
        : this()
    {
        DataContext = new ManualImportIpDialogViewModel(speedTestViewModel)
        {
            CloseDialog = () => Close(null)
        };
    }
}
