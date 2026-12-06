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
  public void Details_Unread_MarksAsReadAndSaves()
  {
    var analytic = new Analytic { Id = 1, EventType = "A", IsRead = false, Timestamp = DateTimeOffset.UtcNow };
    var sut = CreateController([analytic], out var mockContext);

    var result = sut.Details(1) as ViewResult;
    var model = result?.Model as AnalyticPlus;

    Assert.That(model, Is.Not.Null);
    Assert.That(analytic.IsRead, Is.True);
    Assert.That(model!.IsRead, Is.True);
    mockContext.Verify(m => m.SaveChanges(), Times.Once);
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
}
