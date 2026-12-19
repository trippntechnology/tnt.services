using RestSharp;
using TNT.Services.Models;
using TNT.Services.Models.Dto;
using TNT.Services.Models.Request;

namespace TNT.Services.Client;

/// <summary>
/// Client used to access endpoints that need to be authenticated. Authentication can be done using the <see cref="Client"/>
/// </summary>
public class AuthenticatedClient(Uri baseUri, JWT jwt, string? analyticsQueueDirectory = null) : BaseClient(baseUri)
{
    private readonly JWT jwt = jwt;
    private readonly string? _analyticsQueueDirectory = analyticsQueueDirectory;

    /// <summary>
    /// Gets the application info for a specific <paramref name="appId"/>
    /// </summary>
    /// <returns><see cref="DtoResponse{T}"/> containing application information</returns>
    public DtoResponse<ApplicationInfoDto> ApplicationInfo(Guid appId)
    {
        ApplicationRequest appRequest = new ApplicationRequest() { ApplicationID = appId };
        RestRequest request = new RestRequest(Endpoint.ApplicationInfo.uri, Method.Get)
          .AddHeader("Authorization", jwt.ToAuthToken)
          .AddQueryParameter("applicationId", appId.ToString());
        RestResponse response = client.Execute(request);

        try
        {
            return ProcessRestResponse<DtoResponse<ApplicationInfoDto>>(response);
        }
        catch (Exception ex)
        {
            return new DtoResponse<ApplicationInfoDto>(ex);
        }
    }

    /// <summary>
    /// Gets the release info for a specific <paramref name="releaseId"/>
    /// </summary>
    /// <returns><see cref="DtoResponse{T}"/> containing release information</returns>
    public DtoResponse<ReleaseInfoDto> ReleaseInfo(int releaseId)
    {
        ReleaseRequest releaseRequest = new ReleaseRequest() { ReleaseId = releaseId };
        RestRequest request = new RestRequest(Endpoint.ReleaseInfo.uri, Method.Get)
          .AddHeader("Authorization", jwt.ToAuthToken)
          .AddQueryParameter("ReleaseId", releaseId.ToString());
        RestResponse response = client.Execute(request);

        try
        {
            return ProcessRestResponse<DtoResponse<ReleaseInfoDto>>(response);
        }
        catch (Exception ex)
        {
            return new DtoResponse<ReleaseInfoDto>(ex);
        }
    }

    /// <summary>
    /// Gets the licensee info for a specific <paramref name="licenseeId"/> and <paramref name="appId"/>
    /// </summary>
    /// <returns><see cref="DtoResponse{T}"/> containing licensee information</returns>
    public DtoResponse<LicenseeInfoDto> LicenseeInfo(Guid appId, Guid licenseeId)
    {
        RestRequest request = new RestRequest(Endpoint.LicenseeInfo.uri, Method.Get)
          .AddHeader("Authorization", jwt.ToAuthToken)
          .AddQueryParameter("appId", appId.ToString())
          .AddQueryParameter("licenseeId", licenseeId.ToString());
        RestResponse response = client.Execute(request);

        try
        {
            return ProcessRestResponse<DtoResponse<LicenseeInfoDto>>(response);
        }
        catch (Exception ex)
        {
            return new DtoResponse<LicenseeInfoDto>(ex);
        }
    }

    /// <summary>
    /// Registers a single-use license for a specific <paramref name="licenseeId"/> and <paramref name="appId"/>.
    /// </summary>
    /// <returns><see cref="DtoResponse{T}"/> containing licensee information with <c>RegisteredOn</c> populated.</returns>
    public DtoResponse<LicenseeInfoDto> RegisterLicense(Guid appId, Guid licenseeId)
    {
        RegisterLicenseRequest body = new()
        {
            ApplicationId = appId,
            LicenseeId = licenseeId
        };

        RestRequest request = new RestRequest(Endpoint.RegisterLicense.uri, Method.Post)
          .AddHeader("Authorization", jwt.ToAuthToken)
          .AddJsonBody(body);
        RestResponse response = client.Execute(request);

        try
        {
            return ProcessRestResponse<DtoResponse<LicenseeInfoDto>>(response);
        }
        catch (Exception ex)
        {
            return new DtoResponse<LicenseeInfoDto>(ex);
        }
    }

    /// <summary>
    /// Adds an analytics event to the system. When <paramref name="queueOnFailure"/> is <c>true</c>, failed deliveries are persisted locally and flushed on the next successful call.
    /// </summary>
    /// <returns><see cref="DtoResponse{T}"/> containing the ID of the created analytic record</returns>
    public DtoResponse<int> AddAnalytic(AnalyticDto analyticDto, bool queueOnFailure = true)
    {
        ArgumentNullException.ThrowIfNull(analyticDto);

        DtoResponse<int> result;
        try
        {
            RestRequest request = new RestRequest(Endpoint.AddAnalytic.uri, Method.Post)
              .AddHeader("Authorization", jwt.ToAuthToken)
              .AddJsonBody(analyticDto);
            RestResponse response = client.Execute(request);
            result = ProcessRestResponse<DtoResponse<int>>(response);
        }
        catch (Exception ex)
        {
            result = new DtoResponse<int>(ex);
        }

        if (result.IsSuccess)
        {
            FlushQueuedAnalytics(analyticDto.ApplicationId);
        }
        else if (queueOnFailure)
        {
            GetQueue(analyticDto.ApplicationId).Enqueue(analyticDto);
        }

        return result;
    }

    /// <summary>
    /// Adds a batch of analytics events to the system in a single request.
    /// </summary>
    /// <returns><see cref="DtoResponse{T}"/> containing the number of created analytic records.</returns>
    public DtoResponse<int> AddAnalytics(List<AnalyticDto> analyticDtos)
    {
        ArgumentNullException.ThrowIfNull(analyticDtos);
        if (analyticDtos.Count == 0) return new DtoResponse<int>(0);

        try
        {
            RestRequest request = new RestRequest(Endpoint.AddAnalytics.uri, Method.Post)
              .AddHeader("Authorization", jwt.ToAuthToken)
              .AddJsonBody(analyticDtos);
            RestResponse response = client.Execute(request);
            return ProcessRestResponse<DtoResponse<int>>(response);
        }
        catch (Exception ex)
        {
            return new DtoResponse<int>(ex);
        }
    }

    /// <summary>
    /// Flushes any locally queued analytics events for <paramref name="applicationId"/> to the service in batches.
    /// </summary>
    /// <returns><see cref="DtoResponse{T}"/> containing the number of events successfully flushed.</returns>
    public DtoResponse<int> FlushQueuedAnalytics(Guid applicationId)
    {
        var queue = GetQueue(applicationId);
        lock (queue.SyncRoot)
        {
            var queued = queue.PeekAll();
            if (queued.Count == 0)
            {
                return new DtoResponse<int>(0);
            }

            const int batchSize = 100;
            var flushedCount = 0;

            for (int i = 0; i < queued.Count; i += batchSize)
            {
                var chunk = queued.Skip(i).Take(batchSize).ToList();
                var response = AddAnalytics(chunk.Select(x => x.Dto).ToList());
                if (!response.IsSuccess)
                {
                    return new DtoResponse<int>
                    {
                        IsSuccess = false,
                        Data = flushedCount,
                        Message = response.Message
                    };
                }

                queue.RemoveFiles(chunk.Select(x => x.FilePath));
                flushedCount += chunk.Count;
            }

            return new DtoResponse<int>(flushedCount);
        }
    }

    private AnalyticQueue GetQueue(Guid applicationId) => new(applicationId, _analyticsQueueDirectory);
}
