using System;
using System.Collections.ObjectModel;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using HttpMonitor.Models;

namespace HttpMonitor.Services;

public class HttpClientService
{
    private readonly HttpClient _httpClient = new();
    public ObservableCollection<HttpRequestLog> RequestLogs { get; } = new();
    private ObservableCollection<HttpRequestLog>? _sharedRequestLogs;

    public event Action<string>? LogMessage;

    public void SetSharedRequestLogs(ObservableCollection<HttpRequestLog> sharedLogs)
    {
        _sharedRequestLogs = sharedLogs;
    }

    public async Task<string> SendRequestAsync(string url, string method, string body = "")
    {
        var startTime = DateTime.Now;
        var requestLog = new HttpRequestLog
        {
            Method = method,
            Url = url,
            Body = body,
            Source = "Client"
        };

        try
        {
            HttpResponseMessage response;

            if (method.ToUpper() == "GET")
            {
                response = await _httpClient.GetAsync(url);
            }
            else if (method.ToUpper() == "POST")
            {
                var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
                response = await _httpClient.PostAsync(url, content);
            }
            else
            {
                throw new ArgumentException($"Метод {method} не поддерживается");
            }

            var responseBody = await response.Content.ReadAsStringAsync();
            requestLog.StatusCode = (int)response.StatusCode;
            requestLog.Response = responseBody;
            requestLog.Duration = (long)(DateTime.Now - startTime).TotalMilliseconds;

            MainThread.RunOnMainThread(() =>
            {
                RequestLogs.Insert(0, requestLog);
                _sharedRequestLogs?.Insert(0, requestLog);
                LogMessage?.Invoke($"✓ {method} {url} [{response.StatusCode}] ({requestLog.Duration}ms)");
            });

            return responseBody;
        }
        catch (Exception ex)
        {
            requestLog.StatusCode = 0;
            requestLog.Response = $"Error: {ex.Message}";
            requestLog.Duration = (long)(DateTime.Now - startTime).TotalMilliseconds;

            MainThread.RunOnMainThread(() =>
            {
                RequestLogs.Insert(0, requestLog);
                _sharedRequestLogs?.Insert(0, requestLog);
                LogMessage?.Invoke($"✗ {method} {url} - Error: {ex.Message}");
            });

            throw;
        }
    }

    public bool ValidateJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return true; // Empty body is valid for GET

        try
        {
            JsonSerializer.Deserialize<JsonElement>(json);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
