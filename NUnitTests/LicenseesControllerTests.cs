using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using System.Diagnostics.CodeAnalysis;
using TNT.Services.Models.Request;
using TNT.Services.Service.Controllers;
using TNT.Services.Service.Data;
using TNT.Services.Service.Models.Entities;

namespace NUnitTests;

[ExcludeFromCodeCoverage]
public class LicenseesControllerTests : ContextDependentTests
{
  [Test]
  public void ResetRegistration_Valid_ClearsRegisteredOn()
  {
    var licensee = new Licensee
    {
      ID = Guid.NewGuid(),
      Name = "Store 1",
      ApplicationId = Applications[0].ID,
      ValidUntil = DateTimeOffset.UtcNow.AddMonths(1),
      RegisteredOn = DateTimeOffset.UtcNow.AddDays(-3)
    };

    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Licensee).Returns(GetDbSet([licensee]));
    mockContext.Setup(m => m.SaveChanges()).Returns(1);

    var mockLogger = new Mock<ILogger<LicenseesController>>();
    var sut = new LicenseesController(mockContext.Object, mockLogger.Object);

    var result = sut.ResetRegistration(new LicenseeRequest
    {
      LicenseeId = licensee.ID,
      ApplicationId = licensee.ApplicationId
    });

    Assert.That(result, Is.InstanceOf<OkResult>());
    Assert.That(licensee.RegisteredOn, Is.Null);
    Assert.That(licensee.IsRegistered, Is.False);
    mockContext.Verify(m => m.SaveChanges(), Times.Once);
  }

  [Test]
  public void ResetRegistration_NotFound_ReturnsNotFound()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Licensee).Returns(GetDbSet(new List<Licensee>()));

    var mockLogger = new Mock<ILogger<LicenseesController>>();
    var sut = new LicenseesController(mockContext.Object, mockLogger.Object);

    var result = sut.ResetRegistration(new LicenseeRequest
    {
      LicenseeId = Guid.NewGuid(),
      ApplicationId = Applications[0].ID
    });

    Assert.That(result, Is.InstanceOf<NotFoundObjectResult>());
    mockContext.Verify(m => m.SaveChanges(), Times.Never);
  }

  [Test]
  public void ResetRegistration_MismatchedApplicationId_ReturnsNotFound()
  {
    var licensee = new Licensee
    {
      ID = Guid.NewGuid(),
      Name = "Store 1",
      ApplicationId = Applications[0].ID,
      ValidUntil = DateTimeOffset.UtcNow.AddMonths(1),
      RegisteredOn = DateTimeOffset.UtcNow.AddDays(-1)
    };

    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Licensee).Returns(GetDbSet([licensee]));

    var mockLogger = new Mock<ILogger<LicenseesController>>();
    var sut = new LicenseesController(mockContext.Object, mockLogger.Object);

    var result = sut.ResetRegistration(new LicenseeRequest
    {
      LicenseeId = licensee.ID,
      ApplicationId = Applications[1].ID
    });

    Assert.That(result, Is.InstanceOf<NotFoundObjectResult>());
    Assert.That(licensee.RegisteredOn, Is.Not.Null);
    mockContext.Verify(m => m.SaveChanges(), Times.Never);
  }

  [Test]
  public void ResetRegistration_InvalidRequest_ReturnsBadRequest()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var mockLogger = new Mock<ILogger<LicenseesController>>();
    var sut = new LicenseesController(mockContext.Object, mockLogger.Object);

    Assert.That(sut.ResetRegistration(null!), Is.InstanceOf<BadRequestObjectResult>());
    Assert.That(sut.ResetRegistration(new LicenseeRequest { LicenseeId = Guid.Empty }), Is.InstanceOf<BadRequestObjectResult>());
    mockContext.Verify(m => m.SaveChanges(), Times.Never);
  }
}
