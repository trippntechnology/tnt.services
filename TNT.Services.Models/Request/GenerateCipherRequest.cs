namespace TNT.Services.Models.Request;

/// <summary>
/// Request model for generating cipher key and IV based on a secret
/// </summary>
public class GenerateCipherRequest
{
    /// <summary>
    /// Secret value to use for generating the cipher key
    /// </summary>
    public string? Secret { get; set; }
}
