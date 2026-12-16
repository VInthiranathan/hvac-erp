using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using HvacErp.Application.Common;

namespace HvacErp.Infrastructure.Security;

/// <summary>The server's key for secrets stored in the database (<c>Secrets</c> section).</summary>
public sealed class SecretsOptions
{
    /// <summary>Configuration section name.</summary>
    public const string Section = "Secrets";

    /// <summary>The shortest key accepted.</summary>
    public const int MinimumKeyLength = 32;

    /// <summary>
    /// A random string of at least <see cref="MinimumKeyLength"/> characters (e.g. <c>openssl rand
    /// -base64 32</c>), set as the <c>Secrets__EncryptionKey</c> environment variable. Unset: no secret
    /// can be stored. Changed: the stored secrets can no longer be read and must be entered again.
    /// </summary>
    public string? EncryptionKey { get; set; }
}

/// <summary>
/// <see cref="ISecretProtector"/> with AES-256-GCM. The 256-bit key is derived from
/// <see cref="SecretsOptions.EncryptionKey"/> with HKDF-SHA256; each value gets a fresh 96-bit nonce,
/// and its purpose is authenticated as associated data, so a value only decrypts for the purpose
/// (and company) it was made for, and any change to it is detected.
/// Stored as <c>v1:</c> + base64(nonce ‖ tag ‖ ciphertext).
/// </summary>
public sealed class AesGcmSecretProtector : ISecretProtector
{
    private const string Prefix = "v1:";
    private const int NonceSize = 12, TagSize = 16;

    private readonly byte[]? _key;

    public AesGcmSecretProtector(IOptions<SecretsOptions> options)
    {
        var configured = options.Value.EncryptionKey?.Trim();
        if (!string.IsNullOrEmpty(configured))
        {
            if (configured.Length < SecretsOptions.MinimumKeyLength)
            {
                throw new InvalidOperationException(
                    $"Secrets:EncryptionKey must be at least {SecretsOptions.MinimumKeyLength} characters.");
            }

            _key = HKDF.DeriveKey(
                HashAlgorithmName.SHA256,
                Encoding.UTF8.GetBytes(configured),
                outputLength: 32,
                salt: "hvac-erp/secrets"u8.ToArray(),
                info: "aes-256-gcm/v1"u8.ToArray());
        }
    }

    /// <inheritdoc />
    public bool IsConfigured => _key is not null;

    /// <inheritdoc />
    public string Protect(string plaintext, string purpose)
    {
        if (_key is null)
        {
            throw new InvalidOperationException("No encryption key is configured (Secrets:EncryptionKey).");
        }

        var plain = Encoding.UTF8.GetBytes(plaintext);
        var output = new byte[NonceSize + TagSize + plain.Length];
        var nonce = output.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, output.AsSpan(NonceSize + TagSize), output.AsSpan(NonceSize, TagSize), Encoding.UTF8.GetBytes(purpose));
        return Prefix + Convert.ToBase64String(output);
    }

    /// <inheritdoc />
    public string? Unprotect(string protectedValue, string purpose)
    {
        if (_key is null || !protectedValue.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            var input = Convert.FromBase64String(protectedValue[Prefix.Length..]);
            if (input.Length < NonceSize + TagSize)
            {
                return null;
            }

            var plain = new byte[input.Length - NonceSize - TagSize];
            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(
                input.AsSpan(0, NonceSize), input.AsSpan(NonceSize + TagSize), input.AsSpan(NonceSize, TagSize), plain,
                Encoding.UTF8.GetBytes(purpose));
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return null;
        }
    }
}
