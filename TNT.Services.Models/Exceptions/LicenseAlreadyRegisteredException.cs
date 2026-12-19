namespace TNT.Services.Models.Exceptions;

/// <summary>
/// Exception thrown when attempting to register a license that has already been registered.
/// </summary>
public class LicenseAlreadyRegisteredException : Exception
{
  private const string DEFAULT_MESSAGE = "License has already been registered.";

  /// <summary>
  /// Initializes a new instance of <see cref="LicenseAlreadyRegisteredException"/>.
  /// </summary>
  public LicenseAlreadyRegisteredException(string message = DEFAULT_MESSAGE) : base(message) { }
}
