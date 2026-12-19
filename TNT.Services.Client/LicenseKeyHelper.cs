using System.Text;
using System.Text.Json;
using TNT.Cryptography;
using TNT.Services.Models;
using TNT.Services.Models.Dto;

namespace TNT.Services.Client;

/// <summary>
/// Helper methods for decrypting <see cref="LicenseKey"/> payloads and querying licensee validity.
/// </summary>
public static class LicenseKeyHelper
{
  /// <summary>
  /// Decrypts an encrypted license key string (with or without header/footer tags) using <see cref="CipherAttributes"/>.
  /// </summary>
  /// <param name="encryptedLicenseKey">The encrypted license key string (tagged or raw Base64).</param>
  /// <param name="cipherAttributes">The application's cipher attributes containing the key and IV.</param>
  /// <returns>The deserialized <see cref="LicenseKey"/>.</returns>
  /// <exception cref="ArgumentNullException">Thrown when <paramref name="cipherAttributes"/> is null.</exception>
  /// <exception cref="ArgumentException">Thrown when <paramref name="encryptedLicenseKey"/>, key, or IV is null or whitespace.</exception>
  /// <exception cref="FormatException">Thrown when <paramref name="encryptedLicenseKey"/>, key, or IV is not valid Base64.</exception>
  /// <exception cref="System.Security.Cryptography.CryptographicException">Thrown when decryption fails due to an invalid key, IV, or corrupted payload.</exception>
  /// <exception cref="JsonException">Thrown when the decrypted payload is not valid JSON.</exception>
  /// <exception cref="InvalidOperationException">Thrown when the decrypted payload cannot be deserialized into a <see cref="LicenseKey"/>.</exception>
  public static LicenseKey Decrypt(string encryptedLicenseKey, CipherAttributes cipherAttributes)
  {
    ArgumentNullException.ThrowIfNull(cipherAttributes);
    return Decrypt(encryptedLicenseKey, cipherAttributes.Key.EncodedValue, cipherAttributes.IV.Value);
  }

  /// <summary>
  /// Decrypts an encrypted license key string (with or without header/footer tags) using the application's cipher key and IV.
  /// </summary>
  /// <param name="encryptedLicenseKey">The encrypted license key string (tagged or raw Base64).</param>
  /// <param name="cipherKey">The application's Base64-encoded cipher key.</param>
  /// <param name="cipherIV">The application's Base64-encoded initialization vector.</param>
  /// <returns>The deserialized <see cref="LicenseKey"/>.</returns>
  /// <exception cref="ArgumentException">Thrown when any required argument is null or whitespace.</exception>
  /// <exception cref="FormatException">Thrown when <paramref name="encryptedLicenseKey"/>, <paramref name="cipherKey"/>, or <paramref name="cipherIV"/> is not valid Base64.</exception>
  /// <exception cref="System.Security.Cryptography.CryptographicException">Thrown when decryption fails due to an invalid key, IV, or corrupted payload.</exception>
  /// <exception cref="JsonException">Thrown when the decrypted payload is not valid JSON.</exception>
  /// <exception cref="InvalidOperationException">Thrown when the decrypted payload cannot be deserialized into a <see cref="LicenseKey"/>.</exception>
  public static LicenseKey Decrypt(string encryptedLicenseKey, string cipherKey, string cipherIV)
  {
    if (string.IsNullOrWhiteSpace(encryptedLicenseKey))
      throw new ArgumentException("Encrypted license key is required.", nameof(encryptedLicenseKey));
    if (string.IsNullOrWhiteSpace(cipherKey))
      throw new ArgumentException("Cipher key is required.", nameof(cipherKey));
    if (string.IsNullOrWhiteSpace(cipherIV))
      throw new ArgumentException("Cipher IV is required.", nameof(cipherIV));

    var base64 = NormalizeEncryptedText(encryptedLicenseKey);
    var encryptedBytes = Convert.FromBase64String(base64);

    var attributes = new CipherAttributes(new CipherKey(cipherKey), new InitializationVector(cipherIV));
    var cipher = new SymmetricCipher(attributes);
    var decryptedBytes = cipher.Decrypt(encryptedBytes);
    var json = Encoding.UTF8.GetString(decryptedBytes);

    return JsonSerializer.Deserialize<LicenseKey>(json)
      ?? throw new InvalidOperationException("Failed to deserialize decrypted license key.");
  }

  /// <summary>
  /// Authorizes with the TNT Services instance specified in <paramref name="licenseKey"/> using <see cref="LicenseKey.ApplicationSecret"/> and retrieves the <see cref="LicenseeInfoDto"/> containing <c>ValidUntil</c>.
  /// </summary>
  /// <param name="licenseKey">The decrypted <see cref="LicenseKey"/>.</param>
  /// <returns>A <see cref="DtoResponse{T}"/> containing the licensee information.</returns>
  public static DtoResponse<LicenseeInfoDto> GetLicenseeInfo(LicenseKey licenseKey)
  {
    ArgumentNullException.ThrowIfNull(licenseKey);
    return GetLicenseeInfo(licenseKey, licenseKey.ApplicationSecret);
  }

