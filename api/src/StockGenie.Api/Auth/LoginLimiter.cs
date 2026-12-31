namespace StockGenie.Api.Auth;

/// <summary>Five failed logins for a username close it for the rest of fifteen minutes.</summary>
/// <remarks>shortcut: counted in this process's memory, move it to the database when more than one server runs.</remarks>
public sealed class LoginLimiter(TimeProvider time)
{
    private const int MaxFailures = 5;
    private const int CleanupSize = 10_000;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly Dictionary<string, List<DateTimeOffset>> _attempts = [];
    private readonly Lock _lock = new();

    /// <summary>
    /// Counts the attempt before the password is checked, so requests sent together cannot outrun the limit.
    /// </summary>
    /// <returns>False when the username is closed.</returns>
    public bool TryBegin(string username)
    {
        var now = time.GetUtcNow();
        lock (_lock)
        {
            if (_attempts.Count >= CleanupSize)
            {
                foreach (var stale in _attempts.Where(a => a.Value.TrueForAll(at => now - at >= Window)).Select(a => a.Key).ToList())
                    _attempts.Remove(stale);
            }
            if (!_attempts.TryGetValue(username, out var attempts))
                _attempts[username] = attempts = [];
            attempts.RemoveAll(at => now - at >= Window);
            if (attempts.Count >= MaxFailures)
                return false;
            attempts.Add(now);
            return true;
        }
    }

    public void Succeeded(string username)
    {
        lock (_lock)
            _attempts.Remove(username);
    }
}
