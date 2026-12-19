using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TNT.Cryptography;
using TNT.Services.Models;
using TNT.Services.Models.Request;
using TNT.Services.Service.Data;
using TNT.Services.Service.Models;
using TNT.Services.Service.Models.Entities;

namespace TNT.Services.Service.Controllers;

[Authorize]
public class LicenseesController : Controller
{
  private readonly ApplicationDbContext _context;
  private readonly ILogger<LicenseesController> _logger;

  public LicenseesController(ApplicationDbContext context, ILogger<LicenseesController> logger)
  {
    _context = context;
    _logger = logger;
  }

  private List<LicenseePlus> GetLicenseePlus(List<Licensee> licensees, List<Models.Entities.Application> applications)
  {
    return (from l in licensees
            join a in applications on l.ApplicationId equals a.ID
            select new LicenseePlus(l, a.Name))
            .OrderBy(l => l.ValidUntil)
            .ToList();
  }

  // GET: Licensees
  public IActionResult Index()
  {
    var applications = _context.Application.ToList();
    var licensees = _context.Licensee.ToList();
    return View(GetLicenseePlus(licensees, applications));
  }

  // GET: Licensees/Details/5
  public async Task<IActionResult> Details(Guid? id)
  {
    if (id == null)
    {
      return NotFound();
    }

    var licensee = await _context.Licensee
        .FirstOrDefaultAsync(m => m.ID == id);
    if (licensee == null)
    {
      return NotFound();
    }

    var application = await _context.Application.FindAsync(licensee.ApplicationId);
    var licenseePlus = new LicenseePlus(licensee, application?.Name ?? "", application?.Secret ?? "");

    return View(licenseePlus);
  }

  // GET: Licensees/Create
  public IActionResult Create()
  {
    List<Application> applications = _context.Application.OrderBy(a => a.Name).ToList();
    ViewBag.Applications = new SelectList(applications, "ID", "Name");
    return View();
  }

  // POST: Licensees/Create
  // To protect from overposting attacks, enable the specific properties you want to bind to.
  // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
  [HttpPost]
  [ValidateAntiForgeryToken]
  public async Task<IActionResult> Create([Bind("ID,Name,ApplicationId,ValidUntil")] Licensee licensee)
  {
    if (ModelState.IsValid)
    {
      _context.Add(licensee);
      await _context.SaveChangesAsync();
      return RedirectToAction(nameof(Index));
    }
    return View(licensee);
  }

  // GET: Licensees/Edit/5
  public IActionResult Edit(Guid? id)
  {
    if (id == null)
    {
      return NotFound();
    }

    return RedirectToAction(nameof(Details), new { id });
  }

  // GET: Licensees/Delete/5
  public async Task<IActionResult> Delete(Guid? id)
  {
    if (id == null)
    {
      return NotFound();
    }

    var licensee = await _context.Licensee
        .FirstOrDefaultAsync(m => m.ID == id);
    if (licensee == null)
    {
      return NotFound();
    }

    return View(licensee);
  }

  // POST: Licensees/Delete/5
  [HttpPost, ActionName("Delete")]
  [ValidateAntiForgeryToken]
  public async Task<IActionResult> DeleteConfirmed(Guid id)
  {
    var licensee = await _context.Licensee.FindAsync(id);
    if (licensee != null)
    {
      _context.Licensee.Remove(licensee);
    }

    await _context.SaveChangesAsync();
    return RedirectToAction(nameof(Index));
  }

  [HttpPost]
  [ValidateAntiForgeryToken]
  [Route("api/[controller]/UpdateLicensee")]
  public IActionResult UpdateLicensee([FromBody] UpdateLicenseeRequest request)
  {
    if (request == null || request.LicenseeId == Guid.Empty)
    {
      return BadRequest("LicenseeId is required.");
    }

    if (string.IsNullOrWhiteSpace(request.Name))
    {
      return BadRequest("Name is required.");
    }

    var existing = _context.Licensee.FirstOrDefault(l => l.ID == request.LicenseeId);
    if (existing == null)
    {
      return NotFound("Licensee not found.");
    }

    existing.Name = request.Name.Trim();
    existing.ValidUntil = request.ValidUntil;
    _context.SaveChanges();

    return Ok();
  }

