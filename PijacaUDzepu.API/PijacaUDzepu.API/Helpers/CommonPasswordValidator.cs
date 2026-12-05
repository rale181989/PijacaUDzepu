using Microsoft.AspNetCore.Identity;
using PijacaUDzepu.API.Models;

namespace PijacaUDzepu.API.Helpers;

// Odbija najčešće lozinke koje napadači probaju prve (agenti SW8): "password", "lozinka1", "qwerty123"…
public class CommonPasswordValidator : IPasswordValidator<User>
{
    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "password1", "password12", "password123", "passw0rd", "qwertyui", "qwerty12", "qwerty123", "qwertyuiop",
        "iloveyou", "sunshine", "princess", "football", "baseball", "welcome1", "welcome123", "abc12345", "abcd1234",
        "letmein1", "dragon12", "monkey12", "master12", "superman", "trustno1", "1q2w3e4r", "1qaz2wsx", "zaq12wsx",
        "asdfghjk", "asdf1234", "aaaaaaaa", "lozinka", "lozinka1", "lozinka12", "lozinka123", "sifra123", "sifra1234",
        "pijaca123", "pijacaudzepu", "novisad1", "novisad123", "srbija123", "beograd1", "mojalozinka", "test1234",
        "changeme", "changeme1", "admin123", "administrator", "user1234", "korisnik1"
    };

    public Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user, string? password)
    {
        if (password != null && Common.Contains(password.Trim()))
            return Task.FromResult(IdentityResult.Failed(new IdentityError
            {
                Code = "CommonPassword",
                Description = L.T("Ova lozinka je previše česta. Izaberite drugu.")
            }));
        return Task.FromResult(IdentityResult.Success);
    }
}
