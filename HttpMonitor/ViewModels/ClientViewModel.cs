using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using HttpMonitor.Models;
using HttpMonitor.Services;

namespace HttpMonitor.ViewModels;

public partial class ClientViewModel : ViewModelBase
{
    private readonly HttpClientService _clientService;
    private ServerViewModel? _serverVM;

    [ObservableProperty]
    private string url = "http://localhost:8080";

    [ObservableProperty]
    private string method = "GET";

    [ObservableProperty]
    private string requestBody = "";

    [ObservableProperty]
    private string response = "";

    [ObservableProperty]
    private string logs = "";

    [ObservableProperty]
    private bool isLoading = false;

    public ObservableCollection<HttpRequestLog> RequestLogs { get; }
    
    public ObservableCollection<string> Methods { get; } = new() { "GET", "POST" };

    public ClientViewModel()
    {
        _clientService = new HttpClientService();
        RequestLogs = _clientService.RequestLogs;

        MainThread.SynchronousInvoke = action => action();
        _clientService.LogMessage += OnLogMessage;
    }

    public void SetServerViewModel(ServerViewModel serverVM)
    {
        _serverVM = serverVM;
        _clientService.SetSharedRequestLogs(_serverVM.RequestLogs);
    }

    [RelayCommand]
    private async Task SendRequest()
    {
        if (string.IsNullOrWhiteSpace(Url))
        {
            Response = "Error: URL is required";
            return;
        }

        if (Method.ToUpper() == "POST" && !_clientService.ValidateJson(RequestBody))
        {
            Response = "Error: Invalid JSON format";
            return;
        }

        try
        {
            IsLoading = true;
            var response = await _clientService.SendRequestAsync(Url, Method, RequestBody);
            
            try
            {
                var doc = System.Text.Json.JsonDocument.Parse(response);
                var options = new System.Text.Json.JsonSerializerOptions { WriteIndented = true };
                Response = System.Text.Json.JsonSerializer.Serialize(doc.RootElement, options);
            }
            catch
            {
                Response = response;
            }
        }
        catch (Exception ex)
        {
            Response = $"Error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void ClearResponse()
    {
        Response = "";
    }

    [RelayCommand]
    private void ClearLogs()
    {
        Logs = "";
        RequestLogs.Clear();
    }

    private void OnLogMessage(string message)
    {
        Logs += $"[{DateTime.Now:HH:mm:ss}] {message}\n";
        var lines = Logs.Split('\n');
        if (lines.Length > 1000)
        {
            Logs = string.Join("\n", lines, lines.Length - 1000, 1000);
        }
    }
}
