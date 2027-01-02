using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Domain;

namespace Api;

/// <summary>
/// Pages that search engines and link previews read without running the app: the home page's own head in each language,
/// a page per club, the list of clubs, the sitemap and a real "not found".
/// </summary>
public static class Pages
{
    static readonly HtmlEncoder Html = HtmlEncoder.Create(UnicodeRanges.All);
    static string E(string? s) => Html.Encode(s ?? "");
    static readonly CultureInfo Pl = CultureInfo.GetCultureInfo("pl-PL"), En = CultureInfo.GetCultureInfo("en-GB");
    static readonly TimeSpan Keep = TimeSpan.FromHours(6), KeepBroken = TimeSpan.FromMinutes(10);
    static readonly ConcurrentDictionary<string, (DateTime Until, string Html)> Ready = new();

    public static void MapPages(this WebApplication app, string? siteHost)
    {
        string[] read = ["GET", "HEAD"];
        string Base(HttpContext ctx) => string.IsNullOrEmpty(siteHost) ? $"{ctx.Request.Scheme}://{ctx.Request.Host}" : $"https://{siteHost}";
        var index = new Lazy<string>(() => app.Environment.WebRootFileProvider.GetFileInfo("index.html") is { Exists: true } f
            ? new StreamReader(f.CreateReadStream()).ReadToEnd() : "<!doctype html><html lang=\"en\"><head><!--head--><!--/head--></head><body><div id=\"root\"></div></body></html>");

        IResult Home(HttpContext ctx, bool pl)
        {
            ctx.Response.Headers.CacheControl = "no-cache";   // a new version of the app shows up at once
            return Results.Text(HomePage(index.Value, Base(ctx), pl), "text/html", Encoding.UTF8);
        }
        app.MapMethods("/", read, (HttpContext ctx) => ctx.Request.Query["lang"] == "pl" ? Results.Redirect("/pl/", permanent: true) : Home(ctx, false));
        app.MapMethods("/pl", read, (HttpContext ctx) => ctx.Request.Path.Value!.EndsWith('/') ? Home(ctx, true) : Results.Redirect("/pl/", permanent: true));
        app.MapMethods("/en", read, () => Results.Redirect("/", permanent: true));

        foreach (var pl in new[] { true, false })
        {
            app.MapMethods(ClubPages.ListPath(pl), read, async (HttpContext ctx, TeamBook teams, Football football, CacheStore cache, AirportBook book, TimeProvider clock) =>
            {
                var now = clock.GetUtcNow().UtcDateTime;
                var key = Base(ctx) + ClubPages.ListPath(pl);
                if (Ready.TryGetValue(key, out var kept) && kept.Until > now) return Page(ctx, kept.Html);
                // the next home match of every club, with a price when somebody has looked it up in the last day
                var next = new Dictionary<string, NextMatch>();
                var upcoming = await football.Upcoming();
                var clubs = ClubPages.All.Select(c => teams.Find(c.TeamId)).OfType<Team>().Select(t => (t, ClubPages.ToFlyTo(upcoming, t, now))).ToList();
                foreach (var (t, n) in await Next(clubs, cache, book, pl)) next[t.Id] = n;
                var html = ListPage(teams, Base(ctx), pl, next);
                Ready[key] = (now.AddMinutes(30), html);
                return Page(ctx, html);
            });
            app.MapMethods(pl ? "/pl/mecz/{slug}" : "/en/match/{slug}", read,
                async (HttpContext ctx, string slug, TeamBook teams, AirportBook book, Ryanair ryanair, Wizz wizz, Football football, CacheStore cache, Notes notes, TimeProvider clock) =>
                {
                    if (ClubPages.Find(slug, pl) is not { } club || teams.Find(club.TeamId) is not { } team) return NotFound(ctx, Base(ctx), pl);
                    if (slug != (pl ? club.SlugPl : club.SlugEn)) return Results.Redirect(ClubPages.Path(club, pl), permanent: true);
                    var key = Base(ctx) + ClubPages.Path(club, pl);
                    var now = clock.GetUtcNow().UtcDateTime;
                    if (Ready.TryGetValue(key, out var kept) && kept.Until > now) return Page(ctx, kept.Html);
                    var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
                    var wizzAll = await wizz.Routes();
                    var airports = new List<NearAirport>();
                    foreach (var (a, km) in ClubPages.Around(book, team))
                        airports.Add(ClubPages.Airports(book, a, km, (await ryanair.Routes(a.Iata)).Concat(wizzAll.Where(r => r.From == a.Iata || r.To == a.Iata)), today));
                    var matches = ClubPages.Home(await football.Upcoming(), team, now);
                    var html = ClubPageHtml(club, team, airports, matches, ClubPages.Close(teams, club), Base(ctx), pl, today, (await Next([(team, ClubPages.ToFlyTo(matches, team, now))], cache, book, pl)).Select(x => x.Next).FirstOrDefault());
                    Ready[key] = (now + (notes.All.Count == 0 ? Keep : KeepBroken), html);   // an airline that did not answer is asked again soon
                    return Page(ctx, html);
                });
        }
        foreach (var pl in new[] { true, false })
            app.MapMethods(AboutPath(pl), read, (HttpContext ctx) => Page(ctx, AboutPage(Base(ctx), pl, app.Configuration["Site:Operator"])));
        app.MapMethods("/sitemap.xml", read, (HttpContext ctx) => Results.Text(Sitemap(Base(ctx)), "application/xml", Encoding.UTF8));
        app.MapFallback((HttpContext ctx) => ctx.Request.Path.StartsWithSegments("/api")
            ? Results.Json(new { error = Lang.T("Not found.", "Nie znaleziono.") }, statusCode: 404)
            : NotFound(ctx, Base(ctx), ctx.Request.Path.StartsWithSegments("/pl")));
    }

