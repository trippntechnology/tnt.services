using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using TNT.Services.Service.Controllers;
using TNT.Services.Service.Data;
using TNT.Services.Service.Models;
using TNT.Services.Service.Models.Entities;

namespace NUnitTests;

[ExcludeFromCodeCoverage]
public class AnalyticsControllerTests : ContextDependentTests
{
  private static DbSet<T> CreateFreshDbSet<T>(List<T> results) where T : class
  {
    var data = new List<T>(results).AsQueryable();
    var mockDbSet = new Mock<DbSet<T>>();
    mockDbSet.As<IQueryable<T>>().Setup(m => m.Provider).Returns(data.Provider);
    mockDbSet.As<IQueryable<T>>().Setup(m => m.Expression).Returns(data.Expression);
    mockDbSet.As<IQueryable<T>>().Setup(m => m.ElementType).Returns(data.ElementType);
    mockDbSet.As<IQueryable<T>>().Setup(m => m.GetEnumerator()).Returns(() => data.GetEnumerator());
    mockDbSet.As<IEnumerable<T>>().Setup(m => m.GetEnumerator()).Returns(() => data.GetEnumerator());
    return mockDbSet.Object;
  }

  private AnalyticsController CreateController(List<Analytic> analytics, out Mock<ApplicationDbContext> mockContext)
  {
    mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Analytics).Returns(CreateFreshDbSet(analytics));
    mockContext.Setup(m => m.Application).Returns(CreateFreshDbSet(Applications));
    mockContext.Setup(m => m.Licensee).Returns(CreateFreshDbSet(Licensees));
    return new AnalyticsController(mockContext.Object);
  }

  [Test]
  public void Index_Default_ReturnsOnlyUnread()
  {
    var analytics = new List<Analytic>
    {
      new() { Id = 1, EventType = "A", IsRead = false, Timestamp = DateTimeOffset.UtcNow },
      new() { Id = 2, EventType = "B", IsRead = true, Timestamp = DateTimeOffset.UtcNow }
    };
    var sut = CreateController(analytics, out _);

    var result = sut.Index() as ViewResult;
    var model = result?.Model as List<AnalyticPlus>;

    Assert.That(model, Is.Not.Null);
    Assert.That(model!.Select(x => x.Id), Is.EqualTo(new[] { 1 }));
  }

  [Test]
  public void Index_ShowAll_ReturnsAll()
  {
    var analytics = new List<Analytic>
    {
      new() { Id = 1, EventType = "A", IsRead = false, Timestamp = DateTimeOffset.UtcNow },
      new() { Id = 2, EventType = "B", IsRead = true, Timestamp = DateTimeOffset.UtcNow }
    };
    var sut = CreateController(analytics, out _);

    var result = sut.Index(showAll: true) as ViewResult;
    var model = result?.Model as List<AnalyticPlus>;

    Assert.That(model, Is.Not.Null);
    Assert.That(model!, Has.Count.EqualTo(2));
  }

  [Test]
  public void Details_ValidId_RedirectsToIndexWithSelectedId()
  {
    var sut = CreateController([], out _);

    var result = sut.Details(5) as RedirectToActionResult;

    Assert.That(result, Is.Not.Null);
    Assert.That(result!.ActionName, Is.EqualTo(nameof(AnalyticsController.Index)));
    Assert.That(result.RouteValues?["selectedId"], Is.EqualTo(5));
  }

  [Test]
  public void Details_NullId_ReturnsNotFound()
  {
    var sut = CreateController([], out _);

    Assert.That(sut.Details(null), Is.InstanceOf<NotFoundResult>());
  }

  [Test]
  public void DetailsPartial_Unread_MarksAsReadAndSaves()
  {
    var analytic = new Analytic { Id = 1, EventType = "A", IsRead = false, Timestamp = DateTimeOffset.UtcNow };
    var sut = CreateController([analytic], out var mockContext);

    var result = sut.DetailsPartial(1) as PartialViewResult;
    var model = result?.Model as AnalyticPlus;

    Assert.That(result, Is.Not.Null);
    Assert.That(result!.ViewName, Is.EqualTo("_AnalyticDetails"));
    Assert.That(model, Is.Not.Null);
    Assert.That(analytic.IsRead, Is.True);
    Assert.That(model!.IsRead, Is.True);
    mockContext.Verify(m => m.SaveChanges(), Times.Once);
  }

  [Test]
  public void DetailsPartial_MissingId_ReturnsNotFound()
  {
    var sut = CreateController([], out _);
    Assert.That(sut.DetailsPartial(999), Is.InstanceOf<NotFoundResult>());
  }

  [Test]
  public void DetailsPartial_AlreadyRead_DoesNotSaveAgain()
  {
    var analytic = new Analytic { Id = 1, EventType = "A", IsRead = true, Timestamp = DateTimeOffset.UtcNow };
    var sut = CreateController([analytic], out var mockContext);

    var result = sut.DetailsPartial(1) as PartialViewResult;

    Assert.That(result, Is.Not.Null);
    mockContext.Verify(m => m.SaveChanges(), Times.Never);
  }

  [Test]
  public void Index_WithSelectedId_MarksAsReadAndSetsViewBagSelectedAnalytic()
  {
    var analytic = new Analytic { Id = 7, EventType = "A", IsRead = false, Timestamp = DateTimeOffset.UtcNow };
    var sut = CreateController([analytic], out var mockContext);

    var result = sut.Index(selectedId: 7) as ViewResult;
    var model = result?.Model as List<AnalyticPlus>;
    var selected = result?.ViewData["SelectedAnalytic"] as AnalyticPlus;

    Assert.That(model, Is.Not.Null);
    Assert.That(model![0].IsRead, Is.True);
    Assert.That(selected, Is.Not.Null);
    Assert.That(selected!.Id, Is.EqualTo(7));
    Assert.That(selected.IsRead, Is.True);
    Assert.That(analytic.IsRead, Is.True);
    mockContext.Verify(m => m.SaveChanges(), Times.Once);
  }

  [Test]
  public void Index_WithMissingSelectedId_LeavesSelectedAnalyticNull()
  {
    var sut = CreateController([], out _);

    var result = sut.Index(selectedId: 999) as ViewResult;

    Assert.That(result, Is.Not.Null);
    Assert.That(result!.ViewData["SelectedId"], Is.EqualTo(999));
    Assert.That(result.ViewData["SelectedAnalytic"], Is.Null);
  }

  [Test]
  public void SetReadStatus_Valid_UpdatesAndSaves()
  {
    var analytic = new Analytic { Id = 1, EventType = "A", IsRead = false };
    var sut = CreateController([analytic], out var mockContext);

    var result = sut.SetReadStatus(new AnalyticsController.SetAnalyticReadRequest(1, true));

    Assert.That(result, Is.InstanceOf<OkObjectResult>());
    Assert.That(analytic.IsRead, Is.True);
    mockContext.Verify(m => m.SaveChanges(), Times.Once);
  }

  [Test]
  public void SetReadStatus_NotFound_ReturnsNotFound()
  {
    var sut = CreateController([], out _);
    var result = sut.SetReadStatus(new AnalyticsController.SetAnalyticReadRequest(99, true));
    Assert.That(result, Is.InstanceOf<NotFoundResult>());
  }

  [Test]
  public void MarkAllRead_MarksMatchingUnreadAndRedirects()
  {
    var analytics = new List<Analytic>
    {
      new() { Id = 1, EventType = "Error", IsRead = false },
      new() { Id = 2, EventType = "ApplicationStart", IsRead = false }
    };
    var sut = CreateController(analytics, out var mockContext);

    var result = sut.MarkAllRead(eventType: "Error", showAll: false) as RedirectToActionResult;

    Assert.That(result, Is.Not.Null);
    Assert.That(analytics[0].IsRead, Is.True);
    Assert.That(analytics[1].IsRead, Is.False);
    mockContext.Verify(m => m.SaveChanges(), Times.Once);
  }

  [Test]
  public void Index_FiltersByEventType_AndResolvesNamesFromColumnsAndMetadata()
  {
    var app = Applications.First();
    var lic = Licensees.First();
    var analytics = new List<Analytic>
    {
      new() { Id = 1, EventType = "Match", ApplicationId = app.ID, LicenseeId = lic.ID, Timestamp = DateTimeOffset.UtcNow },
      new() { Id = 2, EventType = "Match", Metadata = $"{{\"applicationId\":\"{app.ID}\",\"userId\":\"{lic.ID}\"}}", Timestamp = DateTimeOffset.UtcNow.AddMinutes(-1) },
      new() { Id = 3, EventType = "Match", Metadata = "{invalid-json", Timestamp = DateTimeOffset.UtcNow.AddMinutes(-2) },
      new() { Id = 4, EventType = "Other", ApplicationId = app.ID, Timestamp = DateTimeOffset.UtcNow }
    };
    var sut = CreateController(analytics, out _);

    var result = sut.Index(eventType: "Match") as ViewResult;
    var model = result?.Model as List<AnalyticPlus>;

    Assert.That(model, Is.Not.Null);
    Assert.That(model!, Has.Count.EqualTo(3));
    Assert.That(model![0].ApplicationName, Is.EqualTo(app.Name));
    Assert.That(model[0].LicenseeName, Is.EqualTo(lic.Name));
    Assert.That(model[1].ApplicationName, Is.EqualTo(app.Name));
    Assert.That(model[1].LicenseeName, Is.EqualTo(lic.Name));
    Assert.That(model[2].ApplicationName, Is.Empty);
  }



  [TestCase(0)]
  [TestCase(-5)]
  public void SetReadStatus_InvalidId_ReturnsBadRequest(int id)
  {
    var sut = CreateController([], out _);
    Assert.That(sut.SetReadStatus(new AnalyticsController.SetAnalyticReadRequest(id, true)), Is.InstanceOf<BadRequestObjectResult>());
    Assert.That(sut.SetReadStatus(null!), Is.InstanceOf<BadRequestObjectResult>());
  }

  [Test]
  public void SetReadStatus_MarkUnread_UpdatesAndSaves()
  {
    var analytic = new Analytic { Id = 1, EventType = "A", IsRead = true };
    var sut = CreateController([analytic], out var mockContext);

    var result = sut.SetReadStatus(new AnalyticsController.SetAnalyticReadRequest(1, false));

    Assert.That(result, Is.InstanceOf<OkObjectResult>());
    Assert.That(analytic.IsRead, Is.False);
    mockContext.Verify(m => m.SaveChanges(), Times.Once);
  }

  [Test]
  public void MarkAllRead_WhenNoneUnread_DoesNotSave()
  {
    var analytics = new List<Analytic> { new() { Id = 1, EventType = "A", IsRead = true } };
    var sut = CreateController(analytics, out var mockContext);

    var result = sut.MarkAllRead() as RedirectToActionResult;

    Assert.That(result, Is.Not.Null);
    mockContext.Verify(m => m.SaveChanges(), Times.Never);
  }

  [Test]
  public void Index_FiltersByLicenseeId_MatchesColumnAndMetadata()
  {
    var targetLic = Licensees[0];
    var otherLic = Licensees.Count > 1 ? Licensees[1] : new() { ID = Guid.NewGuid(), Name = "Other" };
    var analytics = new List<Analytic>
    {
      new() { Id = 1, EventType = "A", LicenseeId = targetLic.ID, Timestamp = DateTimeOffset.UtcNow },
      new() { Id = 2, EventType = "A", Metadata = $"{{\"userId\":\"{targetLic.ID}\"}}", Timestamp = DateTimeOffset.UtcNow.AddMinutes(-1) },
      new() { Id = 3, EventType = "A", LicenseeId = otherLic.ID, Timestamp = DateTimeOffset.UtcNow.AddMinutes(-2) }
    };
    var sut = CreateController(analytics, out _);

    var result = sut.Index(licenseeId: targetLic.ID) as ViewResult;
    var model = result?.Model as List<AnalyticPlus>;

    Assert.That(model, Is.Not.Null);
    Assert.That(model!.Select(x => x.Id), Is.EqualTo(new[] { 1, 2 }));
    Assert.That(result!.ViewData["SelectedLicenseeId"], Is.EqualTo(targetLic.ID));
  }

  [Test]
  public void MarkAllRead_WithLicenseeId_OnlyMarksMatchingLicensee()
  {
    var targetLicId = Guid.NewGuid();
    var otherLicId = Guid.NewGuid();
    var analytics = new List<Analytic>
    {
      new() { Id = 1, EventType = "A", LicenseeId = targetLicId, IsRead = false },
      new() { Id = 2, EventType = "A", Metadata = $"{{\"licenseeId\":\"{targetLicId}\"}}", IsRead = false },
      new() { Id = 3, EventType = "A", LicenseeId = otherLicId, IsRead = false }
    };
    var sut = CreateController(analytics, out var mockContext);

    var result = sut.MarkAllRead(licenseeId: targetLicId, showAll: true) as RedirectToActionResult;

    Assert.That(result, Is.Not.Null);
    Assert.That(result!.RouteValues?["licenseeId"], Is.EqualTo(targetLicId));
    Assert.That(analytics[0].IsRead, Is.True);
    Assert.That(analytics[1].IsRead, Is.True);
    Assert.That(analytics[2].IsRead, Is.False);
    mockContext.Verify(m => m.SaveChanges(), Times.Once);
  }
}
