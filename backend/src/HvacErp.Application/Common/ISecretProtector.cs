namespace HvacErp.Application.Common;

/// <summary>
/// Encrypts secrets kept in the database (a company's ERP API key) with a key that lives only in the
/// server's configuration, so a database dump or a Data API read reveals nothing usable. Each value
/// is bound to a <c>purpose</c> (what it is and whose it is): a ciphertext copied to another row or
/// company does not decrypt there.
/// </summary>
public interface ISecretProtector
{
    /// <summary>False when the server has no encryption key: secrets can then not be stored.</summary>
    bool IsConfigured { get; }

    /// <summary>Encrypts <paramref name="plaintext"/> for <paramref name="purpose"/>.</summary>
    /// <exception cref="InvalidOperationException">No encryption key is configured.</exception>
    string Protect(string plaintext, string purpose);

    /// <summary>
    /// Decrypts a value made by <see cref="Protect"/> for the same <paramref name="purpose"/>; null
    /// when it cannot be (no key, another key, another purpose, a tampered value).
    /// </summary>
    string? Unprotect(string protectedValue, string purpose);
}
