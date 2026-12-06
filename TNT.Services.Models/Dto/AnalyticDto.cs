namespace TNT.Services.Models.Dto;

/// <summary>
/// Data transfer object for submitting analytics events to the system.
/// </summary>
/// <remarks>
/// This DTO is used by clients to send analytics data to the server.
/// The <see cref="Timestamp"/> is automatically set to UTC now when the DTO is created.
/// </remarks>
public class AnalyticDto
{
    /// <summary>
    /// Gets or sets the timestamp when the event occurred in UTC.
    /// </summary>
    /// <remarks>
    /// This property is automatically set to <see cref="DateTimeOffset.UtcNow"/> when the DTO is instantiated.
    /// </remarks>
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Gets or sets the application identifier associated with the event.
    /// </summary>
    public Guid ApplicationId { get; set; }

    /// <summary>
    /// Gets or sets the optional licensee identifier associated with the event.
    /// </summary>
    public Guid? LicenseeId { get; set; }

    /// <summary>
    /// Gets or sets the type or category of the event.
    /// </summary>
    /// <remarks>
    /// Common values might include "ApplicationStart", "FeatureUsed", "Error", etc.
    /// </remarks>
    public string EventType { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets additional event metadata stored as key-value pairs.
    /// </summary>
    /// <remarks>
    /// This dictionary allows clients to attach arbitrary contextual information to the event.
    /// Values are stored as strings; clients should serialize complex objects to JSON strings if needed.
    /// </remarks>
    public Dictionary<string, string> Metadata { get; set; } = new();

    /// <summary>
    /// Parameterless constructor required for JSON deserialization.
    /// </summary>
    public AnalyticDto() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="AnalyticDto"/> class.
    /// </summary>
    /// <param name="eventType">The type or category of the event.</param>
    public AnalyticDto(string eventType)
    {
        EventType = eventType;
        Timestamp = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AnalyticDto"/> class with application and licensee identifiers.
    /// </summary>
    /// <param name="eventType">The type or category of the event.</param>
    /// <param name="applicationId">The application identifier.</param>
    /// <param name="licenseeId">The optional licensee identifier.</param>
    public AnalyticDto(string eventType, Guid applicationId, Guid? licenseeId = null)
        : this(eventType)
    {
        ApplicationId = applicationId;
        LicenseeId = licenseeId;
    }
}
