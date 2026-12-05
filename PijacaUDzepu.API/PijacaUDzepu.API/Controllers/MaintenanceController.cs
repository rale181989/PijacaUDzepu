using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PijacaUDzepu.API.Controllers.Base;
using PijacaUDzepu.API.DataAccess;
using PijacaUDzepu.API.Helpers;
using PijacaUDzepu.API.Models.Enums;
using PijacaUDzepu.API.Services;

namespace PijacaUDzepu.API.Controllers;

// Strana "Podaci" za SuperAdmin-a (/admin-data): koliko je baza velika i koliko raste, šta je održavanje
// (DataRetentionService) obrisalo i arhiviralo, i dugme za ručno pokretanje održavanja.
[Authorize(Policy = "RequireSuperAdmin")]
public class MaintenanceController : BaseApiController
{
    private readonly DataContext _context;
    private readonly IDataRetentionService _retention;

    public MaintenanceController(DataContext context, IDataRetentionService retention)
    {
        _context = context;
        _retention = retention;
    }

    public record TableSize(string Name, long Bytes, long Rows);

    [HttpGet("overview")]
    public async Task<IActionResult> Overview()
    {
        var databaseBytes = await _context.Database
            .SqlQueryRaw<long>("SELECT pg_database_size(current_database()) AS \"Value\"").SingleAsync();
        // Veličina sa indeksima; broj redova je procena Postgres-a (reltuples), dovoljna za praćenje rasta
        var tables = await _context.Database.SqlQueryRaw<TableSize>(
            // n_live_tup (statistika) umesto reltuples: tabela koju Postgres još nije analizirao inače pokaže 0 (DQ3)
            "SELECT c.relname AS \"Name\", pg_total_relation_size(c.oid) AS \"Bytes\", " +
            "GREATEST(COALESCE(s.n_live_tup, 0), c.reltuples::bigint, 0) AS \"Rows\" " +
            "FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace " +
            "LEFT JOIN pg_stat_user_tables s ON s.relid = c.oid " +
            "WHERE c.relkind = 'r' AND n.nspname = 'public' ORDER BY 2 DESC").ToListAsync();

        // Porudžbine po mesecu za poslednjih 12 meseci, po beogradskom vremenu kao izveštaji i arhiva (DQ16)
        var localNow = LocalTime.Now;
        var from = new DateTime(localNow.Year, localNow.Month, 1).AddMonths(-11);
        var created = await _context.Orders.Where(o => o.CreatedAt >= LocalTime.ToUtc(from))
            .Select(o => o.CreatedAt).ToListAsync();
        var byMonth = created.Select(LocalTime.ToLocal)
            .GroupBy(d => new { d.Year, d.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
            .ToList();
        var months = Enumerable.Range(0, 12).Select(i => from.AddMonths(i))
            .Select(m => new { year = m.Year, month = m.Month, count = byMonth.FirstOrDefault(x => x.Year == m.Year && x.Month == m.Month)?.Count ?? 0 })
            .ToList();

        var runs = await _context.MaintenanceRuns.OrderByDescending(r => r.Id).Take(10)
            .Select(r => new { r.StartedAt, r.FinishedAt, r.Manual, r.Summary, r.Error }).ToListAsync();
        var archives = await _context.OrderArchives.OrderByDescending(a => a.Month).Take(36)
            .Select(a => new { a.Month, a.OrderCount, a.CompletedCount, a.GoodsTotal, a.DeliveryFees, a.SizeBytes, a.CreatedAt, a.Vendors })
            .ToListAsync();

        return Ok(new
        {
            databaseBytes,
            tables,
            ordersByMonth = months,
            totalOrders = await _context.Orders.CountAsync(),
            oldestOrderAt = await _context.Orders.MinAsync(o => (DateTime?)o.CreatedAt),
            openOrders = await _context.Orders.CountAsync(o => o.Status == OrderStatus.Pending || o.Status == OrderStatus.Confirmed
                || o.Status == OrderStatus.ReadyForPickup || o.Status == OrderStatus.InDelivery),
            runs,
            archives,
            settings = _retention.Settings,
            archiveEnabled = _retention.ArchiveEnabled
        });
    }

    // Ručno pokretanje (npr. posle promene rokova); isti posao kao noćni krug
    [HttpPost("run")]
    public async Task<IActionResult> Run()
    {
        var run = await _retention.Run(manual: true);
        if (run == null) return BadRequest(new { message = L.T("Čišćenje baze je već u toku.") });
        return Ok(new { run.StartedAt, run.FinishedAt, run.Manual, run.Summary, run.Error });
    }
}
