namespace Tests;

/// <summary>Zapisane prawdziwe odpowiedzi linii (publiczne dane: trasy i ceny) – testy nie łączą się z internetem.</summary>
public static class Fixture
{
    public static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    public static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.FromHours(1));
}
