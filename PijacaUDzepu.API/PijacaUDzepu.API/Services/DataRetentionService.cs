using System.IO.Compression;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PijacaUDzepu.API.DataAccess;
using PijacaUDzepu.API.Helpers;
using PijacaUDzepu.API.Models;
using PijacaUDzepu.API.Models.Enums;
using PijacaUDzepu.API.Services.Interfaces;

namespace PijacaUDzepu.API.Services;

// Rokovi čuvanja podataka (Retention:* u konfiguraciji, env Retention__*). 0 isključuje taj korak.
public class RetentionSettings
{
    public bool Enabled { get; init; } = true;                 // automatski krug jednom dnevno (DataRetentionWorker)
    public int PasswordResetDays { get; init; } = 1;           // linkovi za novu lozinku, dana posle isteka
    public int InvitationDays { get; init; } = 30;             // pozivnice prodavcima, dana posle isteka
    public int CourierDeclineDays { get; init; } = 7;          // kurirova "Odbij", za zatvorene porudžbine
    public int StockAlertDays { get; init; } = 180;            // "Obavesti me" koje se nikad nije ispunilo
    public int DeviceTokenDays { get; init; } = 120;           // telefon koji se toliko nije javio
    public int SupportResolvedDays { get; init; } = 365;       // rešeni zahtevi za podršku
    public int AnonymizeAfterMonths { get; init; } = 12;       // završene porudžbine: bez imena gosta, telefona, adrese, e-pošte i napomene
    public int ArchiveAfterMonths { get; init; } = 24;         // završene porudžbine u arhivu (R2) pa iz baze; samo uz R2__ArchiveBucket
    public int MaxArchiveMonthsPerRun { get; init; } = 3;      // da jedan krug ne traje predugo

    public static RetentionSettings From(IConfiguration config)
    {
        var s = config.GetSection("Retention");
        int Get(string key, int def) => Math.Max(0, s.GetValue(key, def));
        return new RetentionSettings
        {
            Enabled = s.GetValue("Enabled", true),
            PasswordResetDays = Get(nameof(PasswordResetDays), 1),
            InvitationDays = Get(nameof(InvitationDays), 30),
            CourierDeclineDays = Get(nameof(CourierDeclineDays), 7),
            StockAlertDays = Get(nameof(StockAlertDays), 180),
            DeviceTokenDays = Get(nameof(DeviceTokenDays), 120),
            SupportResolvedDays = Get(nameof(SupportResolvedDays), 365),
            AnonymizeAfterMonths = Get(nameof(AnonymizeAfterMonths), 12),
            ArchiveAfterMonths = Get(nameof(ArchiveAfterMonths), 24),
            MaxArchiveMonthsPerRun = Math.Max(1, s.GetValue(nameof(MaxArchiveMonthsPerRun), 3)),
        };
    }
}

public interface IDataRetentionService
{
    RetentionSettings Settings { get; }
    bool ArchiveEnabled { get; }
    // Jedan krug održavanja; null ako je drugi krug upravo u toku
    Task<MaintenanceRun?> Run(bool manual, DateTime? nowUtc = null);
}

