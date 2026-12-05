using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using PijacaUDzepu.API.DataAccess;

namespace PijacaUDzepu.API.Services;

// Token za prijavu (JWT, 30 dana) prestaje da važi čim se promeni lozinka, nalog ugasi, zaključa ili obriše (agenti SW1):
// token nosi SecurityStamp naloga, a pri svakom zahtevu (i SignalR vezi) se poredi sa bazom. Stanje naloga se kešira
// 30 sekundi da ne bi svaki zahtev išao u bazu; promena lozinke, gašenje i brisanje briše keš odmah.
public class TokenRevocation
{
    public const string StampClaim = "stamp";
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);
    private readonly IMemoryCache _cache;

    public TokenRevocation(IMemoryCache cache) => _cache = cache;

    private record UserState(bool Usable, string? Stamp);

    private static string Key(int userId) => $"token-state:{userId}";

    public void Invalidate(int userId) => _cache.Remove(Key(userId));

    // true = token je i dalje važeći
    public async Task<bool> IsValid(ClaimsPrincipal principal, DataContext context)
    {
        if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return false;
        // Token bez otiska (izdat pre ove zaštite) više ne važi: korisnik se jednom ponovo prijavi
        var stamp = principal.FindFirstValue(StampClaim);
        if (string.IsNullOrEmpty(stamp)) return false;

        var state = await _cache.GetOrCreateAsync(Key(userId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheFor;
            var user = await context.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.IsActive, u.LockoutEnd, u.SecurityStamp })
                .FirstOrDefaultAsync();
            if (user == null) return new UserState(false, null);
            // Zaključan seed nalog (LockoutEnd = MaxValue) ili nalog zaključan do nekog trenutka
            var locked = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow;
            return new UserState(user.IsActive && !locked, user.SecurityStamp);
        });
        return state != null && state.Usable && state.Stamp == stamp;
    }
}
