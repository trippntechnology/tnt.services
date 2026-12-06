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
    public IActionResult Index(string? eventType = null, Guid? licenseeId = null, bool showAll = false, int? selectedId = null)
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

        var applications = _context.Application.ToDictionary(a => a.ID, a => a.Name);
        var licensees = _context.Licensee.ToDictionary(l => l.ID, l => l.Name);

        List<AnalyticPlus> items;
        if (licenseeId.HasValue)
        {
            var candidates = query
                .Where(a => a.LicenseeId == licenseeId.Value || ((!a.LicenseeId.HasValue || a.LicenseeId == Guid.Empty) && a.Metadata != null))
                .OrderByDescending(a => a.Id)
                .ToList();

            items = candidates
                .Select(a => CreateAnalyticPlus(a, applications, licensees))
                .Where(i => i.LicenseeId == licenseeId.Value)
                .Take(500)
                .OrderByDescending(i => i.Timestamp)
                .ToList();
        }
        else
        {
            var analytics = query
                .OrderByDescending(a => a.Id)
                .Take(500)
                .ToList()
                .OrderByDescending(a => a.Timestamp)
                .ToList();

            items = analytics.Select(a => CreateAnalyticPlus(a, applications, licensees)).ToList();
        }

        AnalyticPlus? selectedAnalytic = null;
        if (selectedId.HasValue)
        {
            var selected = _context.Analytics.FirstOrDefault(m => m.Id == selectedId.Value);
            if (selected != null)
            {
                if (!selected.IsRead)
                {
                    selected.IsRead = true;
                    _context.SaveChanges();
                    var listItem = items.FirstOrDefault(i => i.Id == selected.Id);
                    if (listItem != null)
                    {
                        listItem.IsRead = true;
                    }
                }

                selectedAnalytic = BuildAnalyticPlus(selected);
            }
        }

        // Get distinct event types for the filter dropdown
        var eventTypes = _context.Analytics
            .Select(a => a.EventType)
            .Distinct()
            .OrderBy(e => e)
            .ToList();

        // Pass event types, licensees, and selected filters to view
        ViewBag.EventTypes = eventTypes;
        ViewBag.SelectedEventType = eventType;
        ViewBag.Licensees = licensees.OrderBy(kv => kv.Value).ToList();
        ViewBag.SelectedLicenseeId = licenseeId;
        ViewBag.ShowAll = showAll;
        ViewBag.SelectedId = selectedId;
        ViewBag.SelectedAnalytic = selectedAnalytic;

        return View(items);
    }

    private static (Guid? ApplicationId, Guid? LicenseeId) ResolveIds(Analytic analytic)
    {
        Guid? resolvedAppId = analytic.ApplicationId != Guid.Empty ? analytic.ApplicationId : null;
        Guid? resolvedLicenseeId = analytic.LicenseeId.HasValue && analytic.LicenseeId.Value != Guid.Empty ? analytic.LicenseeId : null;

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
                    }

                    if (!resolvedLicenseeId.HasValue &&
                        (metadata.TryGetValue("licenseeId", out var licIdText) || metadata.TryGetValue("userId", out licIdText)) &&
                        Guid.TryParse(licIdText, out var parsedLicId))
                    {
                        resolvedLicenseeId = parsedLicId;
                    }
                }
            }
            catch (JsonException)
            {
            }
        }

        return (resolvedAppId, resolvedLicenseeId);
    }

    private static AnalyticPlus CreateAnalyticPlus(
        Analytic analytic,
        Dictionary<Guid, string> applications,
        Dictionary<Guid, string> licensees)
    {
        var (resolvedAppId, resolvedLicenseeId) = ResolveIds(analytic);

        var appName = resolvedAppId.HasValue && applications.TryGetValue(resolvedAppId.Value, out var resolvedAppName)
            ? resolvedAppName
            : string.Empty;

        var licenseeName = resolvedLicenseeId.HasValue && licensees.TryGetValue(resolvedLicenseeId.Value, out var resolvedLicenseeName)
            ? resolvedLicenseeName
            : string.Empty;

        var item = new AnalyticPlus(analytic, appName, licenseeName);
        if (resolvedAppId.HasValue) item.ApplicationId = resolvedAppId.Value;
        if (resolvedLicenseeId.HasValue) item.LicenseeId = resolvedLicenseeId.Value;
        return item;
    }

    private AnalyticPlus BuildAnalyticPlus(Analytic analytic)
    {
        var (resolvedAppId, resolvedLicenseeId) = ResolveIds(analytic);
        var appName = resolvedAppId.HasValue
            ? _context.Application.Where(a => a.ID == resolvedAppId.Value).Select(a => a.Name).FirstOrDefault() ?? string.Empty
            : string.Empty;
        var licenseeName = resolvedLicenseeId.HasValue
            ? _context.Licensee.Where(l => l.ID == resolvedLicenseeId.Value).Select(l => l.Name).FirstOrDefault() ?? string.Empty
            : string.Empty;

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

        return RedirectToAction(nameof(Index), new { selectedId = id });
    }

    // GET: Analytics/DetailsPartial/5
    [HttpGet]
    public IActionResult DetailsPartial(int id)
    {
        var analytic = _context.Analytics.FirstOrDefault(m => m.Id == id);
        if (analytic == null)
        {
            return NotFound();
        }

        if (!analytic.IsRead)
        {
            analytic.IsRead = true;
            _context.SaveChanges();
        }

        return PartialView("_AnalyticDetails", BuildAnalyticPlus(analytic));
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
    public IActionResult MarkAllRead(string? eventType = null, Guid? licenseeId = null, bool showAll = false)
    {
        var query = _context.Analytics.Where(a => !a.IsRead);
        if (!string.IsNullOrEmpty(eventType))
        {
            query = query.Where(a => a.EventType == eventType);
        }

        var unread = query.ToList();
        if (licenseeId.HasValue)
        {
            unread = unread.Where(a => ResolveIds(a).LicenseeId == licenseeId.Value).ToList();
        }

        if (unread.Count > 0)
        {
            foreach (var item in unread)
            {
                item.IsRead = true;
            }
            _context.SaveChanges();
        }

        return RedirectToAction(nameof(Index), new { eventType, licenseeId, showAll });
    }
}
