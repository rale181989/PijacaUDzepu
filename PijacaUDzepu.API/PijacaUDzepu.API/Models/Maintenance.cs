namespace PijacaUDzepu.API.Models;

// Jedan krug održavanja baze (DataRetentionService): šta je obrisano, anonimizovano i arhivirano.
// Čuva se poslednjih 200 krugova; admin ih vidi na strani "Podaci" (/admin-data).
public class MaintenanceRun
{
    public int Id { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }
    // Ručno pokrenut iz admin panela (inače automatski, jednom dnevno)
    public bool Manual { get; set; }
    // Kratak opis na srpskom, npr. "Linkovi za lozinku: 3 · Anonimizovano porudžbina: 120"
    public string Summary { get; set; } = string.Empty;
    public string? Error { get; set; }
}

// Arhiva jednog meseca porudžbina: fajl (JSON.gz) u privatnom R2 bucket-u i zbirni podaci koji ostaju u bazi,
// pa se vidi promet i posle brisanja detalja (porudžbine se brišu tek kad je fajl sačuvan).
public class OrderArchive
{
    public int Id { get; set; }
    // Prvi dan meseca (lokalno vreme, Europe/Belgrade)
    public DateOnly Month { get; set; }
    public int OrderCount { get; set; }
    public int CompletedCount { get; set; }
    // Vrednost robe i usluga kurira, samo završene (Completed) porudžbine – kao "Promet" u izveštajima
    public decimal GoodsTotal { get; set; }
    public decimal DeliveryFees { get; set; }
    // Po prodavcu: { vendorId, vendorName, orders, completed, goods } (jsonb)
    public List<OrderArchiveVendor> Vendors { get; set; } = new();
    public string FileKey { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class OrderArchiveVendor
{
    public int VendorId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public int Orders { get; set; }
    public int Completed { get; set; }
    public decimal Goods { get; set; }
}
