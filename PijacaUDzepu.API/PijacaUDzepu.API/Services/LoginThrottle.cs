using Microsoft.Extensions.Caching.Memory;

namespace PijacaUDzepu.API.Services;

// Zaključavanje prijave posle 10 pogrešnih lozinki, ali samo za adresu sa koje su stigle.
// Ranije se zaključavao ceo nalog (Identity lockout), pa je bilo ko mogao da zaključa tuđi nalog, i admin.
// Ključ sadrži SecurityStamp, pa nova lozinka (zaboravljena lozinka, reset od admina) briše raniji brojač.
public class LoginThrottle
{
    public const int MaxFailures = 10;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly IMemoryCache _cache;

    public LoginThrottle(IMemoryCache cache) => _cache = cache;

    private static string Key(int userId, string? securityStamp, string ip) => $"login-fail:{userId}:{securityStamp}:{ip}";

    public bool IsBlocked(int userId, string? securityStamp, string ip) =>
        _cache.TryGetValue(Key(userId, securityStamp, ip), out int failures) && failures >= MaxFailures;

    // Vraća true kada je ovim pokušajem prijava sa te adrese zaključana
    public bool RecordFailure(int userId, string? securityStamp, string ip)
    {
        var key = Key(userId, securityStamp, ip);
        var failures = _cache.TryGetValue(key, out int current) ? current + 1 : 1;
        _cache.Set(key, failures, Window);
        return failures >= MaxFailures;
    }

    public void Reset(int userId, string? securityStamp, string ip) => _cache.Remove(Key(userId, securityStamp, ip));

    // Pogađanje jednog naloga sa mnogo adresa (agenti SW8): posle 20 pogrešnih lozinki u 15 minuta, sa bilo koje adrese,
    // svaka sledeća prijava na taj nalog čeka 2 s. Nalog se ne zaključava (napadač ne sme da zaključa tuđi nalog),
    // ali pogađanje postaje sporo; brojač se briše posle uspešne prijave ili nove lozinke (SecurityStamp).
    public const int AccountSlowdownAfter = 20;
    private static string AccountKey(int userId, string? securityStamp) => $"login-fail-account:{userId}:{securityStamp}";

    public int RecordAccountFailure(int userId, string? securityStamp)
    {
        var key = AccountKey(userId, securityStamp);
        var failures = _cache.TryGetValue(key, out int current) ? current + 1 : 1;
        _cache.Set(key, failures, Window);
        return failures;
    }

    public bool AccountIsSlowed(int userId, string? securityStamp) =>
        _cache.TryGetValue(AccountKey(userId, securityStamp), out int failures) && failures >= AccountSlowdownAfter;

    public void ResetAccount(int userId, string? securityStamp) => _cache.Remove(AccountKey(userId, securityStamp));
}
