using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;

namespace Api;

/// <summary>
/// One JSON line per log entry, as Google Cloud Logging reads it: the level becomes "severity" (so errors can be
/// filtered and alerted on), an exception is written in full under the message (Error Reporting groups those).
/// No request data beyond the method and path is ever written – no addresses, no query strings.
/// </summary>
public sealed class CloudLogFormatter() : ConsoleFormatter(Name)
{
    public new const string Name = "cloud";
    const string ReportedError = "type.googleapis.com/google.devtools.clouderrorreporting.v1beta1.ReportedErrorEvent";

    public static string Severity(LogLevel l) => l switch
    {
        LogLevel.Trace or LogLevel.Debug => "DEBUG",
        LogLevel.Information => "INFO",
        LogLevel.Warning => "WARNING",
        LogLevel.Error => "ERROR",
        LogLevel.Critical => "CRITICAL",
        _ => "DEFAULT",
    };

    public override void Write<TState>(in LogEntry<TState> entry, IExternalScopeProvider? scopes, TextWriter output)
    {
        var message = entry.Formatter?.Invoke(entry.State, entry.Exception) ?? "";
        if (entry.Exception is { } e) message = $"{message}\n{e}";
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, new JsonWriterOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            json.WriteStartObject();
            json.WriteString("severity", Severity(entry.LogLevel));
            json.WriteString("message", message);
            json.WriteString("category", entry.Category);
            if (entry.EventId.Id != 0) json.WriteNumber("eventId", entry.EventId.Id);
            if (entry.Exception is not null && entry.LogLevel >= LogLevel.Error)
            {
                json.WriteString("@type", ReportedError);
                json.WriteStartObject("serviceContext");
                json.WriteString("service", Environment.GetEnvironmentVariable("K_SERVICE") ?? "flight-radar");
                if (Environment.GetEnvironmentVariable("K_REVISION") is { } rev) json.WriteString("version", rev);
                json.WriteEndObject();
            }
            json.WriteEndObject();
        }
        output.WriteLine(System.Text.Encoding.UTF8.GetString(buffer.ToArray()));
    }
}

public static class Logs
{
    /// <summary>In the cloud (Cloud Run sets K_SERVICE) or with Logging:Cloud = true: JSON lines for Cloud Logging.</summary>
    public static void UseCloudLogs(this WebApplicationBuilder builder)
    {
        if (Environment.GetEnvironmentVariable("K_SERVICE") is null && !builder.Configuration.GetValue<bool>("Logging:Cloud")) return;
        builder.Logging.AddConsole(o => o.FormatterName = CloudLogFormatter.Name).AddConsoleFormatter<CloudLogFormatter, ConsoleFormatterOptions>();
    }

    /// <summary>
    /// Any error nothing else caught: written to the log as an error (with the method and path – no query, no address)
    /// and answered with a short message the page shows, instead of a bare failure.
    /// </summary>
    public static void UseFriendlyErrors(this WebApplication app) => app.UseExceptionHandler(errors => errors.Run(async ctx =>
    {
        var error = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
        var log = ctx.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("Api.Errors") ?? NullLogger.Instance;
        log.LogError(error, "Unhandled error on {Method} {Path}", ctx.Request.Method, ctx.Request.Path.Value);
        ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await ctx.Response.WriteAsJsonAsync(new { error = Lang.T("Something went wrong on our side – please try again in a moment.", "Coś poszło nie tak po naszej stronie – spróbuj ponownie za chwilę.") });
    }));
}