  /// <summary>
  /// Authorizes with the TNT Services instance specified in <paramref name="licenseKey"/> and retrieves the <see cref="LicenseeInfoDto"/> containing <c>ValidUntil</c>.
  /// </summary>
  /// <param name="licenseKey">The decrypted <see cref="LicenseKey"/>.</param>
  /// <param name="appSecret">The application secret used to obtain a JWT.</param>
  /// <returns>A <see cref="DtoResponse{T}"/> containing the licensee information.</returns>
  public static DtoResponse<LicenseeInfoDto> GetLicenseeInfo(LicenseKey licenseKey, string appSecret)
  {
    ArgumentNullException.ThrowIfNull(licenseKey);
    if (string.IsNullOrWhiteSpace(appSecret))
      throw new ArgumentException("Application secret is required.", nameof(appSecret));
    if (!Uri.TryCreate(licenseKey.ServiceUrl, UriKind.Absolute, out var baseUri))
      throw new ArgumentException("A valid absolute ServiceUrl is required.", nameof(licenseKey));

    var client = new Client(baseUri);
    var authResponse = client.Authorize(licenseKey.ApplicationId, appSecret);

    if (!authResponse.IsSuccess || authResponse.Data == null)
    {
      return new DtoResponse<LicenseeInfoDto>
      {
        IsSuccess = false,
        ErrorCode = authResponse.ErrorCode == ErrorCode.None ? ErrorCode.Unauthorized : authResponse.ErrorCode,
        Message = string.IsNullOrEmpty(authResponse.Message) ? "Authorization failed." : authResponse.Message
      };
    }

    var authClient = new AuthenticatedClient(baseUri, authResponse.Data);
    return authClient.LicenseeInfo(licenseKey.ApplicationId, licenseKey.LicenseeId);
  }

  /// <summary>
  /// Authorizes with the TNT Services instance specified in <paramref name="licenseKey"/> using <see cref="LicenseKey.ApplicationSecret"/> and registers the single-use license.
  /// </summary>
  /// <param name="licenseKey">The decrypted <see cref="LicenseKey"/>.</param>
  /// <returns>A <see cref="DtoResponse{T}"/> containing the updated licensee information.</returns>
  public static DtoResponse<LicenseeInfoDto> RegisterLicense(LicenseKey licenseKey)
  {
    ArgumentNullException.ThrowIfNull(licenseKey);
    return RegisterLicense(licenseKey, licenseKey.ApplicationSecret);
  }

  /// <summary>
  /// Authorizes with the TNT Services instance specified in <paramref name="licenseKey"/> and registers the single-use license.
  /// </summary>
  /// <param name="licenseKey">The decrypted <see cref="LicenseKey"/>.</param>
  /// <param name="appSecret">The application secret used to obtain a JWT.</param>
  /// <returns>A <see cref="DtoResponse{T}"/> containing the updated licensee information.</returns>
  public static DtoResponse<LicenseeInfoDto> RegisterLicense(LicenseKey licenseKey, string appSecret)
  {
    ArgumentNullException.ThrowIfNull(licenseKey);
    if (string.IsNullOrWhiteSpace(appSecret))
      throw new ArgumentException("Application secret is required.", nameof(appSecret));
    if (!Uri.TryCreate(licenseKey.ServiceUrl, UriKind.Absolute, out var baseUri))
      throw new ArgumentException("A valid absolute ServiceUrl is required.", nameof(licenseKey));

    var client = new Client(baseUri);
    var authResponse = client.Authorize(licenseKey.ApplicationId, appSecret);

    if (!authResponse.IsSuccess || authResponse.Data == null)
    {
      return new DtoResponse<LicenseeInfoDto>
      {
        IsSuccess = false,
        ErrorCode = authResponse.ErrorCode == ErrorCode.None ? ErrorCode.Unauthorized : authResponse.ErrorCode,
        Message = string.IsNullOrEmpty(authResponse.Message) ? "Authorization failed." : authResponse.Message
      };
    }

    var authClient = new AuthenticatedClient(baseUri, authResponse.Data);
    return authClient.RegisterLicense(licenseKey.ApplicationId, licenseKey.LicenseeId);
  }

  private static string NormalizeEncryptedText(string encryptedLicenseKey)
  {
    var lines = encryptedLicenseKey
      .Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries)
      .Select(l => l.Trim())
      .Where(l => !string.IsNullOrEmpty(l))
      .ToList();

    if (lines.Count > 0 && lines[0].StartsWith("---", StringComparison.Ordinal))
    {
      return FormatUtils.RemoveTags(lines);
    }

    return string.Concat(lines);
  }
}
