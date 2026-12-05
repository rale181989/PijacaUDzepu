using System.Threading.Channels;
using Microsoft.Extensions.Caching.Memory;

namespace PijacaUDzepu.API.Services;

// Red za e-mailove (agenti SO4): ranije je svaki e-mail išao u svoj Task.Run sa novom SMTP vezom, bez ikakve granice,
// pa je skripta sa gostujućim porudžbinama mogla da šalje poštu na tuđe adrese i potroši Brevo kvotu.
// Sada: jedan radnik šalje redom, red prima najviše 500 poruka (višak se odbacuje uz upozorenje u logu), a ista adresa
// dobija najviše 5 poruka na sat. Zahtev nikad ne čeka SMTP.
public class EmailQueue
{
    public const int MaxPerRecipientPerHour = 5;
    private readonly Channel<(string To, Func<Task> Send)> _channel =
        Channel.CreateBounded<(string, Func<Task>)>(new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly IMemoryCache _cache;
    private readonly ILogger<EmailQueue> _logger;

    public EmailQueue(IMemoryCache cache, ILogger<EmailQueue> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public ChannelReader<(string To, Func<Task> Send)> Reader => _channel.Reader;

    // false: adresa je u poslednjih sat vremena dobila previše poruka ili je red pun
    public bool Enqueue(string to, Func<Task> send)
    {
        var key = "email-to:" + to.Trim().ToLowerInvariant();
        var sent = _cache.TryGetValue(key, out int n) ? n : 0;
        if (sent >= MaxPerRecipientPerHour)
        {
            _logger.LogWarning("E-mail za {Email} nije poslat: više od {Max} poruka na sat.", Mask(to), MaxPerRecipientPerHour);
            return false;
        }
        if (!_channel.Writer.TryWrite((to, send)))
        {
            _logger.LogWarning("Red za e-mail je pun; poruka za {Email} nije poslata.", Mask(to));
            return false;
        }
        _cache.Set(key, sent + 1, TimeSpan.FromHours(1));
        return true;
    }

    // "marko.markovic@gmail.com" -> "ma***@gmail.com": logovi (i Sentry) bez punih adresa (agenti SW16)
    public static string Mask(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return "";
        var at = email.IndexOf('@');
        return at <= 0 ? "***" : email[..Math.Min(2, at)] + "***" + email[at..];
    }
}

public class EmailQueueWorker : BackgroundService
{
    private readonly EmailQueue _queue;
    private readonly ILogger<EmailQueueWorker> _logger;

    public EmailQueueWorker(EmailQueue queue, ILogger<EmailQueueWorker> logger)
    {
        _queue = queue;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var (to, send) in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                try { await send(); }
                catch (Exception ex) { _logger.LogError(ex, "Slanje e-maila na {Email} nije uspelo.", EmailQueue.Mask(to)); }
            }
        }
        catch (OperationCanceledException) { }
    }
}
