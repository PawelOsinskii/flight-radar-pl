using Domain;

namespace Api;

/// <summary>CityKey – the same for all airports of one city ("WAW" for Chopin and Modlin).</summary>
public record AirportDto(string Iata, string Name, string City, string Country, double Lat, double Lon, string CityKey);

public record AirportInfo(AirportDto Airport, IReadOnlyList<AirportDto> CityAirports);

public record AirlineDto(string Code, string Name, string Color, string From, DateOnly? Since);

/// <param name="InMonth">With a month asked: yes – a flight that month, no – none (Ryanair / Wizz Air answer for all days), unknown – other airlines not seen on Aviasales.</param>
public record DestinationDto(AirportDto Airport, int Km, IReadOnlyList<AirlineDto> Airlines, string? InMonth = null, decimal? FromPln = null);

public record RoutesResult(IReadOnlyList<AirportDto> Airports, IReadOnlyList<DestinationDto> Destinations, IReadOnlyList<string> Notes,
    string? Month = null, int Pending = 0);

public record RatingDto(string Verdict, int CheaperThan, decimal? Median, decimal? P25, decimal? P75, int Count);

public record FareDto(
    string Airline, string AirlineName, string Color, AirportDto From, AirportDto To, DateTime Departure, DateTime? Arrival,
    IReadOnlyList<string>? Times, string? FlightNumber, decimal Price, string Currency, decimal? Pln, RatingDto Rating,
    string Link, string Source, DateTime FetchedAtUtc, IReadOnlyList<LinkDto>? Compare = null);

/// <summary>A live search on a price comparison site (Skyscanner, Google Flights, Aviasales).</summary>
public record LinkDto(string Name, string Url);

public record DayResult(DateOnly Date, IReadOnlyList<AirportDto> Airports, IReadOnlyList<FareDto> Fares, int Pending, IReadOnlyList<string> Notes);

public record MonthResult(
    AirportDto From, AirportDto To, string Month, IReadOnlyList<FareDto> Outbound, IReadOnlyList<FareDto> Inbound,
    PriceStats? OutboundStats, PriceStats? InboundStats, int Pending, IReadOnlyList<string> Notes,
    bool RouteKnown = true, DateOnly? NextOutbound = null, DateOnly? NextInbound = null);

/// <param name="PricedTogether">A return ticket priced as a whole (Aviasales) – the legs have no prices of their own.</param>
public record TripDto(FareDto Out, FareDto Back, decimal TotalPln, double HoursThere, string ReturnLink, bool PricedTogether = false,
    IReadOnlyList<LinkDto>? Compare = null);

/// <summary>Trip dates: out between OutFrom and OutTo, back between BackFrom and BackTo.</summary>
public record WindowDto(DateOnly OutFrom, DateOnly OutTo, DateOnly BackFrom, DateOnly BackTo);

public record TripResult(WindowDto Window, IReadOnlyList<AirportDto> Airports, IReadOnlyList<TripDto> Trips, int Pending, IReadOnlyList<string> Notes);
