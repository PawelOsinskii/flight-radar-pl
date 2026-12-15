namespace Tests;

/// <summary>Real airline responses saved once (public data: routes and prices) – tests never go online.</summary>
public static class Fixture
{
    public static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    public static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.FromHours(1));
}
