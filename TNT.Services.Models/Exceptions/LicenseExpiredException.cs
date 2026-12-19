namespace TNT.Services.Models.Exceptions;

/// <summary>
/// Exception thrown when attempting to register an expired license.
/// </summary>
public class LicenseExpiredException : Exception
{
  private const string DEFAULT_MESSAGE = "License has expired.";

  /// <summary>
  /// Initializes a new instance of <see cref="LicenseExpiredException"/>.
  /// </summary>
  public LicenseExpiredException(string message = DEFAULT_MESSAGE) : base(message) { }
}
