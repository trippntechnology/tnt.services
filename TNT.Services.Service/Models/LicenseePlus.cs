using System.ComponentModel.DataAnnotations;
using TNT.Services.Service.Models.Entities;

namespace TNT.Services.Service.Models;

public class LicenseePlus : Licensee
{
  [Display(Name = "Application Name")]
  public string ApplicationName { get; set; } = String.Empty;

  [Display(Name = "Application Secret")]
  public string ApplicationSecret { get; set; } = String.Empty;

  public LicenseePlus(Licensee licensee, string applictionName, string applicationSecret = "") : base(licensee)
  {
    ApplicationName = applictionName;
    ApplicationSecret = applicationSecret;
  }
}
