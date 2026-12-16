namespace Domain;

/// <summary>A watched flight, as the browser keeps it: airline, route and departure (local time of the airport).</summary>
public record WatchLeg(string Airline, string From, string To, DateTime Departure, string? FlightNumber);

/// <summary>The current price of a watched flight: the same flight, or – when it can't be told apart – the airline's cheapest that day.</summary>
public record WatchMatch(Fare Fare, bool Exact);

public static class Watching
{
    /// <summary>Ryanair and its daughters count as one airline, so do Wizz Air's (W6 / W4 / W9).</summary>
    public static string Family(string airline) =>
        Airlines.IsRyanair(airline) ? "FR" : Airlines.IsWizz(airline) ? "W6" : airline.ToUpperInvariant();

    /// <summary>
    /// Finds the watched flight among today's prices: the same flight number or departure minute is exact; otherwise the
    /// cheapest flight of the same airline that day on the route (the same airports first, then the same cities).
    /// Null – nothing that day any more (sold out or cancelled).
    /// </summary>
    public static WatchMatch? Find(WatchLeg leg, IEnumerable<Fare> fares)
    {
        var day = DateOnly.FromDateTime(leg.Departure);
        var family = Family(leg.Airline);
        var sameDay = fares.Where(f => f.Day == day && Family(f.Airline) == family
            && Metro.Key(f.From) == Metro.Key(leg.From) && Metro.Key(f.To) == Metro.Key(leg.To)).ToList();
        if (sameDay.Count == 0) return null;

        var sameAirports = sameDay.Where(f => f.From == leg.From && f.To == leg.To).ToList();
        var exact = sameAirports.Where(f =>
                (leg.FlightNumber is { Length: > 0 } n && string.Equals(f.FlightNumber, n, StringComparison.OrdinalIgnoreCase))
                || (HasTime(leg.Departure) && (f.Departure == leg.Departure || f.Times?.Contains(TimeOnly.FromDateTime(leg.Departure)) == true)))
            .MinBy(f => f.Price);
        if (exact is not null) return new WatchMatch(exact, true);
        return new WatchMatch((sameAirports.Count > 0 ? sameAirports : sameDay).MinBy(f => f.Price)!, false);
    }

    /// <summary>Wizz Air day prices may carry only the date (midnight) – then the time says nothing.</summary>
    static bool HasTime(DateTime d) => d.TimeOfDay != TimeSpan.Zero;

    /// <summary>The route-months to ask for the given legs (one request each), the legs already flown left out.</summary>
    public static IReadOnlyList<(string Family, string From, string To, DateOnly Month)> Requests(IEnumerable<WatchLeg> legs, DateOnly today) =>
        legs.Where(l => DateOnly.FromDateTime(l.Departure) >= today)
            .Select(l => (Family(l.Airline), l.From, l.To, new DateOnly(l.Departure.Year, l.Departure.Month, 1)))
            .Distinct().ToList();
}
