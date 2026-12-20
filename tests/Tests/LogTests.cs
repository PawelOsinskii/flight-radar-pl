using System.Net;
using System.Text.Json;
using Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tests;

public class LogTests
{
    static JsonElement Line(LogLevel level, string message, Exception? e = null)
    {
        var w = new StringWriter();
        new CloudLogFormatter().Write(new Microsoft.Extensions.Logging.Abstractions.LogEntry<string>(level, "Api.Sources", new EventId(0), message, e, (s, _) => s), null, w);
        var text = w.ToString();
        Assert.Single(text.TrimEnd('\n', '\r').Split('\n'));          // one line per entry, whatever is inside
        return JsonDocument.Parse(text).RootElement;
    }

    [Fact]
    public void Each_entry_is_one_json_line_with_a_severity_cloud_logging_understands()
    {
        var info = Line(LogLevel.Information, "Pruned 3 old answers");
        Assert.Equal("INFO", info.GetProperty("severity").GetString());
        Assert.Equal("Pruned 3 old answers", info.GetProperty("message").GetString());
        Assert.Equal("Api.Sources", info.GetProperty("category").GetString());
        Assert.False(info.TryGetProperty("@type", out _));

        var warn = Line(LogLevel.Warning, "Wizz Air did not answer");
        Assert.Equal("WARNING", warn.GetProperty("severity").GetString());
    }

    [Fact]
    public void An_error_carries_the_whole_exception_so_error_reporting_can_group_it()
    {
        Exception e;
        try { throw new InvalidOperationException("boom \"quoted\"\nsecond line"); } catch (Exception x) { e = x; }
        var err = Line(LogLevel.Error, "Unhandled error on GET /api/x", e);
        Assert.Equal("ERROR", err.GetProperty("severity").GetString());
        var msg = err.GetProperty("message").GetString()!;
        Assert.StartsWith("Unhandled error on GET /api/x\nSystem.InvalidOperationException: boom \"quoted\"", msg);
        Assert.Contains("at Tests.LogTests", msg);                    // the stack trace
        Assert.EndsWith("ReportedErrorEvent", err.GetProperty("@type").GetString());
        Assert.True(err.GetProperty("serviceContext").TryGetProperty("service", out _));
    }

    [Fact]
    public async Task An_unexpected_error_is_logged_with_method_and_path_only_and_the_page_gets_a_short_message()
    {
        var logs = new ListLogger();
        var b = WebApplication.CreateBuilder();
        b.WebHost.UseTestServer();
        b.Logging.ClearProviders().AddProvider(logs);
        await using var app = b.Build();
        app.UseLanguage();
        app.UseFriendlyErrors();
        app.MapGet("/api/broken", string () => throw new InvalidOperationException("database is gone"));
        await app.StartAsync();
        var c = app.GetTestClient();

        var r = await c.GetAsync("/api/broken?from=WAW&secret=x");
        Assert.Equal(HttpStatusCode.InternalServerError, r.StatusCode);
        Assert.Equal("Something went wrong on our side – please try again in a moment.",
            JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("error").GetString());
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/broken");
        req.Headers.Add("X-Lang", "pl");
        Assert.Contains("Coś poszło nie tak", await (await c.SendAsync(req)).Content.ReadAsStringAsync());

        var (_, level, text, error) = logs.All.First(x => x.Category == "Api.Errors");
        Assert.Equal(LogLevel.Error, level);
        Assert.Equal("Unhandled error on GET /api/broken", text);     // no query string
        Assert.Equal("database is gone", error!.Message);
    }

    sealed class ListLogger : ILoggerProvider
    {
        public List<(string Category, LogLevel Level, string Text, Exception? Error)> All { get; } = [];
        public ILogger CreateLogger(string category) => new One(this, category);
        public void Dispose() { }
        sealed class One(ListLogger p, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel l) => true;
            public void Log<TState>(LogLevel l, EventId id, TState s, Exception? e, Func<TState, Exception?, string> f) { lock (p.All) p.All.Add((category, l, f(s, e), e)); }
        }
    }
}
