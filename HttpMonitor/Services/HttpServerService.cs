using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using Avalonia.Threading;
using HttpMonitor.Models;

namespace HttpMonitor.Services;

public class HttpServerService
{
    private HttpListener? _httpListener;
    private CancellationTokenSource? _cancellationTokenSource;
    private Task? _listenerTask;
    public ObservableCollection<HttpRequestLog> RequestLogs { get; } = new();
    public ObservableCollection<ApiMessage> StoredMessages { get; } = new();
    private int _requestCount = 0;
    private DateTime _startTime = DateTime.Now;

    public event Action<string>? LogMessage;

    public bool IsRunning => _httpListener?.IsListening ?? false;

    public async Task StartAsync(int port)
    {
        if (IsRunning)
        {
            LogMessage?.Invoke("Сервер уже запущен");
            return;
        }

        try
        {
            _httpListener = new HttpListener();
            _httpListener.Prefixes.Add($"http://localhost:{port}/");
            _httpListener.Start();

            _cancellationTokenSource = new CancellationTokenSource();
            _startTime = DateTime.Now;
            _requestCount = 0;

            _listenerTask = ListenForRequestsAsync(_cancellationTokenSource.Token);
            LogMessage?.Invoke($"✓ Сервер запущен на порту {port}");
        }
        catch (Exception ex)
        {
            LogMessage?.Invoke($"✗ Ошибка при запуске сервера: {ex.Message}");
        }
    }

    public async Task StopAsync()
    {
        if (!IsRunning)
            return;

        try
        {
            _cancellationTokenSource?.Cancel();
            _httpListener?.Stop();
            if (_listenerTask != null)
                await _listenerTask;
            LogMessage?.Invoke("✓ Сервер остановлен");
        }
        catch (Exception ex)
        {
            LogMessage?.Invoke($"✗ Ошибка при остановке сервера: {ex.Message}");
        }
    }

