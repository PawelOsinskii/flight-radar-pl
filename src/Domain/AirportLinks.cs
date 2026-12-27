namespace Domain;

/// <summary>
/// The lasting connections of the busiest airports with their city – shown when the free timetables know no way to the stadium.
/// Without times and prices: those change.
/// </summary>
public static class AirportLinks
{
    static readonly Dictionary<string, (string En, string Pl)> Known = new()
    {
        ["STN"] = ("Stansted Express train to London Liverpool Street", "pociąg Stansted Express do Londynu (Liverpool Street)"),
        ["LTN"] = ("train from Luton Airport Parkway to London St Pancras", "pociąg ze stacji Luton Airport Parkway do Londynu (St Pancras)"),
        ["LGW"] = ("trains to London Victoria and London Bridge", "pociągi do Londynu (Victoria i London Bridge)"),
        ["LHR"] = ("Elizabeth line and Piccadilly line to central London", "metro Piccadilly i linia Elizabeth do centrum Londynu"),
        ["MAN"] = ("train to Manchester Piccadilly", "pociąg do stacji Manchester Piccadilly"), ["EDI"] = ("tram to Edinburgh city centre", "tramwaj do centrum Edynburga"),
        ["CDG"] = ("RER B train to Paris Gare du Nord", "kolej RER B do Paryża (Gare du Nord)"), ["ORY"] = ("metro 14 to central Paris", "metro 14 do centrum Paryża"), ["BVA"] = ("airport bus to Paris", "autobus lotniskowy do Paryża"),
        ["MXP"] = ("Malpensa Express train to Milan", "pociąg Malpensa Express do Mediolanu"), ["LIN"] = ("metro M4 to central Milan", "metro M4 do centrum Mediolanu"), ["BGY"] = ("bus to Milan Central Station", "autobus do Mediolanu (dworzec Centrale)"),
        ["FCO"] = ("Leonardo Express train to Rome Termini", "pociąg Leonardo Express do Rzymu (Termini)"), ["CIA"] = ("bus to Rome Termini", "autobus do Rzymu (Termini)"), ["VCE"] = ("bus to Venice (Piazzale Roma) and Mestre", "autobus do Wenecji (Piazzale Roma) i Mestre"),
        ["TSF"] = ("bus to Venice and Mestre", "autobus do Wenecji i Mestre"), ["NAP"] = ("Alibus to Naples Central Station", "autobus Alibus do Neapolu (dworzec Centrale)"), ["BLQ"] = ("Marconi Express to Bologna Central Station", "kolejka Marconi Express do Bolonii (dworzec Centrale)"),
        ["MAD"] = ("metro 8 to central Madrid", "metro 8 do Madrytu"), ["BCN"] = ("Aerobús and metro L9 to Barcelona", "Aerobús i metro L9 do Barcelony"), ["GRO"] = ("bus to Barcelona", "autobus do Barcelony"), ["REU"] = ("bus to Barcelona", "autobus do Barcelony"),
        ["VLC"] = ("metro 3 and 5 to central Valencia", "metro 3 i 5 do centrum Walencji"), ["LIS"] = ("metro to central Lisbon", "metro do centrum Lizbony"), ["OPO"] = ("metro E to central Porto", "metro E do centrum Porto"),
        ["AMS"] = ("train to Amsterdam Central Station", "pociąg do Amsterdamu (dworzec centralny)"), ["EIN"] = ("bus to Eindhoven station", "autobus do dworca w Eindhoven"), ["BRU"] = ("train to central Brussels", "pociąg do centrum Brukseli"), ["CRL"] = ("bus to Brussels Midi", "autobus do Brukseli (Midi)"),
        ["MUC"] = ("S1 and S8 trains to central Munich", "kolej S1 i S8 do centrum Monachium"), ["FMM"] = ("bus to Munich", "autobus do Monachium"), ["FRA"] = ("S8 and S9 trains to central Frankfurt", "kolej S8 i S9 do centrum Frankfurtu"), ["HHN"] = ("bus to Frankfurt", "autobus do Frankfurtu"),
        ["BER"] = ("FEX and S9 trains to central Berlin", "pociąg FEX i kolej S9 do centrum Berlina"), ["DUS"] = ("S11 train to Düsseldorf Central Station", "kolej S11 do Düsseldorfu (dworzec główny)"), ["CGN"] = ("S19 train to Cologne Central Station", "kolej S19 do Kolonii (dworzec główny)"), ["HAM"] = ("S1 train to central Hamburg", "kolej S1 do centrum Hamburga"),
        ["VIE"] = ("S7 train to central Vienna", "kolej S7 do centrum Wiednia"), ["CPH"] = ("metro M2 to central Copenhagen", "metro M2 do centrum Kopenhagi"), ["ARN"] = ("Arlanda Express train to Stockholm", "pociąg Arlanda Express do Sztokholmu"), ["NYO"] = ("bus to Stockholm", "autobus do Sztokholmu"),
        ["ATH"] = ("metro 3 to central Athens", "metro 3 do centrum Aten"), ["IST"] = ("metro M11 to Istanbul", "metro M11 do Stambułu"), ["SAW"] = ("metro M4 to Kadıköy", "metro M4 do Kadıköy"), ["BUD"] = ("bus 100E to central Budapest", "autobus 100E do centrum Budapesztu"),
        ["ZRH"] = ("train to Zurich Central Station", "pociąg do Zurychu (dworzec główny)"), ["GVA"] = ("train to Geneva station", "pociąg do dworca w Genewie"),
    };

    public static string? To(string iata, bool polish) => Known.TryGetValue(iata, out var x) ? polish ? x.Pl : x.En : null;
}
