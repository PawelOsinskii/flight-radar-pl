using System.Text.Json;

namespace Domain;

public static class Nbp
{
    /// <summary>NBP table A (api.nbp.pl/api/exchangerates/tables/A) → currency code → average rate in PLN.</summary>
    public static Dictionary<string, decimal> Rates(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var res = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return res;
        foreach (var table in doc.RootElement.EnumerateArray())
            if (table.TryGetProperty("rates", out var rates))
                foreach (var r in rates.EnumerateArray())
                    res[r.GetProperty("code").GetString()!] = r.GetProperty("mid").GetDecimal();
        return res;
    }
}
