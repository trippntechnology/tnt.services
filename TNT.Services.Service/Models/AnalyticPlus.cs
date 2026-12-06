using System.ComponentModel.DataAnnotations;
using TNT.Services.Service.Models.Entities;

namespace TNT.Services.Service.Models;

/// <summary>
/// View model extending <see cref="Analytic"/> with resolved application and licensee names.
/// </summary>
public class AnalyticPlus : Analytic
{
  /// <summary>
  /// Gets or sets the resolved application name from metadata.
  /// </summary>
  [Display(Name = "Application")]
  public string ApplicationName { get; set; } = string.Empty;

  /// <summary>
  /// Gets or sets the resolved licensee name from metadata.
  /// </summary>
  [Display(Name = "Licensee")]
  public string LicenseeName { get; set; } = string.Empty;

  public AnalyticPlus(Analytic analytic, string applicationName, string licenseeName)
  {
    Id = analytic.Id;
    Timestamp = analytic.Timestamp;
    ApplicationId = analytic.ApplicationId;
    LicenseeId = analytic.LicenseeId;
    EventType = analytic.EventType;
    Metadata = analytic.Metadata;
    IsRead = analytic.IsRead;
    ApplicationName = applicationName;
    LicenseeName = licenseeName;
  }
}
