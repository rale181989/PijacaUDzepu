using System.Text.RegularExpressions;

namespace PijacaUDzepu.API.Helpers;

// Keširanje fajlova klijenta (Angular build u wwwroot): ponovno otvaranje aplikacije ne skida ponovo ono što se nije promenilo.
// - fajl sa heš-om u imenu (main-FJMPKS4H.js, chunk-…, media/inter-…-IYF56FF6.woff2, Ionic-ov p-0517aec4.entry.js)
//   nikad ne menja sadržaj – novi build daje novo ime – pa se kešira godinu dana bez provere
// - index.html i manifest.json uvek se proveravaju (no-cache + ETag → 304), da posle deploy-a odmah stigne nova verzija
// - ikonice (svg/) i assets/ (logo, slike) jedan dan; ostalo bez heša (npr. ionic/ionic.esm.js) uvek se proverava
// - slike proizvoda u /Resources imaju GUID u imenu, pa takođe godinu dana
public static partial class StaticCache
{
    public const string Immutable = "public, max-age=31536000, immutable";
    public const string OneDay = "public, max-age=86400";
    public const string Revalidate = "no-cache";

    [GeneratedRegex(@"(-[A-Z0-9]{8}|^p-[0-9a-f]{8}(\.entry)?)\.(js|mjs|css|woff2?|ttf|png|jpe?g|gif|svg|webp|avif)$")]
    private static partial Regex HashedName();

    public static string For(string requestPath)
    {
        var path = requestPath.Replace('\\', '/');
        var name = path[(path.LastIndexOf('/') + 1)..];
        if (path.StartsWith("/Resources/", StringComparison.OrdinalIgnoreCase)) return Immutable;
        if (HashedName().IsMatch(name)) return Immutable;
        if (path.StartsWith("/svg/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/assets/", StringComparison.OrdinalIgnoreCase))
            return OneDay;
        return Revalidate;
    }
}