  [HttpPost]
  [ValidateAntiForgeryToken]
  [Route("api/[controller]/GenerateLicenseKey")]
  public IActionResult GenerateLicenseKey([FromBody] GenerateLicenseKeyRequest request)
  {
    if (request == null || request.LicenseeId == Guid.Empty)
    {
      return BadRequest("LicenseeId is required.");
    }

    var licensee = _context.Licensee.FirstOrDefault(l => l.ID == request.LicenseeId);
    if (licensee == null)
    {
      return NotFound("Licensee not found.");
    }

    var application = _context.Application.FirstOrDefault(a => a.ID == licensee.ApplicationId);
    if (application == null)
    {
      return NotFound("Application not found.");
    }

    if (string.IsNullOrWhiteSpace(application.CipherIV) || string.IsNullOrWhiteSpace(application.CipherKey))
    {
      return BadRequest("Application does not have CipherKey and CipherIV configured.");
    }

    var serviceUrl = string.IsNullOrWhiteSpace(request.ServiceUrl)
      ? (Request != null ? $"{Request.Scheme}://{Request.Host}/api" : string.Empty)
      : request.ServiceUrl.Trim();

    if (string.IsNullOrWhiteSpace(serviceUrl) ||
        !Uri.TryCreate(serviceUrl, UriKind.Absolute, out var parsedUri) ||
        (parsedUri.Scheme != Uri.UriSchemeHttp && parsedUri.Scheme != Uri.UriSchemeHttps))
    {
      return BadRequest("A valid HTTP or HTTPS ServiceUrl is required.");
    }

    var licenseKey = new LicenseKey
    {
      ApplicationId = application.ID,
      ApplicationSecret = application.Secret,
      LicenseeId = licensee.ID,
      ServiceUrl = serviceUrl
    };

    var json = JsonSerializer.Serialize(licenseKey);
    string encryptedBase64;
    try
    {
      var attributes = new CipherAttributes(new CipherKey(application.CipherKey), new InitializationVector(application.CipherIV));
      var cipher = new SymmetricCipher(attributes);
      var encryptedBytes = cipher.Encrypt(Encoding.UTF8.GetBytes(json));
      encryptedBase64 = Convert.ToBase64String(encryptedBytes);
    }
    catch (Exception ex) when (ex is FormatException or ArgumentException or System.Security.Cryptography.CryptographicException)
    {
      return BadRequest("Application CipherKey or CipherIV is invalid.");
    }

    var result = request.FormatWithTags
      ? string.Join(Environment.NewLine, FormatUtils.FormatWithTags(encryptedBase64))
      : encryptedBase64;

    licensee.LicenseKey = result;
    _context.SaveChanges();

    return Ok(new { licenseKey = result });
  }

  [HttpPost]
  [ValidateAntiForgeryToken]
  [Route("api/[controller]/ResetRegistration")]
  public IActionResult ResetRegistration([FromBody] LicenseeRequest request)
  {
    if (request == null || request.LicenseeId == Guid.Empty)
    {
      return BadRequest("LicenseeId is required.");
    }

    var licensee = _context.Licensee.FirstOrDefault(l =>
      l.ID == request.LicenseeId &&
      (request.ApplicationId == Guid.Empty || l.ApplicationId == request.ApplicationId));
    if (licensee == null)
    {
      return NotFound("Licensee not found.");
    }

    licensee.RegisteredOn = null;
    _context.SaveChanges();

    _logger.LogInformation("Reset registration for licensee {LicenseeId} (ApplicationId: {ApplicationId}).", licensee.ID, licensee.ApplicationId);

    return Ok();
  }

  private bool LicenseeExists(Guid id)
  {
    return _context.Licensee.Any(e => e.ID == id);
  }
}
