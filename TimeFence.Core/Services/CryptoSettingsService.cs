using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TimeFence.Core.Models;

namespace TimeFence.Core.Services;

public sealed class CryptoSettingsService
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private static readonly byte[] DpapiEntropy = Encoding.UTF8.GetBytes("TimeFence.Settings.v1");
    private static readonly byte[] LegacyDpapiEntropy = Encoding.UTF8.GetBytes("ActivityBlocker.WinUI.Settings.v1");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _settingsDirectory;
    private readonly string _settingsFilePath;
    private readonly string _keyFilePath;

    public CryptoSettingsService(string? customDirectory = null)
    {
        _settingsDirectory = customDirectory ?? AppDataPaths.DefaultDataDirectory;
        _settingsFilePath = Path.Combine(_settingsDirectory, "settings.enc");
        _keyFilePath = Path.Combine(_settingsDirectory, "settings.key");
    }

    public AppSettings LoadSettings()
    {
        try
        {
            Directory.CreateDirectory(_settingsDirectory);
            if (!File.Exists(_settingsFilePath))
            {
                return new AppSettings();
            }

            var payload = File.ReadAllBytes(_settingsFilePath);
            if (payload.Length < NonceSize + TagSize + 1)
            {
                return new AppSettings();
            }

            var key = LoadOrCreateMasterKey();
            var nonce = payload.AsSpan(0, NonceSize);
            var tag = payload.AsSpan(NonceSize, TagSize);
            var ciphertext = payload.AsSpan(NonceSize + TagSize);
            var plaintext = new byte[ciphertext.Length];

            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, ciphertext, tag, plaintext);

            var json = Encoding.UTF8.GetString(plaintext);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogWarning("CryptoSettings", "Failed loading encrypted settings; falling back to defaults.", ex);
            return new AppSettings();
        }
    }

    public void SaveSettings(AppSettings settings)
    {
        Directory.CreateDirectory(_settingsDirectory);
        var key = LoadOrCreateMasterKey();
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        var plaintext = Encoding.UTF8.GetBytes(json);

        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        var output = new byte[NonceSize + TagSize + ciphertext.Length];
        nonce.CopyTo(output, 0);
        tag.CopyTo(output, NonceSize);
        ciphertext.CopyTo(output, NonceSize + TagSize);

        File.WriteAllBytes(_settingsFilePath, output);
    }

    public static string HashPassword(string plainPassword)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(plainPassword),
            salt,
            iterations: 100_000,
            HashAlgorithmName.SHA256,
            outputLength: 32);

        return $"v2:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }

    public static bool VerifyPassword(string plainPassword, string? storedHash)
    {
        if (string.IsNullOrWhiteSpace(storedHash) || string.IsNullOrEmpty(plainPassword))
        {
            return false;
        }

        if (storedHash.StartsWith("v2:", StringComparison.Ordinal))
        {
            var parts = storedHash.Split(':');
            if (parts.Length != 3) return false;
            try
            {
                var salt = Convert.FromBase64String(parts[1]);
                var expectedHash = Convert.FromBase64String(parts[2]);
                var actualHash = Rfc2898DeriveBytes.Pbkdf2(
                    Encoding.UTF8.GetBytes(plainPassword),
                    salt,
                    iterations: 100_000,
                    HashAlgorithmName.SHA256,
                    outputLength: expectedHash.Length);
                return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
            }
            catch
            {
                return false;
            }
        }

        // Fallback compatibility with raw SHA-256 hex from legacy Python config
        var legacyBytes = SHA256.HashData(Encoding.UTF8.GetBytes(plainPassword));
        var legacyHex = Convert.ToHexString(legacyBytes);
        return string.Equals(legacyHex, storedHash, StringComparison.OrdinalIgnoreCase);
    }

    private byte[] LoadOrCreateMasterKey()
    {
        if (File.Exists(_keyFilePath))
        {
            var stored = File.ReadAllBytes(_keyFilePath);
            if (OperatingSystem.IsWindows())
            {
                var unprotected = TryUnprotectOrMigrateWindowsKey(stored);
                if (unprotected is not null)
                {
                    return unprotected;
                }
            }
            else if (stored.Length == 32)
            {
                return stored;
            }
        }

        var freshKey = RandomNumberGenerator.GetBytes(32);
        var toStore = OperatingSystem.IsWindows()
            ? ProtectWindowsKey(freshKey)
            : freshKey;
        File.WriteAllBytes(_keyFilePath, toStore);
        return freshKey;
    }

    [SupportedOSPlatform("windows")]
    private byte[]? TryUnprotectOrMigrateWindowsKey(byte[] stored)
    {
        try
        {
            return UnprotectWindowsKey(stored, DpapiEntropy);
        }
        catch
        {
            try
            {
                var migratedKey = UnprotectWindowsKey(stored, LegacyDpapiEntropy);
                File.WriteAllBytes(_keyFilePath, ProtectWindowsKey(migratedKey));
                return migratedKey;
            }
            catch (Exception ex)
            {
                AppDiagnosticLogService.LogWarning("CryptoSettings", "Failed unprotecting settings master key; regenerating key.", ex);
                return null;
            }
        }
    }

    [SupportedOSPlatform("windows")]
    private static byte[] ProtectWindowsKey(byte[] rawKey) =>
        ProtectedData.Protect(rawKey, DpapiEntropy, DataProtectionScope.CurrentUser);

    [SupportedOSPlatform("windows")]
    private static byte[] UnprotectWindowsKey(byte[] protectedKey, byte[] entropy) =>
        ProtectedData.Unprotect(protectedKey, entropy, DataProtectionScope.CurrentUser);
}
