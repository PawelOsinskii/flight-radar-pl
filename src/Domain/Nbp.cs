using System.Text.Json;

namespace Domain;

public static class Nbp
{
    /// <summary>Tabela A NBP (api.nbp.pl/api/exchangerates/tables/A) → kod waluty → kurs średni w zł.</summary>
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