    static IResult Page(HttpContext ctx, string html)
    {
        ctx.Response.Headers.CacheControl = "public, max-age=1800";
        return Results.Text(html, "text/html", Encoding.UTF8);
    }

    static IResult NotFound(HttpContext ctx, string site, bool pl)
    {
        var title = pl ? "Nie ma takiej strony" : "Page not found";
        return Results.Text(Layout(site, pl, title, "", null, null, $"""
            <h1>{title}</h1>
            <p><a class="cta" href="{ClubPages.HomeLink(pl)}">{(pl ? "Szukaj lotów" : "Search flights")}</a></p>
            <p><a href="{ClubPages.ListPath(pl)}">{(pl ? "Jak dolecieć na mecz – lista klubów" : "How to fly to a match – all clubs")}</a></p>
            """, index: false), "text/html", Encoding.UTF8, 404);
    }

    // ---- the head: title, description, addresses in both languages, the picture for link previews ----

    static string Head(string site, bool pl, string title, string description, string? pathPl, string? pathEn, bool index = true)
    {
        var own = pl ? pathPl : pathEn;
        var sb = new StringBuilder($"<title>{E(title)}</title>\n");
        if (description != "") sb.Append($"    <meta name=\"description\" content=\"{E(description)}\" />\n");
        if (!index) sb.Append("    <meta name=\"robots\" content=\"noindex\" />\n");
        if (own is not null && pathPl is not null && pathEn is not null)
            sb.Append($"""
                    <link rel="canonical" href="{E(site + own)}" />
                    <link rel="alternate" hreflang="pl" href="{E(site + pathPl)}" />
                    <link rel="alternate" hreflang="en" href="{E(site + pathEn)}" />
                    <link rel="alternate" hreflang="x-default" href="{E(site + pathEn)}" />
                    <meta property="og:url" content="{E(site + own)}" />

                """);
        sb.Append($"""
                <meta property="og:type" content="website" />
                <meta property="og:site_name" content="{(pl ? "Doleć na mecz" : "Fly to Match")}" />
                <meta property="og:locale" content="{(pl ? "pl_PL" : "en_GB")}" />
                <meta property="og:title" content="{E(title)}" />
                <meta property="og:description" content="{E(description)}" />
                <meta property="og:image" content="{E(site)}/og-{(pl ? "pl" : "en")}.png" />
                <meta property="og:image:width" content="1200" />
                <meta property="og:image:height" content="630" />
                <meta name="twitter:card" content="summary_large_image" />

            """);
        return sb.ToString();
    }

    /// <summary>The app's page with the head of its language (between the head marks of index.html).</summary>
    public static string HomePage(string index, string site, bool pl)
    {
        var head = pl
            ? Head(site, true, "Doleć na mecz – tanie loty na mecz, na weekend i dokąd chcesz", "Wybierz klub i mecz, a znajdziemy loty z Polski na czas, także na lotniska w pobliżu stadionu, razem z powrotem. Ceny lotów i ocena, czy to okazja.", "/pl/", "/")
            : Head(site, false, "Fly to Match – cheap flights to a match, for a weekend, anywhere", "Pick a club and a match: flights that arrive in time, also to airports near the stadium, with the way back. Flight prices and how good they are.", "/pl/", "/");
        const string open = "<!--head-->", close = "<!--/head-->";
        var (from, to) = (index.IndexOf(open, StringComparison.Ordinal), index.IndexOf(close, StringComparison.Ordinal));
        if (from < 0 || to < from) return index;
        var page = index[..from] + head.TrimEnd() + index[(to + close.Length)..];
        return pl ? page.Replace("<html lang=\"en\">", "<html lang=\"pl\">") : page;
    }

    // ---- a club ----

    static string Airport(Airport a, bool pl) => pl ? a.NamePl ?? a.CityPl ?? a.Name : a.Name;
    /// <summary>"an AC Milan", "an Inter Milan", "a Real Madrid" – by the sound of the name.</summary>
    static string An(string name) => ("AEIOÁÉÓ".Contains(name[0]) && !name.StartsWith("Eu", StringComparison.Ordinal) || name.StartsWith("FC ", StringComparison.Ordinal) || name.StartsWith("RB ", StringComparison.Ordinal) ? "an " : "a ") + name;
    static string Hours(TimeSpan t) => t.Minutes == 0 ? $"{(int)t.TotalHours} h" : $"{(int)t.TotalHours} h {t.Minutes} min";
    static string Country(string iso, bool pl) { try { var r = new RegionInfo(iso); return pl && CultureNames.TryGetValue(iso, out var n) ? n : r.EnglishName; } catch (ArgumentException) { return iso; } }
    static readonly Dictionary<string, string> CultureNames = new() { ["IT"] = "Włochy", ["ES"] = "Hiszpania", ["GB"] = "Wielka Brytania", ["DE"] = "Niemcy", ["NL"] = "Holandia", ["PT"] = "Portugalia", ["FR"] = "Francja",
        ["BE"] = "Belgia", ["TR"] = "Turcja", ["GR"] = "Grecja", ["RS"] = "Serbia", ["HR"] = "Chorwacja", ["DK"] = "Dania", ["HU"] = "Węgry", ["AT"] = "Austria", ["CZ"] = "Czechy" };

