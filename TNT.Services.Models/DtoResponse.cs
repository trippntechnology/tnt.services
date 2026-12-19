using TNT.Services.Models.Exceptions;

namespace TNT.Services.Models;

/// <summary>
/// Response with Dto
/// </summary>
/// <typeparam name="T">Dto type</typeparam>
public class DtoResponse<T>
{
  /// <summary>
  /// Dto object
  /// </summary>
  public T? Data { get; set; }

  /// <summary>
  /// Indicates the result of responding to a request
  /// </summary>
  public bool IsSuccess { get; set; } = false;

  /// <summary>
  /// Message that can provide my details about the response
  /// </summary>
  public string Message { get; set; } = string.Empty;

  /// <summary>
  /// Error code describing the failure, or <see cref="ErrorCode.None"/> on success.
  /// </summary>
  public ErrorCode ErrorCode { get; set; } = ErrorCode.None;

  /// <summary>
  /// Parameter constructor needed for deserialization
  /// </summary>
  public DtoResponse() { }

  /// <summary>
  /// Initialization constructor for a success response with data
  /// </summary>
  public DtoResponse(T Data)
  {
    this.IsSuccess = true;
    this.Data = Data;
  }

  /// <summary>
  /// Constructor used when result is failure
  /// </summary>
  /// <param name="ex"></param>
  public DtoResponse(Exception ex) : this(ex, MapExceptionToErrorCode(ex))
  {
  }

  /// <summary>
  /// Constructor used when result is failure with an explicit <see cref="ErrorCode"/>.
  /// </summary>
  public DtoResponse(Exception ex, ErrorCode errorCode)
  {
    this.IsSuccess = false;
    this.ErrorCode = errorCode;
    this.Message = $"{ex.GetType().Name}: {ex.Message}";
  }

  private static ErrorCode MapExceptionToErrorCode(Exception ex) => ex switch
  {
    ApplicationNotFoundException => ErrorCode.ApplicationNotFound,
    ReleaseNotFoundException => ErrorCode.ReleaseNotFound,
    LicenseeNotFoundException => ErrorCode.LicenseeNotFound,
    LicenseExpiredException => ErrorCode.LicenseExpired,
    LicenseAlreadyRegisteredException => ErrorCode.LicenseAlreadyRegistered,
    ArgumentException => ErrorCode.InvalidRequest,
    UnauthorizedAccessException => ErrorCode.Unauthorized,
    _ => ErrorCode.UnknownError
  };
}
