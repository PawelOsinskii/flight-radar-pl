using System.Globalization;

namespace Domain;

/// <summary>Where and when to sleep on a match trip: the nights between landing and the flight back, in the stadium's city or
/// – before an early flight from an airport far from the stadium – in that airport's city.</summary>
public record StayPlan(DateOnly CheckIn, DateOnly CheckOut, string City, double Lat, double Lon, bool ByTheAirport, bool EarlyFlight)
{
    public int Nights => CheckOut.DayNumber - CheckIn.DayNumber;

    /// <summary>The last night when it is spent somewhere else: the nights up to the match in the stadium's city, then one by the airport.</summary>
    public StayPlan? Last { get; init; }
}

public static class Stay
{
    /// <summary>A flight back before this hour (local) – the night is better spent by its airport, if that airport is far from the stadium.</summary>
    public static readonly TimeOnly Morning = new(10, 0);
    /// <summary>A flight back before this hour – a hotel may hardly be worth it (say so).</summary>
    public static readonly TimeOnly VeryEarly = new(7, 0);
    const double FarKm = 80;

    /// <param name="stadiumCity">the city of the stadium (that of the airport nearest to it)</param>
    /// <param name="back">null for a one-way trip: then the night of the match</param>
    public static StayPlan? For(Journey there, Journey? back, MatchPlace m, string stadiumCity)
    {
        var landed = there.Last.Arrival ?? there.Last.Departure;
        var checkIn = DateOnly.FromDateTime(landed);
        var kickoffDay = DateOnly.FromDateTime(Zones.ToLocal(m.KickoffUtc, m.Country));
        if (back is null)
            return new StayPlan(checkIn, kickoffDay.AddDays(1), stadiumCity, m.Lat, m.Lon, false, false);

        var leaves = back.First.Departure;
        var checkOut = DateOnly.FromDateTime(leaves);
        if (checkOut <= checkIn) return null;   // in and out the same day – no night
        var time = TimeOnly.FromDateTime(leaves);
        var byAirport = time < Morning && back.Km > FarKm && checkOut == kickoffDay.AddDays(1);
        if (byAirport)
        {
            var last = new StayPlan(checkIn < kickoffDay ? kickoffDay : checkIn, checkOut, Place(back.Near), back.Near.Lat, back.Near.Lon, true, time < VeryEarly);
            return checkIn < kickoffDay ? new StayPlan(checkIn, kickoffDay, stadiumCity, m.Lat, m.Lon, false, false) { Last = last } : last;
        }
        return new StayPlan(checkIn, checkOut, stadiumCity, m.Lat, m.Lon, false, time < VeryEarly && checkOut == kickoffDay.AddDays(1));
    }

    /// <summary>Where to look for a bed by the airport: its city, or the airport itself in a city with several ("London Stansted" – not all of London).</summary>
    static string Place(Airport a) => Metro.Airports(a.Iata).Count > 1 && a.Name.StartsWith(a.City + " ") ? a.Name : a.City;

    /// <summary>Booking.com search: the city, the dates, the number of travellers, one room.</summary>
    public static string BookingLink(StayPlan s, int travellers) =>
        "https://www.booking.com/searchresults.html?ss=" + Uri.EscapeDataString(s.City) +
        $"&checkin={s.CheckIn:yyyy-MM-dd}&checkout={s.CheckOut:yyyy-MM-dd}&group_adults={Math.Clamp(travellers, 1, 9)}&no_rooms=1&group_children=0";

    /// <summary>Hotels around the place on Google Maps.</summary>
    public static string MapLink(StayPlan s) =>
        "https://www.google.com/maps/search/hotels/@" +
        $"{s.Lat.ToString("0.#####", CultureInfo.InvariantCulture)},{s.Lon.ToString("0.#####", CultureInfo.InvariantCulture)},14z";

    /// <summary>
    /// A partner link (e.g. Travelpayouts) when a template is set: "{url}" in it is replaced with the escaped link.
    /// No template – the plain link.
    /// </summary>
    public static string Partner(string url, string? template) =>
        string.IsNullOrWhiteSpace(template) || !template.Contains("{url}") ? url : template.Replace("{url}", Uri.EscapeDataString(url));
}