    static readonly Dictionary<string, string> Cups = new() { ["Champions League"] = "Liga Mistrzów", ["Europa League"] = "Liga Europy", ["Conference League"] = "Liga Konferencji" };

    static string Direct(DirectFrom d, bool pl) => $"{E(Airport(d.Airport, pl))} ({E(string.Join(", ", d.Airlines))}{(d.Since is { } s ? (pl ? $", od {s.ToString("d.MM.yyyy", Pl)}" : $", from {s.ToString("d MMM yyyy", En)}") : "")})";

    /// <summary>The app with this match filled in; without a match – a Saturday in two weeks.</summary>
    static string AppLink(Team t, string stadium, bool pl, DateTime? local, DateOnly today, string? from = null)
    {
        var sat = today.AddDays(14); while (sat.DayOfWeek != DayOfWeek.Saturday) sat = sat.AddDays(1);
        var (date, kick) = local is { } l ? (DateOnly.FromDateTime(l), l.ToString("HH:mm", CultureInfo.InvariantCulture)) : (sat, "20:00");
        var q = new Dictionary<string, string>
        {
            ["mode"] = "team", ["team"] = t.Id, ["cc"] = t.Country, ["lat"] = t.Lat.ToString("0.0000", CultureInfo.InvariantCulture), ["lon"] = t.Lon.ToString("0.0000", CultureInfo.InvariantCulture),
            ["vc"] = t.Country, ["vn"] = stadium, ["date"] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ["kick"] = kick, ["back"] = "same",   // no "out": the app starts from the visitor's own country
        };
        if (from is not null) q["out"] = from;
        return (pl ? "/pl/" : "/?lang=en") + "#/match?" + string.Join('&', q.Select(x => $"{x.Key}={Uri.EscapeDataString(x.Value)}"));
    }

    /// <summary>The club's own site – the only place for match tickets this site sends to.</summary>
    static string Tickets(Team t, string name, bool pl) => t.Site is null ? "" :
        $"<p>🎟️ {(pl ? "Bilety na mecz:" : "Match tickets:")} <a href=\"{E(t.Site)}\" target=\"_blank\" rel=\"noopener\">{(pl ? $"oficjalna strona klubu {E(name)}" : $"{E(name)} official site")}</a></p>";

