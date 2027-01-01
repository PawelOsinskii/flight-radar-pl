using Domain;

namespace Tests;

public class AirportTests
{
    static readonly AirportBook Book = AirportBook.FromCsv(new StringReader(""""
        iata,name,city,country,lat,lon,size
        WAW,Warsaw Chopin Airport,Warsaw,PL,52.1657,20.9671,large
        WMI,Warsaw Modlin Airport,Nowy Dwór Mazowiecki,PL,52.4511,20.6518,large
        KRK,John Paul II International Airport Kraków-Balice,Kraków,PL,50.0777,19.7848,large
        LCJ,Łódź Władysław Reymont Airport,Łódź,PL,51.7219,19.3981,medium
        VLC,Valencia Airport,Valencia,ES,39.4892,-0.481,large
        DUB,Dublin Airport,Dublin,IE,53.4287,-6.2621,large
        WRO,"Copernicus Airport Wrocław, ""Strachowice""",Wrocław,PL,51.1027,16.8858,medium
        """"));

    [Theory]
    [InlineData("warszawa", "WAW,WMI")]
    [InlineData("Warsaw", "WAW,WMI")]
    [InlineData("walencja", "VLC")]
    [InlineData("vlc", "VLC")]
    [InlineData("lodz", "LCJ")]
    [InlineData("Łódź", "LCJ")]
    [InlineData("krak", "KRK")]
    [InlineData("modlin", "WMI")]
    public void Search_by_code_city_polish_name_and_airport_name(string query, string expected) =>
        Assert.Equal(expected, string.Join(',', Book.Search(query).Select(a => a.Iata).OrderBy(x => x)));

    [Fact]
    public void Airline_names_are_shown_and_polish_names_are_searchable()
    {
        var book = AirportBook.FromCsv(new StringReader("""
            iata,name,city,country,lat,lon,size
            FCO,Leonardo da Vinci–Fiumicino Airport,Rome,IT,41.8,12.25,large
            CIA,Ciampino–G. B. Pastine International Airport,Rome,IT,41.8,12.59,medium
            WMI,Warsaw Modlin Airport,Nowy Dwór Mazowiecki,PL,52.45,20.65,large
            RZE,Rzeszów-Jasionka Airport,Rzeszów,PL,50.11,22.02,medium
            """), new StringReader("""
            iata,city_en,airport_en,city_pl,airport_pl
            FCO,Rome,Rome Fiumicino,Rzym,Rzym-Fiumicino
            CIA,Rome,Rome Ciampino,Rzym,Rzym-Ciampino
            WMI,Warsaw,Warsaw Modlin,Warszawa,Warszawa-Modlin
            RZE,Rzeszow,Rzeszow,Rzeszów,Rzeszów
            """));
        var fco = book.Find("FCO")!;
        Assert.Equal(("Rome", "Rome Fiumicino", "Rzym"), (fco.City, fco.Name, fco.CityPl));
        Assert.Equal(("Warsaw", "Warsaw Modlin"), (book.Find("WMI")!.City, book.Find("WMI")!.Name));   // not "Nowy Dwór Mazowiecki"
        Assert.Equal(("Rzeszów", "Rzeszów"), (book.Find("RZE")!.City, book.Find("RZE")!.Name));       // diacritics kept
        Assert.Equal("CIA,FCO", string.Join(',', book.Search("rzym").Select(a => a.Iata).OrderBy(x => x)));
        Assert.Equal("CIA,FCO", string.Join(',', book.Search("Rome").Select(a => a.Iata).OrderBy(x => x)));
        Assert.Equal("FCO", book.Search("fiumicino")[0].Iata);
    }

    [Fact]
    public void A_polish_city_name_finds_the_city_before_airports_only_named_alike()
    {
        var book = AirportBook.FromCsv(new StringReader("""
            iata,name,city,country,lat,lon,size
            FCO,Rome Fiumicino,Rome,IT,41.8,12.25,large
            SAL,El Salvador International Airport Saint Óscar Arnulfo Romero y Galdámez,San Salvador,SV,13.44,-89.05,large
            BGY,Milan Bergamo,Bergamo,IT,45.67,9.7,large
            LIN,Milan Linate,Milan,IT,45.44,9.27,medium
            MXP,Milan Malpensa,Milan,IT,45.63,8.72,large
            """));
        Assert.Equal(["FCO"], book.Search("rzym").Select(a => a.Iata));
        Assert.Equal(["MXP", "LIN", "BGY"], book.Search("mediolan").Select(a => a.Iata));
    }

    [Fact]
    public void Exact_code_comes_first_and_too_short_query_finds_nothing()
    {
        Assert.Equal("DUB", Book.Search("DUB")[0].Iata);
        Assert.Empty(Book.Search("w"));
    }

    [Fact]
    public void Csv_with_quotes_and_commas_in_name()
    {
        Assert.Equal("Copernicus Airport Wrocław, \"Strachowice\"", Book.Find("WRO")!.Name);
        Assert.Equal(16.8858, Book.Find("wro")!.Lon);
    }

    [Fact]
    public void Real_airport_file_has_main_polish_and_european_airports()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "airports.csv");
        var book = AirportBook.FromCsv(new StreamReader(path));
        Assert.True(book.All.Count > 3000);
        foreach (var code in new[] { "WAW", "WMI", "KRK", "KTW", "GDN", "VLC", "DUB", "BGY", "STN", "CIA" })
            Assert.NotNull(book.Find(code));
    }

    [Fact]
    public void Airline_airports_carry_the_city_people_know_not_the_suburb_they_stand_in()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Data");
        var book = AirportBook.FromCsv(new StreamReader(Path.Combine(dir, "airports.csv")), new StreamReader(Path.Combine(dir, "names.csv")));
        // the hotel of a match trip is searched in this city: "Segrate (MI)" would send you out of Milan
        Assert.Equal(("Milan", "Mediolan"), (book.Find("LIN")!.City, book.Find("LIN")!.CityPl));
        Assert.Equal("Paris", book.Find("CDG")!.City);
        Assert.Equal("Ljubljana", book.Find("LJU")!.City);
        var odd = book.All.Where(a => a.Listed && (a.City.Contains('(') || a.City.Contains(','))).Select(a => $"{a.Iata}: {a.City}").ToList();
        Assert.Empty(odd);
    }

    [Fact]
    public void City_groups_join_airports_of_one_city()
    {
        Assert.Equal(["WAW", "WMI"], Metro.Airports("WMI"));
        Assert.Equal("WAW", Metro.Key("WMI"));
        Assert.True(Metro.SameCity("STN", "LTN"));
        Assert.True(Metro.SameCity("BGY", "MXP"));
        Assert.False(Metro.SameCity("WAW", "KRK"));
        Assert.Equal(["KRK"], Metro.Airports("krk"));
    }

    [Fact]
    public void Distance_between_airports_in_km()
    {
        var km = Geo.Km(Book.Find("WAW")!, Book.Find("KRK")!);
        Assert.InRange(km, 245, 260);
        Assert.Equal(0, Geo.Km(Book.Find("DUB")!, Book.Find("DUB")!), 3);
    }
}
