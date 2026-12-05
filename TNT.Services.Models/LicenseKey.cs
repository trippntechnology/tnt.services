namespace TNT.Services.Models;

/// <summary>
/// Represents the payload encoded inside an encrypted license key.
/// </summary>
public class LicenseKey
{
  /// <summary>
  /// Gets or sets the application identifier.
  /// </summary>
  public Guid ApplicationId { get; set; }

  /// <summary>
  /// Gets or sets the application secret used to authorize with the service.
  /// </summary>
  public string ApplicationSecret { get; set; } = string.Empty;

  /// <summary>
  /// Gets or sets the licensee identifier.
  /// </summary>
  public Guid LicenseeId { get; set; }

  /// <summary>
  /// Gets or sets the base API URL of the TNT Services instance.
  /// </summary>
  public string ServiceUrl { get; set; } = string.Empty;
}
