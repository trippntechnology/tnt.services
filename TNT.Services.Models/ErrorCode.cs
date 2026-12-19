using System.Text.Json.Serialization;

namespace TNT.Services.Models;

/// <summary>
/// Stable error codes returned in <see cref="DtoResponse{T}"/> so clients can branch without parsing <see cref="DtoResponse{T}.Message"/>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ErrorCode
{
  /// <summary>No error (success).</summary>
  None = 0,

  /// <summary>An unexpected or uncategorized error occurred.</summary>
  UnknownError,

  /// <summary>The request was null or contained invalid parameters.</summary>
  InvalidRequest,

  /// <summary>Authorization failed or credentials were rejected.</summary>
  Unauthorized,

  /// <summary>The specified application could not be found.</summary>
  ApplicationNotFound,

  /// <summary>The specified release could not be found.</summary>
  ReleaseNotFound,

  /// <summary>The specified licensee could not be found.</summary>
  LicenseeNotFound,

  /// <summary>The license has expired.</summary>
  LicenseExpired,

  /// <summary>The license has already been registered.</summary>
  LicenseAlreadyRegistered
}
