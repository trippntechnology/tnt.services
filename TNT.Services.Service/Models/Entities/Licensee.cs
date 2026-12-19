using System.ComponentModel.DataAnnotations;

namespace TNT.Services.Service.Models.Entities;

public class Licensee
{
  public Guid ID { get; set; } = Guid.NewGuid();
  public string Name { get; set; } = string.Empty;
  public Guid ApplicationId { get; set; }

  [Display(Name = "Valid Until")]
  public DateTimeOffset ValidUntil { get; set; }

  public string FormattedExpirationDate { get { return ValidUntil.ToString("MM/dd/yyyy"); } }

  /// <summary>
  /// Gets or sets the date and time when this license was registered.
  /// </summary>
  [Display(Name = "Registered On")]
  public DateTimeOffset? RegisteredOn { get; set; }

  public string FormattedRegistrationDate => RegisteredOn?.ToString("MM/dd/yyyy") ?? "Unregistered";

  public bool IsRegistered => RegisteredOn.HasValue;

  /// <summary>
  /// Gets or sets the encrypted license key generated for this licensee.
  /// </summary>
  [Display(Name = "License Key")]
  public string? LicenseKey { get; set; }

  public Licensee() { }

  public Licensee(Licensee licensee)
  {
    ID = licensee.ID;
    Name = licensee.Name;
    ApplicationId = licensee.ApplicationId;
    ValidUntil = licensee.ValidUntil;
    RegisteredOn = licensee.RegisteredOn;
    LicenseKey = licensee.LicenseKey;
  }
}
