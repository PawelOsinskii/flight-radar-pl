using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text;

namespace Api;

/// <summary>Requests to airline websites. The interface lets tests plug in saved responses (no internet).</summary>
public interface IWeb
{
    Task<string> Get(string url, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default);
    Task<string> PostJson(string url, string json, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default);
}

/// <summary>
/// Politely: one request at a time per server with at least a 0.8 s pause, a normal browser user agent. Only the Travelpayouts API, made for
/// programs, gets up to four at once, and under 180 a minute – its lowest limit.
/// </summary>
public sealed class Web(HttpClient http) : IWeb
{
    static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new();
    static readonly ConcurrentDictionary<string, DateTime> NextCall = new();
    const string Programs = "api.travelpayouts.com";
    public static TimeSpan Gap { get; set; } = TimeSpan.FromMilliseconds(800);
    const string Agent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36";

    public Task<string> Get(string url, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default) =>
        Send(() =>
        {
            var m = new HttpRequestMessage(HttpMethod.Get, url);
            foreach (var (k, v) in headers ?? new Dictionary<string, string>()) m.Headers.TryAddWithoutValidation(k, v);
            return m;
        }, ct);

    public Task<string> PostJson(string url, string json, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default) =>
        Send(() =>
        {
            var m = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            foreach (var (k, v) in headers ?? new Dictionary<string, string>()) m.Headers.TryAddWithoutValidation(k, v);
            return m;
        }, ct);

    async Task<string> Send(Func<HttpRequestMessage> make, CancellationToken ct)
    {
        using var request = make();
        var host = request.RequestUri!.Host;
        var gate = Gates.GetOrAdd(host, _ => new SemaphoreSlim(host == Programs ? 4 : 1));
        await gate.WaitAsync(ct);
        try
        {
            if (host == Programs)
            {
                // several at once: each takes the next free moment
                var gap = Gap * 0.44;
                DateTime mine;
                lock (Gates) { mine = new[] { NextCall.GetValueOrDefault(host), DateTime.UtcNow }.Max(); NextCall[host] = mine + gap; }
                if (mine > DateTime.UtcNow) await Task.Delay(mine - DateTime.UtcNow is var w && w > TimeSpan.Zero ? w : TimeSpan.Zero, ct);
            }
            else if (NextCall.GetValueOrDefault(host) - DateTime.UtcNow is var wait && wait > TimeSpan.Zero) await Task.Delay(wait, ct);
            request.Headers.UserAgent.ParseAdd(Agent);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.AcceptLanguage.ParseAdd("pl-PL,pl;q=0.9");
            using var response = await http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode) throw new WebFailure(host, (int)response.StatusCode);
            return body;
        }
        finally
        {
            if (host != Programs) NextCall[host] = DateTime.UtcNow + Gap;
            gate.Release();
        }
    }
}

public sealed class WebFailure(string host, int status) : Exception($"{host} answered with status {status}")
{
    public int Status { get; } = status;
}
