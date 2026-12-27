namespace HaritaGhar.Infrastructure.Persistence.Outbox;

internal static class RetryDelay
{
    // Doubles from two seconds up to the ceiling. The exponent is capped first because an attempt count
    // that keeps growing would otherwise overflow the TimeSpan.
    public static TimeSpan ForAttempt(int attempt, TimeSpan ceiling)
    {
        var delay = TimeSpan.FromSeconds(Math.Pow(2, Math.Clamp(attempt, 1, 16)));

        return delay < ceiling ? delay : ceiling;
    }
}
