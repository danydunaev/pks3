using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using HttpMonitor.Models;
using HttpMonitor.Services;

namespace HttpMonitor.ViewModels;

public partial class ServerViewModel : ViewModelBase
{
    private readonly HttpServerService _serverService;

    [ObservableProperty]
    private int port = 8080;

    [ObservableProperty]
    private string logs = "";

    [ObservableProperty]
    private bool isServerRunning = false;

    [ObservableProperty]
    private int totalRequests = 0;

    [ObservableProperty]
    private int getRequests = 0;

    [ObservableProperty]
    private int postRequests = 0;

    [ObservableProperty]
    private double averageResponseTime = 0;

    [ObservableProperty]
    private string selectedFilter = "All"; // All, GET, POST

    [ObservableProperty]
    private string selectedStatusFilter = "All"; // All, 2xx, 4xx, 5xx

    public ObservableCollection<ChartBarData> ChartData { get; } = new();
    private DateTime _lastChartUpdate = DateTime.Now;

    public ObservableCollection<HttpRequestLog> RequestLogs { get; }
    public ObservableCollection<HttpRequestLog> FilteredRequestLogs { get; } = new();
    public ObservableCollection<ApiMessage> StoredMessages { get; }
    public ObservableCollection<string> FilterOptions { get; } = new() { "All", "GET", "POST" };
    public ObservableCollection<string> StatusFilterOptions { get; } = new() { "All", "2xx", "4xx", "5xx" };

    private void UpdateStatistics()
    {
        TotalRequests = RequestLogs.Count;
        GetRequests = RequestLogs.Count(r => r.Method == "GET");
        PostRequests = RequestLogs.Count(r => r.Method == "POST");
        AverageResponseTime = RequestLogs.Count > 0 ? RequestLogs.Average(r => r.Duration) : 0;
    }

    private void ApplyFilters()
    {
        FilteredRequestLogs.Clear();
        
        var filtered = RequestLogs.AsEnumerable();

        // Filter by method
        if (SelectedFilter != "All")
            filtered = filtered.Where(r => r.Method == SelectedFilter);

        // Filter by status code
        if (SelectedStatusFilter != "All")
        {
            filtered = SelectedStatusFilter switch
            {
                "2xx" => filtered.Where(r => r.StatusCode >= 200 && r.StatusCode < 300),
                "4xx" => filtered.Where(r => r.StatusCode >= 400 && r.StatusCode < 500),
                "5xx" => filtered.Where(r => r.StatusCode >= 500 && r.StatusCode < 600),
                _ => filtered
            };
        }

        foreach (var item in filtered.OrderByDescending(r => r.Timestamp))
            FilteredRequestLogs.Add(item);
    }

    public ServerViewModel()
    {
        _serverService = new HttpServerService();
        RequestLogs = _serverService.RequestLogs;
        StoredMessages = _serverService.StoredMessages;

        MainThread.SynchronousInvoke = action => action();
        _serverService.LogMessage += OnLogMessage;

        // Initialize chart
        InitializeChart();

        // Subscribe to collection changes to update statistics
        RequestLogs.CollectionChanged += (s, e) =>
        {
            UpdateStatistics();
            ApplyFilters();
            UpdateChart();
        };
    }

    private void InitializeChart()
    {
        // Create empty chart bars for 11 minutes (0 to 10 minutes ago)
        for (int i = 10; i >= 0; i--)
        {
            ChartData.Add(new ChartBarData 
            { 
                Label = i == 0 ? "now" : $"-{i}m",
                Value = 0,
                BarHeight = 0
            });
        }
    }

    private void UpdateChart()
    {
        // Update chart every 2 seconds to avoid performance issues
        if ((DateTime.Now - _lastChartUpdate).TotalSeconds < 2)
            return;

        _lastChartUpdate = DateTime.Now;

        // Get request counts per minute for last 10 minutes
        var now = DateTime.Now;
        var minuteData = new List<(string label, int count)>();
        
        for (int i = 10; i >= 0; i--)
        {
            var timePoint = now.AddMinutes(-i);
            var startOfMinute = timePoint.AddSeconds(-timePoint.Second).AddMilliseconds(-timePoint.Millisecond);
            var endOfMinute = startOfMinute.AddMinutes(1);
            
            var countInMinute = RequestLogs.Count(r => r.Timestamp >= startOfMinute && r.Timestamp < endOfMinute);
            minuteData.Add((i == 0 ? "now" : $"-{i}m", countInMinute));
        }

        // Calculate max value for scaling
        int maxCount = minuteData.Max(d => d.count);
        if (maxCount == 0) maxCount = 1; // Avoid division by zero
        
        const double maxBarHeight = 180; // Max height in pixels

        // Update chart bars
        for (int i = 0; i < minuteData.Count; i++)
        {
            var data = minuteData[i];
            double barHeight = (data.count / (double)maxCount) * maxBarHeight;

            if (i < ChartData.Count)
            {
                ChartData[i].Value = data.count;
                ChartData[i].Label = data.label;
                ChartData[i].BarHeight = barHeight;
            }
        }
    }

    [RelayCommand]
    private async Task StartServer()
    {
        if (!IsServerRunning)
        {
            await _serverService.StartAsync(Port);
            IsServerRunning = true;
        }
    }

    [RelayCommand]
    private async Task StopServer()
    {
        if (IsServerRunning)
        {
            await _serverService.StopAsync();
            IsServerRunning = false;
        }
    }

    [RelayCommand]
    private void SaveLogs()
    {
        var filePath = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads",
            "http_logs.txt");
        _serverService.SaveLogsToFile(filePath);
    }

    [RelayCommand]
    private void ClearLogs()
    {
        Logs = "";
        RequestLogs.Clear();
        FilteredRequestLogs.Clear();
    }

    partial void OnSelectedFilterChanged(string value)
    {
        ApplyFilters();
    }

    partial void OnSelectedStatusFilterChanged(string value)
    {
        ApplyFilters();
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
