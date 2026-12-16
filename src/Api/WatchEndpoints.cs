using Domain;

namespace Api;

public record WatchLegDto(string Airline, string From, string To, DateTime Departure, string? FlightNumber);
public record WatchRequest(IReadOnlyList<WatchLegDto>? Legs);
/// <param name="State">ok – priced (Exact: the same flight, otherwise the airline's cheapest that day); gone – no flight that day any more;
/// past – already flown; unknown – the airline didn't answer, or (other airlines) no recent search saw it – the browser keeps the last price.</param>
public record WatchPriceDto(string State, bool Exact, FareDto? Fare);
public record WatchResult(IReadOnlyList<WatchPriceDto> Prices, IReadOnlyList<string> Notes);

public static partial class Endpoints
{
    public const int MaxWatchedLegs = 60;

    /// <summary>
    /// Watched flights are kept in the browser; it sends them here to get today's prices. One request per route and month
    /// (the same saved answers as the price calendar, refreshed every few hours).
    /// </summary>
    public static void MapWatchEndpoints(this WebApplication app)
    {
        app.MapPost("/api/watch", async (WatchRequest req, AirportBook book, Ryanair ryanair, Wizz wizz, Travelpayouts tp,
            PriceLog log, Rates rates, Notes notes, TimeProvider clock) =>
        {
            var legs = (req.Legs ?? []).Select(l => new WatchLeg(l.Airline ?? "", l.From ?? "", l.To ?? "", l.Departure, l.FlightNumber)).ToList();
            if (legs.Count == 0) return Error(Lang.T("No flights to check.", "Brak lotów do sprawdzenia."));
            if (legs.Count > MaxWatchedLegs) return Error(Lang.T($"At most {MaxWatchedLegs} flights at once.", $"Najwyżej {MaxWatchedLegs} lotów naraz."));
            if (legs.Any(l => book.Find(l.From) is null || book.Find(l.To) is null || l.Airline.Length is < 2 or > 3))
                return Error(Lang.T("Unknown airport or airline.", "Nieznane lotnisko lub linia."));

            var today = Today(clock);
            var fares = new List<Fare>();
            foreach (var (family, from, to, month) in Watching.Requests(legs, today))
                fares.AddRange(family switch
                {
                    "FR" => await ryanair.Month(from, to, month),
                    "W6" => await SafeWizzMonth(wizz, notes, from, to, month),
                    _ => (await tp.Month(from, to, month)).Where(f => Known(book, f)),
                });

            var days = legs.Select(l => DateOnly.FromDateTime(l.Departure)).ToList();
            var map = await Mapper(book, rates, log, legs.Select(l => Metro.Key(l.From)).Distinct(), days.Min(), days.Max());
            // "sold out" only when the airline answered: Ryanair and Wizz Air list all their flights, Aviasales only what was searched lately
            // (the only notes starting with an airline's name are "… is not responding", in either language)
            var silent = notes.All;
            bool Answered(string family) => family switch
            {
                "FR" => !silent.Any(n => n.StartsWith("Ryanair")),
                "W6" => !silent.Any(n => n.StartsWith("Wizz")),
                _ => false,
            };
            var prices = legs.Select(l =>
            {
                if (DateOnly.FromDateTime(l.Departure) < today) return new WatchPriceDto("past", false, null);
                if (Watching.Find(l, fares) is { } m) return new WatchPriceDto("ok", m.Exact, map.Fare(m.Fare));
                return new WatchPriceDto(Answered(Watching.Family(l.Airline)) ? "gone" : "unknown", false, null);
            }).ToList();
            return Results.Ok(new WatchResult(prices, notes.All));
        }).RequireRateLimiting("api");
    }
}
