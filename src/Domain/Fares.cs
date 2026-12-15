namespace Domain;

public enum FareSource { Ryanair, WizzAir, Travelpayouts }

/// <summary>Lot z ceną. Wizz Air podaje najniższą cenę dnia i wszystkie godziny wylotów (Times), Ryanair – konkretny lot.</summary>
public record Fare(
    string Airline, string From, string To, DateTime Departure, DateTime? Arrival, string? FlightNumber,
    decimal Price, string Currency, FareSource Source, DateTimeOffset FetchedAt, IReadOnlyList<TimeOnly>? Times = null)
{
    public DateOnly Day => DateOnly.FromDateTime(Departure);
}

/// <summary>Połączenie bezpośrednie linii (bez cen). Since – data otwarcia nowej trasy, jeśli linia ją podaje.</summary>
public record RouteLink(string From, string To, string Airline, DateOnly? Since = null);

public static class Money
{
    /// <summary>Kwota w złotych po kursie średnim NBP (tabela A: 1 jednostka waluty = rates[waluta] zł). Brak kursu → null.</summary>
    public static decimal? Pln(decimal amount, string currency, IReadOnlyDictionary<string, decimal> rates)
    {
        if (currency.Equals("PLN", StringComparison.OrdinalIgnoreCase)) return amount;
        return rates.TryGetValue(currency.ToUpperInvariant(), out var r) ? Math.Round(amount * r, 2) : null;
    }
}
