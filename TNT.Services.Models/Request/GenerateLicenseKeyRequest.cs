namespace TNT.Services.Models.Request;

/// <summary>
/// Request model for generating an encrypted license key for a licensee.
/// </summary>
public class GenerateLicenseKeyRequest
{
  /// <summary>
  /// Gets or sets the licensee identifier.
  /// </summary>
  public Guid LicenseeId { get; set; }

  /// <summary>
  /// Gets or sets the base API URL of the TNT Services instance.
  /// </summary>
  public string? ServiceUrl { get; set; }

  /// <summary>
  /// Gets or sets whether to format the encrypted output with header/footer tags.
  /// </summary>
  public bool FormatWithTags { get; set; }
}
