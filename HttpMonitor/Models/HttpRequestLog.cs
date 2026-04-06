using System;
using System.Collections.Generic;

namespace HttpMonitor.Models;

public class HttpRequestLog
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string Method { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Headers { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string Response { get; set; } = string.Empty;
    public long Duration { get; set; } // milliseconds
    public string Source { get; set; } = "Server"; // "Server" or "Client"
}

public class RequestStatistics
{
    public int TotalRequests { get; set; }
    public int GetRequests { get; set; }
    public int PostRequests { get; set; }
    public double AverageResponseTime { get; set; }
    public Dictionary<int, int> StatusCodeCounts { get; set; } = new();
}

public class RequestLoadData
{
    public DateTime Timestamp { get; set; }
    public int Count { get; set; }
}

public class ApiMessage
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Message { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
