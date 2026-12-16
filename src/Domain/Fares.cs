namespace Domain;

public enum FareSource { Ryanair, WizzAir, Travelpayouts }

/// <summary>A flight with a price. Wizz Air gives the lowest price of the day and all departure times (Times), Ryanair – one specific flight.</summary>
public record Fare(
    string Airline, string From, string To, DateTime Departure, DateTime? Arrival, string? FlightNumber,
    decimal Price, string Currency, FareSource Source, DateTimeOffset FetchedAt, IReadOnlyList<TimeOnly>? Times = null)
{
    public DateOnly Day => DateOnly.FromDateTime(Departure);
}

/// <summary>A return ticket priced as a whole (Aviasales): each leg carries half of the price.</summary>
public record RoundTrip(Fare Out, Fare Back, decimal Price);

/// <summary>A direct route of an airline (no prices). Since – the start date of a new route, if the airline gives one.</summary>
public record RouteLink(string From, string To, string Airline, DateOnly? Since = null);

public static class Money
{
    /// <summary>The amount in PLN at the NBP average rate (table A: 1 unit of currency = rates[currency] PLN). No rate → null.</summary>
    public static decimal? Pln(decimal amount, string currency, IReadOnlyDictionary<string, decimal> rates)
    {
        if (currency.Equals("PLN", StringComparison.OrdinalIgnoreCase)) return amount;
        return rates.TryGetValue(currency.ToUpperInvariant(), out var r) ? Math.Round(amount * r, 2) : null;
    }
}
