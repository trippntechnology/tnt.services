using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TNT.Services.Models;
using TNT.Services.Models.Dto;
using TNT.Services.Models.Exceptions;
using TNT.Services.Models.Request;
using TNT.Services.Service.Data;
using TNT.Services.Service.Models.Entities;

namespace TNT.Services.Service.Controllers;

/// <summary>
/// API controller for version 2 endpoints providing application, release, licensee, and analytics information.
/// </summary>
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]/[action]")]
[ApiController]
public class V2Controller(ApplicationDbContext dbContext) : BaseController
{
    private readonly ApplicationDbContext _dbContext = dbContext;

    /// <summary>
    /// Tests the API connection and authentication.
    /// </summary>
    [HttpGet]
    public DtoResponse<string> Test()
    {
        return new DtoResponse<string>("Congratulations! You have successfully connected.");
    }

    /// <summary>
    /// Retrieves application and release information.
    /// </summary>
    [HttpGet]
    public DtoResponse<ApplicationInfoDto> ApplicationInfo([FromQuery] Guid applicationId)
    {
        try
        {
            var application = _dbContext.Application.Where(a => a.ID == applicationId).FirstOrDefault();
            if (application == null) throw new ApplicationNotFoundException(applicationId);

            var release = _dbContext.Release.Where(r => r.ApplicationID == application.ID).OrderByDescending(r => r.Date).FirstOrDefault();
            if (release == null) throw new ReleaseNotFoundException(application.ID);

            ApplicationInfoDto dto = new ApplicationInfoDto()
            {
                ApplicationId = application.ID,
                Name = application.Name,
                ReleaseID = release.ID,
                ReleaseDate = release.Date,
                ReleaseVersion = release.Version
            };

            return new DtoResponse<ApplicationInfoDto>(dto);
        }
        catch (Exception ex)
        {
            return new DtoResponse<ApplicationInfoDto>(ex);
        }
    }

    /// <summary>
    /// Retrieves release information with package encoded as Base64.
    /// </summary>
    [HttpGet]
    public DtoResponse<ReleaseInfoDto> ReleaseInfo([FromQuery] int releaseId)
    {
        try
        {
            var release = _dbContext.Release.Where(r => r.ID == releaseId).FirstOrDefault() ??
            throw new ReleaseNotFoundException(releaseId, "Release ID, {0}, could not be found");

            ReleaseInfoDto dto = new ReleaseInfoDto()
            {
                Id = release.ID,
                FileName = release.FileName,
                Package = Convert.ToBase64String(release.Package),
                ReleaseDate = release.Date
            };

            return new DtoResponse<ReleaseInfoDto>(dto);
        }
        catch (Exception ex)
        {
            return new DtoResponse<ReleaseInfoDto>(ex);
        }
    }

    /// <summary>
    /// Retrieves licensee information.
    /// </summary>
    [HttpGet]
    public DtoResponse<LicenseeInfoDto> LicenseeInfo([FromQuery] Guid licenseeId, [FromQuery] Guid appId)
    {
        try
        {
            var licensee = _dbContext.Licensee.Where(l => l.ID == licenseeId && l.ApplicationId == appId).FirstOrDefault() ??
              throw new LicenseeNotFoundException();

            LicenseeInfoDto dto = new LicenseeInfoDto()
            {
                ID = licensee.ID,
                Name = licensee.Name,
                ApplicationId = licensee.ApplicationId,
                ValidUntil = licensee.ValidUntil,
                RegisteredOn = licensee.RegisteredOn,
            };

            return new DtoResponse<LicenseeInfoDto>(dto);
        }
        catch (Exception ex)
        {
            return new DtoResponse<LicenseeInfoDto>(ex);
        }
    }

