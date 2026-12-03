namespace PijacaUDzepu.API.Services.Interfaces;

// Privatno skladište za arhivu starih porudžbina (ne javni bucket sa slikama).
public interface IArchiveStorage
{
    // Snima fajl pod ključem (npr. "orders/2024-03/<guid>.json.gz") i vraća taj ključ
    Task<string> Save(byte[] content, string key, string contentType);
}
