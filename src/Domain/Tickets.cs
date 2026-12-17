using System.Text.Json;

namespace Domain;

/// <summary>
/// A ticket offer from the organiser's list (Data/tickets.json): a club's match on a given day – or its next N home matches
/// (handy for sample offers that stay current) – with the seats, price and count when known.
/// </summary>
public record TicketOffer(string Team, DateOnly? Date = null, int? NextHome = null, string? Seats = null, decimal? PricePln = null,
    int? Count = null, string? Note = null, bool Sample = false);

/// <summary>An offer joined with its fixture from the fixture lists.</summary>
public record TicketListing(TicketOffer Offer, Fixture Fixture);

public static class Tickets
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    record File(List<TicketOffer>? Offers);

    public static IReadOnlyList<TicketOffer> Parse(string json) =>
        (JsonSerializer.Deserialize<File>(json, Json)?.Offers ?? []).Where(o => !string.IsNullOrWhiteSpace(o.Team)).ToList();

    /// <summary>
    /// Offers with their upcoming fixture, soonest first. A dated offer takes the club's match within a day of that date
    /// (fixture lists give UTC, the date is local); an offer whose match is not in the lists (played, or not scheduled) drops out.
    /// The same match is listed once – a real offer wins over a sample.
    /// </summary>
    public static List<TicketListing> Match(IEnumerable<TicketOffer> offers, IReadOnlyList<Fixture> upcoming)
    {
        static bool Plays(Fixture f, string team) => f.HomeTeam?.Id == team || f.AwayTeam?.Id == team;
        var list = new List<TicketListing>();
        foreach (var o in offers.OrderBy(o => o.Sample))
        {
            if (o.Date is { } d)
            {
                var near = upcoming.Where(f => Plays(f, o.Team))
                    .Select(f => (f, gap: Math.Abs(DateOnly.FromDateTime(f.KickoffUtc).DayNumber - d.DayNumber)))
                    .Where(x => x.gap <= 1).OrderBy(x => x.gap).Select(x => x.f).FirstOrDefault();
                if (near is not null) list.Add(new(o, near));
            }
            else if (o.NextHome is > 0 and var n)
                list.AddRange(upcoming.Where(f => f.HomeTeam?.Id == o.Team).OrderBy(f => f.KickoffUtc).Take(n).Select(f => new TicketListing(o, f)));
        }
        return list.GroupBy(l => (l.Fixture.Competition, l.Fixture.KickoffUtc, l.Fixture.Home)).Select(g => g.First())
            .OrderBy(l => l.Fixture.KickoffUtc).ToList();
    }

    /// <summary>A phone number for a wa.me link: digits only, with the country code ("+48 600 100 200" → "48600100200").</summary>
    public static string? Phone(string? raw)
    {
        var digits = new string((raw ?? "").Where(char.IsAsciiDigit).ToArray());
        return digits.Length is >= 8 and <= 15 ? digits : null;
    }
}
