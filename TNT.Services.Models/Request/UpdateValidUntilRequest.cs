namespace TNT.Services.Models.Request;

/// <summary>
/// Request model for updating a licensee's expiration date.
/// </summary>
public class UpdateValidUntilRequest
{
  /// <summary>
  /// Gets or sets the licensee identifier.
  /// </summary>
  public Guid LicenseeId { get; set; }

  /// <summary>
  /// Gets or sets the new expiration date.
  /// </summary>
  public DateTimeOffset ValidUntil { get; set; }
}
