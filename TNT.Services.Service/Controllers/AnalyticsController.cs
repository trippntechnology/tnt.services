using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TNT.Services.Service.Data;
using TNT.Services.Service.Models;
using TNT.Services.Service.Models.Entities;

namespace TNT.Services.Service.Controllers;

[Authorize]
public class AnalyticsController : Controller
{
    private readonly ApplicationDbContext _context;

    public AnalyticsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: Analytics
    public IActionResult Index(string? eventType = null, bool showAll = false)
    {
        IQueryable<Analytic> query = _context.Analytics;

        // Apply event type filter if provided
        if (!string.IsNullOrEmpty(eventType))
        {
            query = query.Where(a => a.EventType == eventType);
        }

        if (!showAll)
        {
            query = query.Where(a => !a.IsRead);
        }

        var analytics = query.ToList()
            .OrderByDescending(a => a.Timestamp)
            .ToList();
        var applications = _context.Application.ToDictionary(a => a.ID, a => a.Name);
        var licensees = _context.Licensee.ToDictionary(l => l.ID, l => l.Name);

        var items = analytics.Select(a => CreateAnalyticPlus(a, applications, licensees)).ToList();

        // Get distinct event types for the filter dropdown
        var eventTypes = _context.Analytics
            .Select(a => a.EventType)
            .Distinct()
            .OrderBy(e => e)
            .ToList();

        // Pass event types and selected filter to view
        ViewBag.EventTypes = eventTypes;
        ViewBag.SelectedEventType = eventType;
        ViewBag.ShowAll = showAll;

        return View(items);
    }

    private static AnalyticPlus CreateAnalyticPlus(
        Analytic analytic,
        Dictionary<Guid, string> applications,
        Dictionary<Guid, string> licensees)
    {
        Guid? resolvedAppId = analytic.ApplicationId != Guid.Empty ? analytic.ApplicationId : null;
        var appName = resolvedAppId.HasValue && applications.TryGetValue(resolvedAppId.Value, out var directAppName)
            ? directAppName
            : string.Empty;

        Guid? resolvedLicenseeId = analytic.LicenseeId.HasValue && analytic.LicenseeId.Value != Guid.Empty ? analytic.LicenseeId : null;
        var licenseeName = resolvedLicenseeId.HasValue && licensees.TryGetValue(resolvedLicenseeId.Value, out var directLicenseeName)
            ? directLicenseeName
            : string.Empty;

        if (!string.IsNullOrWhiteSpace(analytic.Metadata) && (!resolvedAppId.HasValue || !resolvedLicenseeId.HasValue))
        {
            try
            {
                var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(analytic.Metadata);
                if (raw != null)
                {
                    var metadata = new Dictionary<string, string>(raw, StringComparer.OrdinalIgnoreCase);

                    if (!resolvedAppId.HasValue &&
                        metadata.TryGetValue("applicationId", out var appIdText) &&
                        Guid.TryParse(appIdText, out var parsedAppId))
                    {
                        resolvedAppId = parsedAppId;
                        if (applications.TryGetValue(parsedAppId, out var resolvedAppName))
                        {
                            appName = resolvedAppName;
                        }
                    }

                    if (!resolvedLicenseeId.HasValue &&
                        (metadata.TryGetValue("licenseeId", out var licIdText) || metadata.TryGetValue("userId", out licIdText)) &&
                        Guid.TryParse(licIdText, out var parsedLicId))
                    {
                        resolvedLicenseeId = parsedLicId;
                        if (licensees.TryGetValue(parsedLicId, out var resolvedLicenseeName))
                        {
                            licenseeName = resolvedLicenseeName;
                        }
                    }
                }
            }
            catch (JsonException)
            {
            }
        }

        var item = new AnalyticPlus(analytic, appName, licenseeName);
        if (resolvedAppId.HasValue) item.ApplicationId = resolvedAppId.Value;
        if (resolvedLicenseeId.HasValue) item.LicenseeId = resolvedLicenseeId.Value;
        return item;
    }

    // GET: Analytics/Details/5
    public IActionResult Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var analytic = _context.Analytics
            .FirstOrDefault(m => m.Id == id);
        if (analytic == null)
        {
            return NotFound();
        }

        if (!analytic.IsRead)
        {
            analytic.IsRead = true;
            _context.SaveChanges();
        }

        var applications = _context.Application.ToDictionary(a => a.ID, a => a.Name);
        var licensees = _context.Licensee.ToDictionary(l => l.ID, l => l.Name);

        return View(CreateAnalyticPlus(analytic, applications, licensees));
    }

    public record SetAnalyticReadRequest(int Id, bool IsRead);

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("api/[controller]/SetReadStatus")]
    public IActionResult SetReadStatus([FromBody] SetAnalyticReadRequest request)
    {
        if (request == null || request.Id <= 0)
        {
            return BadRequest("Valid Id is required.");
        }

        var analytic = _context.Analytics.FirstOrDefault(a => a.Id == request.Id);
        if (analytic == null)
        {
            return NotFound();
        }

        analytic.IsRead = request.IsRead;
        _context.SaveChanges();

        return Ok(new { id = analytic.Id, isRead = analytic.IsRead });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult MarkAllRead(string? eventType = null, bool showAll = false)
    {
        var query = _context.Analytics.Where(a => !a.IsRead);
        if (!string.IsNullOrEmpty(eventType))
        {
            query = query.Where(a => a.EventType == eventType);
        }

        var unread = query.ToList();
        if (unread.Count > 0)
        {
            foreach (var item in unread)
            {
                item.IsRead = true;
            }
            _context.SaveChanges();
        }

        return RedirectToAction(nameof(Index), new { eventType, showAll });
    }
}