// Održavanje baze da ne raste bez potrebe (kao velike firme: vrući podaci u bazi, stari u jeftinoj arhivi):
// 1. briše smeće koje niko više ne čita (istekli linkovi, stare pozivnice, kurirova odbijanja, "Obavesti me",
//    tokeni telefona koji se ne javljaju, stari rešeni zahtevi za podršku)
// 2. anonimizuje završene porudžbine starije od AnonymizeAfterMonths (zakon o zaštiti podataka: ne čuvati lične
//    podatke duže nego što treba) – iznosi, stavke i ocene ostaju za izveštaje
// 3. ako je podešen privatni R2 bucket, završene porudžbine starije od ArchiveAfterMonths seli u arhivu po mesecima
//    (JSON.gz bez ličnih podataka) i ostavlja zbir meseca u OrderArchives; tek posle uspešnog snimanja briše ih iz baze
public class DataRetentionService : IDataRetentionService
{
    public const string AnonymizedName = "Anonimizovano";
    private const string DeletedAccountName = "Obrisan nalog";
    private static readonly OrderStatus[] OpenStatuses =
        { OrderStatus.Pending, OrderStatus.Confirmed, OrderStatus.ReadyForPickup, OrderStatus.InDelivery };
    private const int KeepRuns = 200;
    // Enumi u arhivi kao imena ("Completed"), ne brojevi
    private static readonly JsonSerializerOptions ArchiveJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };
    // Ručni i automatski krug nikad ne idu istovremeno
    private static readonly SemaphoreSlim Gate = new(1, 1);

    private readonly DataContext _context;
    private readonly IArchiveStorage? _archive;
    private readonly ILogger<DataRetentionService> _logger;

    public RetentionSettings Settings { get; }
    public bool ArchiveEnabled => _archive != null && Settings.ArchiveAfterMonths > 0;

    public DataRetentionService(DataContext context, IConfiguration config, ILogger<DataRetentionService> logger,
        IArchiveStorage? archive = null)
    {
        _context = context;
        _logger = logger;
        _archive = archive;
        Settings = RetentionSettings.From(config);
    }

    public async Task<MaintenanceRun?> Run(bool manual, DateTime? nowUtc = null)
    {
        if (!await Gate.WaitAsync(0)) return null;
        // I između više instanci servera (preklapanje pri deploy-u): Postgres advisory lock na istoj vezi
        await _context.Database.OpenConnectionAsync();
        var locked = await _context.Database.SqlQueryRaw<bool>("SELECT pg_try_advisory_lock(73120401) AS \"Value\"").SingleAsync();
        if (!locked)
        {
            await _context.Database.CloseConnectionAsync();
            Gate.Release();
            return null;
        }
        try
        {
            var now = nowUtc ?? DateTime.UtcNow;
            var run = new MaintenanceRun { Manual = manual, StartedAt = DateTime.UtcNow };
            _context.MaintenanceRuns.Add(run);
            await _context.SaveChangesAsync();

            var parts = new List<string>();
            void Add(string label, int n) { if (n > 0) parts.Add($"{label}: {n}"); }
            try
            {
                var s = Settings;
                if (s.PasswordResetDays > 0)
                    Add("Istekli linkovi za lozinku", await _context.PasswordResets
                        .Where(r => r.ExpiresAt < now.AddDays(-s.PasswordResetDays)).ExecuteDeleteAsync());
                if (s.InvitationDays > 0)
                    Add("Stare pozivnice prodavcima", await _context.VendorInvitations
                        .Where(i => i.ExpiresAt < now.AddDays(-s.InvitationDays)).ExecuteDeleteAsync());
                if (s.CourierDeclineDays > 0)
                    Add("Odbijanja kurira", await _context.CourierDeclines
                        .Where(d => d.CreatedAt < now.AddDays(-s.CourierDeclineDays) && !OpenStatuses.Contains(d.Order.Status))
                        .ExecuteDeleteAsync());
                if (s.StockAlertDays > 0)
                    Add("Stari \"Obavesti me\"", await _context.StockAlerts
                        .Where(a => a.CreatedAt < now.AddDays(-s.StockAlertDays)).ExecuteDeleteAsync());
                if (s.DeviceTokenDays > 0)
                    Add("Neaktivni telefoni (push)", await _context.DeviceTokens
                        .Where(d => d.LastSeenAt < now.AddDays(-s.DeviceTokenDays)).ExecuteDeleteAsync());
                if (s.SupportResolvedDays > 0)
                    Add("Rešeni zahtevi za podršku", await _context.SupportRequests
                        .Where(r => r.IsResolved && r.ResolvedAt < now.AddDays(-s.SupportResolvedDays)).ExecuteDeleteAsync());
                if (s.AnonymizeAfterMonths > 0)
                {
                    var before = now.AddMonths(-s.AnonymizeAfterMonths);
                    Add("Anonimizovane porudžbine", await Anonymize(before));
                    // Komentar uz ocenu je slobodan tekst; zvezdice ostaju za prosek prodavca
                    await _context.OrderRatings
                        .Where(r => r.Comment != null && r.Order != null && r.Order.CreatedAt < before && !OpenStatuses.Contains(r.Order.Status))
                        .ExecuteUpdateAsync(set => set.SetProperty(r => r.Comment, (string?)null));
                }
                if (ArchiveEnabled)
                    await ArchiveOldMonths(now, parts);

                // Dnevnik održavanja ne raste ni sam: ostaje poslednjih 200 krugova
                var keepFrom = await _context.MaintenanceRuns.OrderByDescending(r => r.Id).Skip(KeepRuns - 1)
                    .Select(r => (int?)r.Id).FirstOrDefaultAsync();
                if (keepFrom.HasValue)
                    await _context.MaintenanceRuns.Where(r => r.Id < keepFrom.Value).ExecuteDeleteAsync();

                run.Summary = parts.Count == 0 ? "Ništa za čišćenje." : string.Join(" · ", parts);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Održavanje baze nije uspelo.");
                _context.ChangeTracker.Clear();
                _context.MaintenanceRuns.Attach(run);
                run.Summary = parts.Count == 0 ? "" : string.Join(" · ", parts);
                run.Error = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
                _context.Entry(run).State = EntityState.Modified;
            }
            run.FinishedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            _logger.LogInformation("Održavanje baze: {Summary}", run.Error ?? run.Summary);
            return run;
        }
        finally
        {
            try { await _context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_unlock(73120401)"); } catch { /* veza se zatvara svakako */ }
            await _context.Database.CloseConnectionAsync();
            Gate.Release();
        }
    }

    // Lični podaci iz završenih porudžbina starijih od roka; nalog kupca ostaje (njegovi podaci su u nalogu)
    private Task<int> Anonymize(DateTime before) =>
        _context.Orders
            .Where(o => o.CreatedAt < before && !OpenStatuses.Contains(o.Status) &&
                (o.ContactPhone != null || o.DeliveryAddress != null || o.GuestEmail != null || o.Note != null || o.TrackingCode != null ||
                 o.VendorMessage != null || (o.NotDeliveredReason != null && o.NotDeliveredReason != "–") ||
                 (o.CustomerId == null && o.GuestName != null && o.GuestName != AnonymizedName && o.GuestName != DeletedAccountName)))
            .ExecuteUpdateAsync(set => set
                .SetProperty(o => o.ContactPhone, (string?)null)
                .SetProperty(o => o.DeliveryAddress, (string?)null)
                .SetProperty(o => o.GuestEmail, (string?)null)
                .SetProperty(o => o.Note, (string?)null)
                .SetProperty(o => o.TrackingCode, (string?)null)
                .SetProperty(o => o.VendorMessage, (string?)null)
                .SetProperty(o => o.NotDeliveredReason, o => o.NotDeliveredReason == null ? null : "–")
                .SetProperty(o => o.GuestName, o => o.CustomerId == null && o.GuestName != DeletedAccountName ? AnonymizedName : o.GuestName));

    // Završene porudžbine starije od roka čija korpa (CheckoutId) nema nijednu otvorenu porudžbinu
    private IQueryable<Order> ArchivableOrders(DateTime limitUtc) =>
        _context.Orders.Where(o => o.CreatedAt < limitUtc && !OpenStatuses.Contains(o.Status)
            && (o.CheckoutId == null || !_context.Orders.Any(x => x.CheckoutId == o.CheckoutId && OpenStatuses.Contains(x.Status))));

    // Celi meseci (lokalno vreme) stariji od roka: fajl u arhivu, zbir u OrderArchives, pa brisanje iz baze
    private async Task ArchiveOldMonths(DateTime now, List<string> parts)
    {
        var local = LocalTime.ToLocal(now);
        var limitUtc = LocalTime.ToUtc(new DateTime(local.Year, local.Month, 1).AddMonths(-Settings.ArchiveAfterMonths));

        for (var i = 0; i < Settings.MaxArchiveMonthsPerRun; i++)
        {
            var oldest = await ArchivableOrders(limitUtc)
                .MinAsync(o => (DateTime?)o.CreatedAt);
            if (oldest == null) return;

            var ol = LocalTime.ToLocal(oldest.Value);
            var monthStart = new DateTime(ol.Year, ol.Month, 1);
            var fromUtc = LocalTime.ToUtc(monthStart);
            var toUtc = LocalTime.ToUtc(monthStart.AddMonths(1));

            // Samo podaci koji trebaju za kasnije provere i izveštaje – bez telefona, adrese, e-pošte i napomene
            var orders = await ArchivableOrders(limitUtc).AsNoTracking()
                .Where(o => o.CreatedAt >= fromUtc && o.CreatedAt < toUtc)
                .OrderBy(o => o.Id)
                .Select(o => new
                {
                    o.Id, o.CheckoutId, o.CreatedAt, o.UpdatedAt, o.Status, o.Fulfillment,
                    o.VendorId, VendorName = o.Vendor.Name, Guest = o.CustomerId == null, o.CourierId, o.TotalAmount, o.DeliveryFee,
                    o.RespondedAt, o.CourierAssignedAt, o.PickedUpAt, o.DeliveredAt,
                    o.ClosedByAdminAt,
                    Items = o.Items.Select(it => new { it.ProductId, it.ProductName, it.Quantity, it.Unit, it.UnitPrice, it.TotalPrice }).ToList(),
                    Rating = o.Rating == null ? null : new { o.Rating.VendorScore, o.Rating.CourierScore }
                })
                .ToListAsync();
            if (orders.Count == 0) return;

            var month = DateOnly.FromDateTime(monthStart);
            byte[] file;
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, CompressionLevel.SmallestSize, leaveOpen: true))
                    await JsonSerializer.SerializeAsync(gz, new { month = month.ToString("yyyy-MM"), createdAt = DateTime.UtcNow, orders }, ArchiveJson);
                file = ms.ToArray();
            }
            var key = await _archive!.Save(file, $"orders/{month:yyyy-MM}/{Guid.NewGuid():N}.json.gz", "application/gzip");

            var completed = orders.Where(o => o.Status == OrderStatus.Completed).ToList();
            var archive = new OrderArchive
            {
                Month = month,
                OrderCount = orders.Count,
                CompletedCount = completed.Count,
                GoodsTotal = completed.Sum(o => o.TotalAmount),
                DeliveryFees = completed.Sum(o => o.DeliveryFee),
                Vendors = orders.GroupBy(o => o.VendorId).Select(g => new OrderArchiveVendor
                {
                    VendorId = g.Key,
                    VendorName = g.First().VendorName,
                    Orders = g.Count(),
                    Completed = g.Count(o => o.Status == OrderStatus.Completed),
                    Goods = g.Where(o => o.Status == OrderStatus.Completed).Sum(o => o.TotalAmount)
                }).OrderByDescending(v => v.Goods).ToList(),
                FileKey = key,
                SizeBytes = file.LongLength
            };

            // Zbir i brisanje zajedno: ili oba ili nijedno (fajl je već sačuvan, pa se ništa ne gubi)
            var ids = orders.Select(o => o.Id).ToList();
            await using var tx = await _context.Database.BeginTransactionAsync();
            _context.OrderArchives.Add(archive);
            await _context.SaveChangesAsync();
            await _context.Orders.Where(o => ids.Contains(o.Id)).ExecuteDeleteAsync();
            await tx.CommitAsync();
            parts.Add($"Arhiviran mesec {month:MM.yyyy}: {orders.Count} porudžbina");
        }
    }
}

// Jednom dnevno pokreće održavanje baze (prvi put 10 minuta posle starta; poslednji krug se čita iz baze,
// pa restart ili deploy ne pokreće čišćenje više puta dnevno). Retention__Enabled=false ga isključuje.
public class DataRetentionWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DataRetentionWorker> _logger;
    private readonly bool _enabled;

    public DataRetentionWorker(IServiceScopeFactory scopeFactory, ILogger<DataRetentionWorker> logger, IConfiguration config)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _enabled = RetentionSettings.From(config).Enabled;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_enabled)
        {
            _logger.LogInformation("Automatsko održavanje baze je isključeno (Retention__Enabled=false).");
            return;
        }
        try { await Task.Delay(TimeSpan.FromMinutes(10), stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<DataContext>();
                var last = await context.MaintenanceRuns.Where(r => !r.Manual)
                    .MaxAsync(r => (DateTime?)r.StartedAt, stoppingToken);
                if (last == null || last < DateTime.UtcNow.AddHours(-23))
                    await scope.ServiceProvider.GetRequiredService<IDataRetentionService>().Run(manual: false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Automatsko održavanje baze nije uspelo.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
