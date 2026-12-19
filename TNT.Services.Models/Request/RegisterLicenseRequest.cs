namespace TNT.Services.Models.Request;

/// <summary>
/// Request payload for registering a single-use license.
/// </summary>
public class RegisterLicenseRequest
{
  /// <summary>
  /// Gets or sets the application identifier.
  /// </summary>
  public Guid ApplicationId { get; set; }

  /// <summary>
  /// Gets or sets the licensee identifier.
  /// </summary>
  public Guid LicenseeId { get; set; }
}
