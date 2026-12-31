using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using StockGenie.Api.Data;

namespace StockGenie.Api.Auth;

public sealed class Passwords
{
    private readonly PasswordHasher<User> _hasher = new(Options.Create(new PasswordHasherOptions { IterationCount = 210_000 }));
    private readonly Lazy<string> _nobody;

    public Passwords() => _nobody = new(() => Hash(Guid.NewGuid().ToString()));

    // The hasher takes the user only for custom subclasses; the built-in one never reads it.
    public string Hash(string password) => _hasher.HashPassword(null!, password);

    /// <summary>
    /// Takes as long for a user who does not exist as for one who does,
    /// so the time of an answer does not tell which usernames are taken.
    /// </summary>
    public bool Verify(User? user, string password) =>
        _hasher.VerifyHashedPassword(null!, user?.PasswordHash ?? _nobody.Value, password) != PasswordVerificationResult.Failed
        && user is not null;
}
