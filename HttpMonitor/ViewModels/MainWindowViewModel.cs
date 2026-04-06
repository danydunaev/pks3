using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HttpMonitor.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    [ObservableProperty]
    private string selectedTab = "Server";

    public ServerViewModel ServerViewModel { get; } = new();
    public ClientViewModel ClientViewModel { get; } = new();

    public MainWindowViewModel()
    {
        ClientViewModel.SetServerViewModel(ServerViewModel);
    }
}