    public static string ClubPageHtml(ClubPage club, Team team, IReadOnlyList<NearAirport> airports, IReadOnlyList<Fixture> matches, IReadOnlyList<(ClubPage Club, double Km)> close, string site, bool pl, DateOnly today, NextMatch? next = null)
    {
        var name = pl ? club.Pl : club.En;
        var stadium = club.Stadium ?? team.Venue ?? (pl ? "stadion klubu" : "the club's stadium");
        var h1 = pl ? $"Jak dolecieć na mecz {club.GenPl}" : $"How to fly to {An(club.En)} match";
        var title = pl ? $"Tanie loty na mecz {club.GenPl} – lotniska, terminy i ceny" : $"Flights to {club.En} matches – nearest airport, dates, prices";
        var nearest = airports.FirstOrDefault();
        var landing = airports.FirstOrDefault(a => pl ? a.ToPoland.Count > 0 : a.Countries.Count > 0) ?? nearest;   // the nearest one with a flight
        var polish = airports.SelectMany(a => a.ToPoland).Select(d => d.Airport.Iata).Distinct().Count();
        var description = pl
            ? $"{NextText(next, name, team, true)}Lotniska najbliżej stadionu {stadium}{(landing is null ? "" : $": {Airport(landing.Airport, true)} ({landing.Km:0} km)")}, bezpośrednie loty z Polski i ceny z powrotem po meczu."
            : $"{NextText(next, name, team, false)}The airports nearest to {stadium}{(landing is null ? "" : $": {Airport(landing.Airport, false)} ({landing.Km:0} km)")}, direct flights and prices with the way back after the match.";
        var sb = new StringBuilder();
        sb.Append($"<nav class=\"crumbs\"><a href=\"{ClubPages.HomeLink(pl)}\">{(pl ? "Doleć na mecz" : "Fly to Match")}</a> › <a href=\"{ClubPages.ListPath(pl)}\">{(pl ? "Kluby" : "Clubs")}</a> › {E(name)}</nav>");
        sb.Append($"<h1>{E(h1)}</h1>");
        if (nearest is not null && landing is not null)
            sb.Append(pl
                ? $"<p class=\"lead\">{E(name)} gra na stadionie <b>{E(stadium)}</b>. {(polish > 0
                    ? $"Najbliższe lotnisko z bezpośrednim lotem z Polski to <b>{E(Airport(landing.Airport, true))}</b>, {landing.Km:0} km od stadionu w linii prostej. W okolice stadionu dolecisz tanimi liniami (Ryanair, Wizz Air) bez przesiadki z {polish} {(polish == 1 ? "polskiego lotniska" : "polskich lotnisk")}."
                    : $"Najbliżej jest lotnisko <b>{E(Airport(nearest.Airport, true))}</b>, {nearest.Km:0} km od stadionu w linii prostej. Teraz nie widzimy bezpośrednich lotów Ryanaira ani Wizz Aira z Polski w te okolice, ale wyszukiwarka sprawdzi też inne linie i przesiadki.")}</p>"
                : $"<p class=\"lead\">{E(name)} play at <b>{E(stadium)}</b>. The nearest airport with Ryanair or Wizz Air flights is <b>{E(Airport(landing.Airport, false))}</b>, {landing.Km:0} km from the stadium in a straight line. They fly to the airports around the stadium from {airports.SelectMany(a => a.Countries).Select(c => c.Country).Distinct().Count()} countries without a change.</p>");
        // a nearer airport without such flights is named, so "nearest" is not misread (Linate for the San Siro)
        if (nearest is not null && landing is not null && nearest != landing)
            sb.Append(pl ? $"<p>Bliżej jest lotnisko {E(Airport(nearest.Airport, true))} ({nearest.Km:0} km), ale Ryanair i Wizz Air nie latają tam bezpośrednio z Polski. Inne linie sprawdzisz w wyszukiwarce.</p>"
                : $"<p>{E(Airport(nearest.Airport, false))} is closer ({nearest.Km:0} km), but Ryanair and Wizz Air do not fly there. The search also checks other airlines.</p>");
        if (club.Note is { } note) sb.Append($"<p>{E(pl ? note.Pl : note.En)}</p>");
        sb.Append($"<p><a class=\"cta\" href=\"{E(AppLink(team, stadium, pl, matches.Count > 0 ? Zones.ToLocal(matches[0].KickoffUtc, team.Country) : null, today))}\">{(pl ? "Sprawdź loty i ceny na najbliższy mecz" : "Check flights and prices for the next match")}</a></p>");

        sb.Append(Prices(next, name, team, stadium, pl, today));
        sb.Append($"<h2>{E(pl ? $"Najbliższe mecze {club.GenPl} u siebie" : $"Next home matches of {club.En}")}</h2>");
        if (matches.Count == 0) sb.Append($"<p>{(pl ? "Nie mamy jeszcze terminów kolejnych meczów. W wyszukiwarce wpiszesz datę i godzinę samodzielnie." : "We do not have the next dates yet. In the search you can type the date and time yourself.")}</p>");
        else
        {
            sb.Append("<ul class=\"list\">");
            foreach (var m in matches)
            {
                var local = Zones.ToLocal(m.KickoffUtc, team.Country);
                var when = local.ToString(pl ? "dddd, d MMMM yyyy" : "dddd, d MMMM yyyy", pl ? Pl : En) + (m.KickoffKnown ? local.ToString(", HH:mm", CultureInfo.InvariantCulture) : pl ? ", godzina do ustalenia" : ", time to be confirmed");
                sb.Append($"<li><div><b>{E(name)} – {E(m.AwayTeam is { } guest ? PlaceNames.Club(pl ? guest.NamePl ?? guest.Name : guest.Name) : m.Away)}</b><span>{E(when)} · {E(pl ? Cups.GetValueOrDefault(m.Competition, m.Competition) : m.Competition)}</span></div><a href=\"{E(AppLink(team, stadium, pl, m.KickoffKnown ? local : local.Date.AddHours(20), today))}\">{(pl ? "Loty na ten mecz" : "Flights to this match")}</a></li>");
            }
            sb.Append($"</ul>{Tickets(team, name, pl)}<p class=\"small\">{(pl ? "Godziny są lokalne. Ligi często przesuwają terminy, dlatego przed zakupem lotu sprawdź datę na stronie klubu." : "Times are local. Leagues often move matches, so check the date on the club's site before you book the flight.")}</p>");
        }

        sb.Append($"<h2>{E(pl ? $"Na jakie lotnisko lecieć na mecz {club.GenPl}?" : $"Which airport is best for {An(club.En)} match?")}</h2><div class=\"airports\">");
        foreach (var a in ClubPages.Useful(airports, pl))
        {
            sb.Append($"<section><h3>{E(Airport(a.Airport, pl))} <small>{a.Airport.Iata} · {a.Km:0} km</small></h3>");
            if (pl)
                sb.Append(a.ToPoland.Count > 0 ? $"<p><b>Bezpośrednio z Polski:</b> {string.Join(", ", a.ToPoland.Select(d => Direct(d, true)))}.</p>" : "<p>Brak bezpośrednich lotów Ryanaira i Wizz Aira z Polski.</p>");
            else if (a.Countries.Count > 0)
                sb.Append($"<p><b>Direct flights:</b></p><ul>{string.Concat(a.Countries.Take(6).Select(c => $"<li>{E(Country(c.Country, false))}: {string.Join(", ", c.From.Take(6).Select(d => Direct(d, false)))}{(c.From.Count > 6 ? $" and {c.From.Count - 6} more" : "")}</li>"))}</ul>");
            else sb.Append("<p>No direct Ryanair or Wizz Air flights.</p>");
            sb.Append(pl
                ? $"<p class=\"small\">Ląduj najpóźniej ok. {Hours(a.Margin)} przed meczem. <a href=\"{E(MatchTravel.DirectionsLink(a.Airport, team.Lat, team.Lon))}\" rel=\"nofollow noopener\" target=\"_blank\">Dojazd na stadion w Mapach Google</a></p></section>"
                : $"<p class=\"small\">Land at least {Hours(a.Margin)} before kick-off. <a href=\"{E(MatchTravel.DirectionsLink(a.Airport, team.Lat, team.Lon))}\" rel=\"nofollow noopener\" target=\"_blank\">Getting to the stadium on Google Maps</a></p></section>");
        }
        sb.Append("</div>");
        sb.Append($"<p class=\"small\">{(pl ? "Trasy Ryanaira i Wizz Aira, aktualizowane codziennie. Nie każda lata każdego dnia. Zapas przed meczem liczymy tak: godzina na wyjście z lotniska i minuta na każdy kilometr do stadionu. LOT i inne linie sprawdzisz w wyszukiwarce." : "Ryanair and Wizz Air routes, updated daily. Not every route flies every day. The time to spare before the match: an hour to leave the airport and a minute for every kilometre to the stadium. Other airlines are in the search.")}</p>");

        sb.Append(pl
            ? $"<h2>Jak znaleźć tani lot na mecz?</h2><ol><li>Wybierz mecz powyżej. Wyszukiwarka sprawdzi loty w dniu meczu i dwa dni wcześniej.</li><li>Porównaj lotniska: lot na dalsze bywa dużo tańszy, a dojazd pokażemy od razu.</li><li>Dodaj powrót po meczu, także z innego miasta, i zobacz cenę lotów w obie strony.</li><li>Za drogo? Włącz obserwowanie ceny.</li></ol><p>Bilet lotniczy kupujesz zawsze na stronie linii. My niczego nie doliczamy. Bilet na mecz i nocleg kupujesz osobno.</p>"
            : $"<h2>How to find a cheap flight to the match</h2><ol><li>Pick a match above. The search looks at the match day and two days before.</li><li>Compare the airports: a flight to a farther one can be much cheaper, and you see how to get to the stadium at once.</li><li>Add the way back after the match, also from another city, and see the price of both flights.</li><li>Too expensive? Watch the price.</li></ol><p>You always book the flight on the airline's own site. We add nothing to the price. The match ticket and the hotel you book separately.</p>");

        if (close.Count > 0)
            sb.Append($"<h2>{(pl ? "Kluby w okolicy" : "Clubs nearby")}</h2><ul class=\"links\">{string.Concat(close.Select(c => $"<li><a href=\"{ClubPages.Path(c.Club, pl)}\">{E(pl ? c.Club.Pl : c.Club.En)}</a> <small>{(c.Km < 1 ? pl ? "ten sam stadion" : "the same stadium" : $"{c.Km:0} km")}</small></li>"))}</ul>");
        var crumbs = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org", ["@type"] = "BreadcrumbList",
            ["itemListElement"] = new[] { (pl ? "Doleć na mecz" : "Fly to Match", ClubPages.HomePath(pl)), (pl ? "Kluby" : "Clubs", ClubPages.ListPath(pl)), (name, ClubPages.Path(club, pl)) }
                .Select((x, i) => new Dictionary<string, object> { ["@type"] = "ListItem", ["position"] = i + 1, ["name"] = x.Item1, ["item"] = site + x.Item2 }).ToList(),
        });
        return Layout(site, pl, title, description, ClubPages.Path(club, true), ClubPages.Path(club, false), sb.ToString(), $"<script type=\"application/ld+json\">{crumbs}</script>");
    }

    /// <summary>The cheapest way there and back from one country, and when it was looked up.</summary>
    public record LandPrice(string Country, decimal Pln, string? City, DateTime CheckedAtUtc);
    public record NextMatch(Fixture Match, IReadOnlyList<LandPrice> Prices)
    {
        /// <summary>The price for the first readers of this language: from Poland on Polish pages, from the United Kingdom (or the next one known) on English ones.</summary>
        public LandPrice? First => Prices.Count > 0 ? Prices[0] : null;
    }

    static readonly Dictionary<string, (string Pl, string En)> FromLand = new() { ["PL"] = ("z Polski", "from Poland"), ["GB"] = ("z Wielkiej Brytanii", "from the UK"), ["IE"] = ("z Irlandii", "from Ireland"), ["DE"] = ("z Niemiec", "from Germany") };

    /// <summary>The next match and what the flights cost from several countries: the reader opens the search from theirs.</summary>
    static string Prices(NextMatch? n, string name, Team team, string stadium, bool pl, DateOnly today)
    {
        if (n is null || n.Prices.Count == 0) return "";
        var local = Zones.ToLocal(n.Match.KickoffUtc, team.Country);
        var away = n.Match.AwayTeam is { } a ? PlaceNames.Club(pl ? a.NamePl ?? a.Name : a.Name) : n.Match.Away;
        var rows = n.Prices.Select(p => $"<li><div><b>{(pl ? $"Z{FromLand[p.Country].Pl[1..]}: od {p.Pln:0} zł" : $"F{FromLand[p.Country].En[1..]}: PLN {p.Pln:0}")}</b><span>{(p.City is null ? "" : $"{(pl ? "wylot" : "flying from")}: {E(p.City)} · ")}{(pl ? "sprawdzono" : "checked")} {Zones.ToLocal(p.CheckedAtUtc, "PL").ToString("d MMMM", pl ? Pl : En)}</span></div><a href=\"{E(AppLink(team, stadium, pl, n.Match.KickoffKnown ? local : local.Date.AddHours(20), today, p.Country))}\">{(pl ? "Zobacz loty" : "See flights")}</a></li>");
        return $"<h2>{(pl ? "Ile kosztują loty na mecz?" : "How much are the flights?")}</h2><p>{E(name)} – {E(away)}, {E(local.ToString("d MMMM yyyy", pl ? Pl : En))}. {(pl ? "Najtańsze loty w obie strony, 1 osoba:" : "The cheapest return flights, 1 person:")}</p><ul class=\"list\">{string.Concat(rows)}</ul><p class=\"small\">{(pl ? "Ceny lotów szybko się zmieniają. Lecisz z innego kraju? Wybierz go w wyszukiwarce." : "Flight prices change quickly. Flying from another country? Pick it in the search.")}</p>";
    }

    /// <summary>"Arsenal – Chelsea, 17 January 2027, flights from PLN 210. " – what makes the page worth opening from a list of search results.</summary>
    static string NextText(NextMatch? n, string name, Team team, bool pl)
    {
        if (n is null) return "";
        var away = n.Match.AwayTeam is { } a ? PlaceNames.Club(pl ? a.NamePl ?? a.Name : a.Name) : n.Match.Away;
        var day = Zones.ToLocal(n.Match.KickoffUtc, team.Country).ToString("d MMMM yyyy", pl ? Pl : En);
        return $"{name} – {away}, {day}{(n.First is { } p ? pl ? $", loty w obie strony {FromLand[p.Country].Pl} od {p.Pln:0} zł" : $", return flights {FromLand[p.Country].En}: PLN {p.Pln:0}" : "")}. ";
    }

    /// <summary>The next home matches with the prices looked up lately (every night by a job, or by a visitor).</summary>
    static async Task<List<(Team Team, NextMatch Next)>> Next(IReadOnlyList<(Team Team, Fixture? Match)> clubs, CacheStore cache, AirportBook book, bool pl)
    {
        var coming = clubs.Where(x => x.Match is not null).Select(x => (x.Team, Match: x.Match!)).ToList();
        var saved = await cache.PeekMany(coming.SelectMany(x => ClubPages.PricesFrom(x.Team, pl).Select(c => Endpoints.TripKey(c, x.Team, x.Match.KickoffUtc))).Distinct().ToList(), TimeSpan.FromHours(36));
        return coming.Select(x => (x.Team, new NextMatch(x.Match, ClubPages.PricesFrom(x.Team, pl).Select(c =>
        {
            if (saved.GetValueOrDefault(Endpoints.TripKey(c, x.Team, x.Match.KickoffUtc)) is not { } hit || JsonSerializer.Deserialize<Endpoints.HotPrice>(hit.Body) is not { Pln: { } sum } price) return null;
            return new LandPrice(c, sum, book.Find(price.Iata) is { } a ? pl ? PlaceNames.Pl(a.CityPl ?? a.City) : a.City : null, hit.FetchedAtUtc);
        }).OfType<LandPrice>().ToList()))).ToList();
    }

    public static string ListPage(TeamBook teams, string site, bool pl, IReadOnlyDictionary<string, NextMatch>? next = null)
    {
        var title = pl ? "Jak dolecieć na mecz – kluby, lotniska i loty z Polski" : "How to fly to a football match – clubs, airports and direct flights";
        var sb = new StringBuilder($"<nav class=\"crumbs\"><a href=\"{ClubPages.HomeLink(pl)}\">{(pl ? "Doleć na mecz" : "Fly to Match")}</a> › {(pl ? "Kluby" : "Clubs")}</nav>");
        sb.Append($"<h1>{(pl ? "Jak dolecieć na mecz?" : "How to fly to a match")}</h1><p class=\"lead\">{(pl ? "Wybierz klub i zobacz, które lotnisko jest najbliżej stadionu, skąd z Polski dolecisz bez przesiadki i kiedy są najbliższe mecze. W wyszukiwarce znajdziesz też ponad 800 innych klubów z Europy." : "Pick a club to see the airports nearest to the stadium, direct flights and the next home matches. The search has more than 800 other European clubs.")}</p>");
        foreach (var g in ClubPages.All.Select(c => (Club: c, Team: teams.Find(c.TeamId))).Where(x => x.Team is not null).GroupBy(x => Zones.Country(x.Team!.Country)))
            sb.Append($"<h2>{E(Country(g.Key, pl))}</h2><ul class=\"clubs\">{string.Concat(g.Select(x => $"<li><a href=\"{ClubPages.Path(x.Club, pl)}\"><b>{E(pl ? x.Club.Pl : x.Club.En)}</b><small>{E(x.Club.Stadium ?? x.Team!.Venue)}</small>{Next(x.Club.TeamId, x.Team!)}</a></li>"))}</ul>");

        string Next(string id, Team team)
        {
            if (next?.GetValueOrDefault(id) is not { } n) return "";
            var local = Zones.ToLocal(n.Match.KickoffUtc, team.Country);
            var away = n.Match.AwayTeam is { } a ? PlaceNames.Club(pl ? a.NamePl ?? a.Name : a.Name) : n.Match.Away;
            var price = n.First is { } p ? pl ? $"<em>{FromLand[p.Country].Pl} od {p.Pln:0} zł</em>" : $"<em>{FromLand[p.Country].En}: PLN {p.Pln:0}</em>" : "";
            return $"<span>{E(local.ToString("d MMM", pl ? Pl : En))} · {E(away)}</span>{price}";
        }
        sb.Append($"<p><a class=\"cta\" href=\"{ClubPages.HomeLink(pl)}\">{(pl ? "Szukaj lotów" : "Search flights")}</a></p>");
        return Layout(site, pl, title, pl ? "Real Madryt, Barcelona, Inter, Liverpool, Bayern i inne: które lotnisko jest najbliżej stadionu, skąd z Polski dolecisz bez przesiadki i kiedy są najbliższe mecze." : "Real Madrid, Barcelona, Inter, Liverpool, Bayern and more: the airport nearest to the stadium, direct flights and the next home matches.",
            ClubPages.ListPath(true), ClubPages.ListPath(false), sb.ToString());
    }

    public static string AboutPath(bool pl) => pl ? "/pl/informacje" : "/en/about";

    /// <summary>Who runs the site (Site:Operator in the settings – never in the repository), what the prices are and what is stored.</summary>
    public static string AboutPage(string site, bool pl, string? owner)
    {
        const string mail = "kontakt&#64;dolecnamecz.pl";
        var who = string.IsNullOrWhiteSpace(owner) ? "" : pl ? $"<p>Stronę prowadzi: {E(owner)}.</p>" : $"<p>The site is run by: {E(owner)}.</p>";
        var body = pl ? $"""
            <h1>Informacje i prywatność</h1>{who}
            <h2>Co robi ta strona</h2>
            <p>Pomaga znaleźć lot na mecz. Nie sprzedaje lotów, biletów na mecze ani noclegów. Kupujesz zawsze na stronie linii, klubu albo hotelu, na ich warunkach.</p>
            <h2>Ceny</h2>
            <ul><li>Cena obejmuje same loty dla jednej osoby, zwykle z małym bagażem podręcznym.</li>
            <li>Ceny Ryanaira i Wizz Aira pochodzą z ich stron, a innych linii z niedawnych wyszukiwań na Aviasales. Przy locie widać, kiedy cena była sprawdzona.</li>
            <li>Cena mogła się zmienić, więc ostateczną zobaczysz dopiero u przewoźnika. Ceny w innych walutach przeliczamy po kursie NBP.</li></ul>
            <h2>Terminy meczów</h2>
            <p>Ligi często przesuwają mecze. Przed zakupem lotu sprawdź datę i godzinę na stronie klubu.</p>
            <h2>Linki</h2>
            <p>Linki do linii, Google Flights, Booking.com i map są zwykłymi linkami. Nie dostajemy za nie prowizji. Stronę można wesprzeć dobrowolnie przez buycoffee.to.</p>
            <h2>Prywatność</h2>
            <ul><li>Nie ma kont, reklam ani plików cookie tej strony.</li>
            <li>W pamięci Twojej przeglądarki zapisujemy ustawienia, np. język, lotnisko, drużynę i obserwowane loty. Usuniesz je, czyszcząc dane strony w przeglądarce.</li>
            <li>Liczymy odwiedziny: dzień, zakładkę, język, rodzaj urządzenia i stronę, z której ktoś przyszedł. Bez adresu IP i bez danych, po których można kogoś rozpoznać.</li>
            <li>Serwer (Google Cloud) zapisuje adres IP w dziennikach technicznych, a strona używa go do ochrony przed nadmiarem zapytań.</li>
            <li>Gdy otworzysz mapę, jej obrazki pobierają się z OpenStreetMap, które widzi wtedy Twój adres IP.</li></ul>
            <h2>Kontakt</h2><p><a href="mailto:{mail}">{mail}</a></p>
            """ : $"""
            <h1>About and privacy</h1>{who}
            <h2>What this site does</h2>
            <p>It helps you find a flight to a match. It does not sell flights, match tickets or hotels. You always buy on the site of the airline, the club or the hotel, on their terms.</p>
            <h2>Prices</h2>
            <ul><li>A price covers the flights only, for one person, usually with a small cabin bag.</li>
            <li>Ryanair and Wizz Air prices come from their sites, other airlines from recent Aviasales searches. Each flight shows when its price was checked.</li>
            <li>A price may have changed, so the final one is the one the airline shows. Other currencies are converted at the rate of the National Bank of Poland.</li></ul>
            <h2>Match dates</h2>
            <p>Leagues often move matches. Check the date and time on the club's site before you buy a flight.</p>
            <h2>Links</h2>
            <p>Links to airlines, Google Flights, Booking.com and maps are plain links. We get no commission for them. You can support the site voluntarily at buycoffee.to.</p>
            <h2>Privacy</h2>
            <ul><li>There are no accounts, no adverts and no cookies of this site.</li>
            <li>Your browser keeps your settings, such as the language, airport, team and watched flights. Clearing the site's data in the browser removes them.</li>
            <li>We count visits: the day, tab, language, kind of device and the site somebody came from. No IP address and nothing that identifies a person.</li>
            <li>The server (Google Cloud) writes IP addresses to its technical logs, and the site uses them to guard against too many requests.</li>
            <li>When you open a map, its pictures come from OpenStreetMap, which then sees your IP address.</li></ul>
            <h2>Contact</h2><p><a href="mailto:{mail}">{mail}</a></p>
            """;
        return Layout(site, pl, pl ? "Informacje i prywatność – Doleć na mecz" : "About and privacy – Fly to Match",
            pl ? "Skąd są ceny lotów, co obejmują i jakie dane zapisuje strona Doleć na mecz." : "Where the flight prices come from, what they cover and what Fly to Match stores.", AboutPath(true), AboutPath(false), body);
    }

    public static string Sitemap(string site)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\" xmlns:xhtml=\"http://www.w3.org/1999/xhtml\">\n");
        void Add(string pl, string en)
        {
            foreach (var own in new[] { pl, en })
                sb.Append($"  <url><loc>{E(site + own)}</loc><xhtml:link rel=\"alternate\" hreflang=\"pl\" href=\"{E(site + pl)}\"/><xhtml:link rel=\"alternate\" hreflang=\"en\" href=\"{E(site + en)}\"/></url>\n");
        }
        Add("/pl/", "/");
        Add(ClubPages.ListPath(true), ClubPages.ListPath(false));
        Add(AboutPath(true), AboutPath(false));
        foreach (var c in ClubPages.All) Add(ClubPages.Path(c, true), ClubPages.Path(c, false));
        return sb.Append("</urlset>\n").ToString();
    }

    // ---- the frame of a page: the same look as the app (paper, ink, one red), no script needed to read it ----

    static string Layout(string site, bool pl, string title, string description, string? pathPl, string? pathEn, string body, string extra = "", bool index = true)
    {
        var other = pl ? pathEn ?? "/" : pathPl ?? "/pl/";
        return $$"""
            <!doctype html>
            <html lang="{{(pl ? "pl" : "en")}}">
              <head>
                <meta charset="UTF-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1.0" />
                <meta name="color-scheme" content="light dark" />
                <link rel="icon" type="image/svg+xml" href="/logo.svg" />
                {{Head(site, pl, title, description, pathPl, pathEn, index).TrimEnd()}}
                {{extra}}
                <style>{{Css}}</style>
              </head>
              <body>
                <header><a class="brand" href="{{ClubPages.HomeLink(pl)}}"><img src="/logo.svg" alt="" width="40" height="40" />{{(pl ? "Doleć na mecz" : "Fly to Match")}}</a><a href="{{other}}" hreflang="{{(pl ? "en" : "pl")}}" lang="{{(pl ? "en" : "pl")}}">{{(pl ? "English" : "Polski")}}</a></header>
                <main>{{body}}</main>
                <footer><p><a class="coffee" href="https://buycoffee.to/flytomatch" target="_blank" rel="noopener">☕ {{(pl ? "Postaw mi kawę" : "Buy me a coffee")}}</a></p><a href="{{ClubPages.HomeLink(pl)}}">{{(pl ? "Szukaj lotów" : "Search flights")}}</a> · <a href="{{AboutPath(pl)}}">{{(pl ? "Informacje i prywatność" : "About and privacy")}}</a> · <a href="{{ClubPages.ListPath(pl)}}">{{(pl ? "Wszystkie kluby" : "All clubs")}}</a> · <a href="mailto:kontakt@dolecnamecz.pl">{{(pl ? "Kontakt" : "Contact")}}</a></footer>
                <script>{{Count.Replace("LANG", pl ? "pl" : "en")}}</script>
              </body>
            </html>
            """;
    }

    // the same visit counter as in the app (web/src/visits.ts): numbers only, no cookies
    const string Count = """
        (function(){try{if(localStorage.getItem('no-count')==='1')return;var d=new Date().toISOString().slice(0,10),f=localStorage.getItem('visit-day')!==d;localStorage.setItem('visit-day',d);var r=null;if(document.referrer&&new URL(document.referrer).host!==location.host)r=document.referrer;fetch('/api/visit',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({tab:'club',page:true,firstToday:f,device:matchMedia('(max-width: 700px)').matches?'phone':'desktop',lang:'LANG',ref:r}),keepalive:true}).catch(function(){})}catch(e){}})()
        """;

    const string Css = """
        :root{color-scheme:light dark;--bg:#f2eee5;--card:#fffdf7;--line:#d9d1c0;--text:#1d2633;--muted:#5f5949;--link:#1f4f8a;--cta:#c8402a}
        @media (prefers-color-scheme:dark){:root{--bg:#15181d;--card:#1d2128;--line:#363c47;--text:#e9e3d6;--muted:#a29b8c;--link:#8fb4e6;--cta:#c8402a}}
        *{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);font:17px/1.6 "Segoe UI Variable Text","Segoe UI",system-ui,-apple-system,Roboto,sans-serif}
        header,main,footer{max-width:820px;margin:0 auto;padding:14px 18px}header{display:flex;justify-content:space-between;align-items:center;border-bottom:2px solid var(--text)}
        .brand{display:flex;gap:10px;align-items:center;font-weight:800;font-size:1.15rem;color:var(--text);text-decoration:none}a{color:var(--link)}
        h1{font-size:clamp(1.7rem,5vw,2.4rem);line-height:1.15;margin:.5em 0 .4em}h2{font-size:1.35rem;line-height:1.25;margin:1.9em 0 .6em}h3{margin:0 0 .3em;font-size:1.1rem}
        small,.small,.crumbs{color:var(--muted);font-size:.88rem;font-weight:400}.lead{font-size:1.1rem}
        .cta{display:inline-block;background:var(--cta);color:#fff;font-weight:700;text-decoration:none;padding:12px 18px;border-radius:6px}
        .list,.links{list-style:none;padding:0;margin:0;display:grid;gap:8px}.list li{display:flex;gap:12px;justify-content:space-between;align-items:center;background:var(--card);border:1px solid var(--line);border-radius:6px;padding:12px 14px}
        .list span{display:block;color:var(--muted);font-size:.92rem}.list a{white-space:nowrap;font-weight:600}.links{grid-template-columns:repeat(auto-fill,minmax(230px,1fr))}
        .clubs{list-style:none;padding:0;margin:0;display:grid;gap:10px;grid-template-columns:repeat(auto-fill,minmax(230px,1fr))}.clubs a{display:grid;gap:2px;height:100%;align-content:start;background:var(--card);border:1px solid var(--line);border-radius:6px;padding:12px 14px;color:var(--text);text-decoration:none}
        .clubs a:hover{border-color:var(--cta)}.clubs span{font-size:.92rem}.clubs em{font-style:normal;font-weight:700;color:var(--link)}
        .airports{display:grid;gap:10px}.airports section{background:var(--card);border:1px solid var(--line);border-radius:6px;padding:14px 16px}.airports p{margin:.3em 0}.airports ul{margin:.2em 0;padding-left:1.2em}
        .coffee{display:inline-block;padding:.55rem 1rem;border-radius:6px;background:#ffdd57;color:#2b2100;font-weight:700;text-decoration:none}
        footer{margin-top:2.5em;border-top:1px solid var(--line);color:var(--muted);font-size:.92rem}@media (max-width:560px){.list li{flex-direction:column;align-items:flex-start;gap:6px}}
        """;
}
