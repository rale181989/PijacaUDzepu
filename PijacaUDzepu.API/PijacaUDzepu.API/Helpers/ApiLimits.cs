namespace PijacaUDzepu.API.Helpers;

// Ograničenja zaštite od zatrpavanja zahtevima (agenti SO*), na jednom mestu da ih testovi i dokumentacija vide
public static class ApiLimits
{
    public const int GlobalPerMinute = 600;          // zahteva ka /api u minuti po IP adresi
    public const long MaxBodyBytes = 1_000_000;      // telo zahteva (JSON); upload slike ima svoj limit
    public const long MaxImageUploadBytes = 6_000_000;
    public const int MaxCartItems = 100;             // stavki u jednoj porudžbini
    public const int MaxIdsInList = 500;             // id-jeva u filteru omiljenih i sinhronizaciji
    public const int MaxSubscriptionsPerConnection = 10; // kodova za praćenje po SignalR vezi
    public const int MaxDeviceTokensPerUser = 10;    // telefona za push po nalogu
    public const int MaxSearchLength = 100;          // dužina pretrage proizvoda
}