    private async Task ListenForRequestsAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested && IsRunning)
            {
                var context = await _httpListener!.GetContextAsync().ConfigureAwait(false);
                _ = HandleRequestAsync(context, cancellationToken);
            }
        }
        catch (HttpListenerException) { }
        catch (ObjectDisposedException) { }
        catch (Exception ex)
        {
            LogMessage?.Invoke($"✗ Ошибка слушателя: {ex.Message}");
        }
    }

    private async Task HandleRequestAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        var startTime = DateTime.Now;
        try
        {
            var request = context.Request;
            var response = context.Response;

            // Read request body
            string requestBody = "";
            if (request.HasEntityBody)
            {
                using (var reader = new StreamReader(request.InputStream, request.ContentEncoding))
                {
                    requestBody = await reader.ReadToEndAsync();
                }
            }

            // Create log entry
            var requestLog = new HttpRequestLog
            {
                Method = request.HttpMethod,
                Url = request.Url?.ToString() ?? "",
                Headers = string.Join("; ", request.Headers.AllKeys),
                Body = requestBody,
                Source = "Server"
            };

            string responseBody = "";

            // Handle different HTTP methods
            if (request.HttpMethod == "GET")
            {
                var stats = GetStatistics();
                var uptime = DateTime.Now - _startTime;
                var responseData = new
                {
                    status = "Server is running",
                    totalRequests = _requestCount,
                    uptime = $"{uptime.Hours}h {uptime.Minutes}m {uptime.Seconds}s",
                    statistics = stats
                };
                responseBody = JsonSerializer.Serialize(responseData);
                response.StatusCode = 200;
                requestLog.StatusCode = 200;
            }
            else if (request.HttpMethod == "POST")
            {
                try
                {
                    var messageData = JsonSerializer.Deserialize<JsonElement>(requestBody);
                    if (messageData.TryGetProperty("message", out var messageProp))
                    {
                        var message = new ApiMessage { Message = messageProp.GetString() ?? "" };
                        StoredMessages.Add(message);
                        
                        var responseData = new { id = message.Id, message = "Message stored successfully" };
                        responseBody = JsonSerializer.Serialize(responseData);
                        response.StatusCode = 201;
                        requestLog.StatusCode = 201;
                    }
                    else
                    {
                        responseBody = JsonSerializer.Serialize(new { error = "No message provided" });
                        response.StatusCode = 400;
                        requestLog.StatusCode = 400;
                    }
                }
                catch
                {
                    responseBody = JsonSerializer.Serialize(new { error = "Invalid JSON" });
                    response.StatusCode = 400;
                    requestLog.StatusCode = 400;
                }
            }
            else
            {
                responseBody = JsonSerializer.Serialize(new { error = "Method not allowed" });
                response.StatusCode = 405;
                requestLog.StatusCode = 405;
            }

            requestLog.Response = responseBody;
            requestLog.Duration = (long)(DateTime.Now - startTime).TotalMilliseconds;
            _requestCount++;

            // Send response
            response.ContentType = "application/json";
            var buffer = Encoding.UTF8.GetBytes(responseBody);
            response.ContentLength64 = buffer.Length;
            await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
            response.OutputStream.Close();

            // Log the request
            MainThread.RunOnMainThread(() =>
            {
                RequestLogs.Insert(0, requestLog);
                LogMessage?.Invoke($"{request.HttpMethod} {request.Url?.PathAndQuery} [{response.StatusCode}] ({requestLog.Duration}ms)");
            });
        }
        catch (Exception ex)
        {
            LogMessage?.Invoke($"✗ Ошибка обработки запроса: {ex.Message}");
        }
    }

    private RequestStatistics GetStatistics()
    {
        var stats = new RequestStatistics();

        foreach (var log in RequestLogs)
        {
            stats.TotalRequests++;
            if (log.Method == "GET") stats.GetRequests++;
            else if (log.Method == "POST") stats.PostRequests++;

            if (!stats.StatusCodeCounts.ContainsKey(log.StatusCode))
                stats.StatusCodeCounts[log.StatusCode] = 0;
            stats.StatusCodeCounts[log.StatusCode]++;
        }

        if (RequestLogs.Count > 0)
        {
            long totalDuration = 0;
            foreach (var log in RequestLogs)
                totalDuration += log.Duration;
            stats.AverageResponseTime = totalDuration / (double)RequestLogs.Count;
        }

        return stats;
    }

    public void SaveLogsToFile(string filePath)
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("HTTP Request Logs");
            sb.AppendLine(new string('=', 80));
            sb.AppendLine($"Exported: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();

            foreach (var log in RequestLogs)
            {
                sb.AppendLine($"ID: {log.Id}");
                sb.AppendLine($"Timestamp: {log.Timestamp:yyyy-MM-dd HH:mm:ss.fff}");
                sb.AppendLine($"Method: {log.Method}");
                sb.AppendLine($"URL: {log.Url}");
                sb.AppendLine($"Status: {log.StatusCode}");
                sb.AppendLine($"Duration: {log.Duration}ms");
                if (!string.IsNullOrEmpty(log.Body))
                    sb.AppendLine($"Request Body: {log.Body}");
                if (!string.IsNullOrEmpty(log.Response))
                    sb.AppendLine($"Response: {log.Response}");
                sb.AppendLine(new string('-', 80));
            }

            File.WriteAllText(filePath, sb.ToString());
            LogMessage?.Invoke($"✓ Логи сохранены в {filePath}");
        }
        catch (Exception ex)
        {
            LogMessage?.Invoke($"✗ Ошибка сохранения логов: {ex.Message}");
        }
    }
}

// Helper class for thread-safe UI updates
public static class MainThread
{
    public static Action<Action>? SynchronousInvoke { get; set; }

    public static void RunOnMainThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
        }
        else
        {
            Dispatcher.UIThread.Post(action);
        }
    }
}
