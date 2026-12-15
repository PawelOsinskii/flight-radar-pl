using Domain;

namespace Api;

public record AirportDto(string Iata, string Name, string City, string Country, double Lat, double Lon);

public record AirportInfo(AirportDto Airport, IReadOnlyList<AirportDto> CityAirports);

public record AirlineDto(string Code, string Name, string Color, string From, DateOnly? Since);

public record DestinationDto(AirportDto Airport, int Km, IReadOnlyList<AirlineDto> Airlines);

public record RoutesResult(IReadOnlyList<AirportDto> Airports, IReadOnlyList<DestinationDto> Destinations, IReadOnlyList<string> Notes);

public record RatingDto(string Verdict, int CheaperThan, decimal? Median, decimal? P25, decimal? P75, int Count);

public record FareDto(
    string Airline, string AirlineName, string Color, AirportDto From, AirportDto To, DateTime Departure, DateTime? Arrival,
    IReadOnlyList<string>? Times, string? FlightNumber, decimal Price, string Currency, decimal? Pln, RatingDto Rating,
    string Link, string Source, DateTime FetchedAtUtc);

public record DayResult(DateOnly Date, IReadOnlyList<AirportDto> Airports, IReadOnlyList<FareDto> Fares, int Pending, IReadOnlyList<string> Notes);

public record MonthResult(
    AirportDto From, AirportDto To, string Month, IReadOnlyList<FareDto> Outbound, IReadOnlyList<FareDto> Inbound,
    PriceStats? OutboundStats, PriceStats? InboundStats, int Pending, IReadOnlyList<string> Notes);

public record TripDto(FareDto Out, FareDto Back, decimal TotalPln, double HoursThere, string ReturnLink);

public record WeekendDto(DateOnly Friday, DateOnly Saturday, DateOnly Sunday, DateOnly Monday);

public record WeekendResult(WeekendDto Weekend, IReadOnlyList<AirportDto> Airports, IReadOnlyList<TripDto> Trips, int Pending, IReadOnlyList<string> Notes);