    /// <summary>
    /// Registers a single-use license. Once registered, subsequent calls fail until an administrator resets it.
    /// </summary>
    [HttpPost]
    public DtoResponse<LicenseeInfoDto> RegisterLicense([FromBody] RegisterLicenseRequest request)
    {
        try
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (request.ApplicationId == Guid.Empty) throw new ArgumentException("ApplicationId is required.", nameof(request));
            if (request.LicenseeId == Guid.Empty) throw new ArgumentException("LicenseeId is required.", nameof(request));

            EnsureApplicationClaimMatches(request.ApplicationId);

            var licensee = _dbContext.Licensee.FirstOrDefault(l => l.ID == request.LicenseeId && l.ApplicationId == request.ApplicationId) ??
              throw new LicenseeNotFoundException();

            if (licensee.RegisteredOn.HasValue)
            {
                throw new LicenseAlreadyRegisteredException();
            }

            var validThrough = new DateTimeOffset(licensee.ValidUntil.UtcDateTime.Date.AddDays(1).AddTicks(-1), TimeSpan.Zero);
            if (DateTimeOffset.UtcNow > validThrough)
            {
                throw new LicenseExpiredException();
            }

            var registeredOn = DateTimeOffset.UtcNow;
            var rowsAffected = _dbContext.Licensee
                .Where(l => l.ID == request.LicenseeId && l.ApplicationId == request.ApplicationId && l.RegisteredOn == null)
                .ExecuteUpdate(setters => setters.SetProperty(l => l.RegisteredOn, registeredOn));

            if (rowsAffected == 0)
            {
                var current = _dbContext.Licensee.AsNoTracking()
                    .FirstOrDefault(l => l.ID == request.LicenseeId && l.ApplicationId == request.ApplicationId);
                if (current == null)
                {
                    throw new LicenseeNotFoundException();
                }

                throw new LicenseAlreadyRegisteredException();
            }

            LicenseeInfoDto dto = new LicenseeInfoDto()
            {
                ID = licensee.ID,
                Name = licensee.Name,
                ApplicationId = licensee.ApplicationId,
                ValidUntil = licensee.ValidUntil,
                RegisteredOn = registeredOn,
            };

            return new DtoResponse<LicenseeInfoDto>(dto);
        }
        catch (Exception ex)
        {
            return new DtoResponse<LicenseeInfoDto>(ex);
        }
    }

    private void EnsureApplicationClaimMatches(Guid applicationId)
    {
        var idClaim = User?.FindFirst("Id")?.Value;
        if (!Guid.TryParse(idClaim, out var claimAppId) || claimAppId != applicationId)
        {
            throw new UnauthorizedAccessException("Token is not authorized for this application.");
        }
    }

    /// <summary>
    /// Adds a new analytics event.
    /// </summary>
    [HttpPost]
    public DtoResponse<int> AddAnalytic([FromBody] AnalyticDto dto)
    {
        try
        {
            if (dto == null) throw new ArgumentNullException(nameof(dto));

            var analytic = MapToAnalytic(dto);

            _dbContext.Analytics.Add(analytic);
            _dbContext.SaveChanges();

            return new DtoResponse<int>(analytic.Id);
        }
        catch (Exception ex)
        {
            return new DtoResponse<int>(ex);
        }
    }

    /// <summary>
    /// Adds a batch of analytics events.
    /// </summary>
    [HttpPost]
    public DtoResponse<int> AddAnalytics([FromBody] List<AnalyticDto> dtos)
    {
        try
        {
            if (dtos == null) throw new ArgumentNullException(nameof(dtos));
            if (dtos.Count == 0) return new DtoResponse<int>(0);
            if (dtos.Count > 500) throw new ArgumentException("Batch size cannot exceed 500 events.", nameof(dtos));
            if (dtos.Any(d => d == null)) throw new ArgumentException("Batch cannot contain null events.", nameof(dtos));

            var analytics = dtos.Select(MapToAnalytic).ToList();

            _dbContext.Analytics.AddRange(analytics);
            _dbContext.SaveChanges();

            return new DtoResponse<int>(analytics.Count);
        }
        catch (Exception ex)
        {
            return new DtoResponse<int>(ex);
        }
    }

    private static Analytic MapToAnalytic(AnalyticDto dto) => new()
    {
        Timestamp = dto.Timestamp,
        ApplicationId = dto.ApplicationId,
        LicenseeId = dto.LicenseeId,
        EventType = dto.EventType ?? string.Empty,
        Metadata = System.Text.Json.JsonSerializer.Serialize(dto.Metadata ?? new Dictionary<string, string>())
    };
}