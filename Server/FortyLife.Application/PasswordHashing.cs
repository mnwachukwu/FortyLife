using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace FortyLife.Application;

/// <summary>
/// Argon2id work factors. The defaults are OWASP's headline minimum of 19 MiB, two passes and one
/// lane. ⚠ Not Docketflow's 1 GB and eight lanes: on a shared API box that is an availability
/// problem on an endpoint anyone can reach, and OWASP rates the five listed configurations as equal.
/// </summary>
public sealed record PasswordHashingOptions
{
    public const string Section = "PasswordHashing";

    public int MemoryKib { get; init; } = 19456;

    public int Iterations { get; init; } = 2;

    public int Parallelism { get; init; } = 1;

    public int SaltBytes { get; init; } = 16;

    public int HashBytes { get; init; } = 32;
}

public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>
    /// Whether the password matches. <paramref name="stored"/> is nullable because an unknown
    /// address has no hash, and that case still costs a derivation.
    /// </summary>
    bool Verify(string password, string? stored);

    /// <summary>
    /// True when <paramref name="stored"/> was made with weaker settings than the current ones, so
    /// the caller can re-hash during a login that already has the plaintext.
    /// </summary>
    bool NeedsRehash(string? stored);
}

/// <summary>
/// Argon2id in PHC string format: <c>$argon2id$v=19$m=19456,t=2,p=1$salt$hash</c>. The work factors
/// are stored with the hash so they can be raised later without invalidating existing passwords.
/// </summary>
public sealed class PasswordHasher(PasswordHashingOptions options) : IPasswordHasher
{
    public PasswordHasher()
        : this(new PasswordHashingOptions())
    {
    }

    /// <summary>A salt for the decoy derivation, so an absent hash costs what a real one does.</summary>
    private readonly byte[] _decoySalt = RandomNumberGenerator.GetBytes(16);

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        var salt = RandomNumberGenerator.GetBytes(options.SaltBytes);
        var hash = Derive(password, salt, options.MemoryKib, options.Iterations, options.Parallelism, options.HashBytes);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"$argon2id$v=19$m={options.MemoryKib},t={options.Iterations},p={options.Parallelism}${Encode(salt)}${Encode(hash)}");
    }

    public bool Verify(string password, string? stored)
    {
        ArgumentNullException.ThrowIfNull(password);

        if (!TryParse(stored, out var parsed))
        {
            // ⚠ Derive anyway. Returning here makes an unknown address answer in under a
            // millisecond where a wrong password takes the full cost, which is enough to tell
            // which addresses have accounts.
            _ = Derive(password, _decoySalt, options.MemoryKib, options.Iterations, options.Parallelism, options.HashBytes);

            return false;
        }

        var computed = Derive(
            password,
            parsed.Salt,
            parsed.MemoryKib,
            parsed.Iterations,
            parsed.Parallelism,
            parsed.Hash.Length);

        return CryptographicOperations.FixedTimeEquals(computed, parsed.Hash);
    }

    public bool NeedsRehash(string? stored) =>
        !TryParse(stored, out var parsed)
        || parsed.MemoryKib < options.MemoryKib
        || parsed.Iterations < options.Iterations
        || parsed.Hash.Length < options.HashBytes;

    private static byte[] Derive(string password, byte[] salt, int memoryKib, int iterations, int parallelism, int length)
    {
        using var argon2 = new Argon2id(Encoding.UTF8.GetBytes(password))
        {
            Salt = salt,
            MemorySize = memoryKib,
            Iterations = iterations,
            DegreeOfParallelism = parallelism,
        };

        return argon2.GetBytes(length);
    }

    private static bool TryParse(string? stored, out ParsedHash parsed)
    {
        parsed = default;

        if (string.IsNullOrEmpty(stored))
        {
            return false;
        }

        // $argon2id$v=19$m=19456,t=2,p=1$salt$hash
        var parts = stored.Split('$');

        if (parts.Length != 6
            || parts[0].Length != 0
            || !string.Equals(parts[1], "argon2id", StringComparison.Ordinal)
            || !string.Equals(parts[2], "v=19", StringComparison.Ordinal))
        {
            return false;
        }

        var work = parts[3].Split(',');

        if (work.Length != 3
            || !TryValue(work[0], "m=", out var memoryKib)
            || !TryValue(work[1], "t=", out var iterations)
            || !TryValue(work[2], "p=", out var parallelism))
        {
            return false;
        }

        if (!TryDecode(parts[4], out var salt) || !TryDecode(parts[5], out var hash)
            || salt.Length == 0 || hash.Length == 0)
        {
            return false;
        }

        parsed = new ParsedHash(memoryKib, iterations, parallelism, salt, hash);

        return true;
    }

    private static bool TryValue(string part, string prefix, out int value)
    {
        value = 0;

        return part.StartsWith(prefix, StringComparison.Ordinal)
            && int.TryParse(part.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out value)
            && value > 0;
    }

    /// <summary>PHC omits base64 padding.</summary>
    private static string Encode(byte[] value) => Convert.ToBase64String(value).TrimEnd('=');

    private static bool TryDecode(string value, out byte[] decoded)
    {
        decoded = [];

        try
        {
            decoded = Convert.FromBase64String(value.PadRight((value.Length + 3) / 4 * 4, '='));

            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private readonly record struct ParsedHash(
        int MemoryKib,
        int Iterations,
        int Parallelism,
        byte[] Salt,
        byte[] Hash);
}
