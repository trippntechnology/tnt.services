using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using TNT.Services.Models;
using TNT.Services.Models.Dto;
using TNT.Services.Models.Request;
using TNT.Services.Service.Controllers;
using TNT.Services.Service.Data;
using TNT.Services.Service.Models.Entities;

namespace NUnitTests;

[ExcludeFromCodeCoverage]
public class V2ControllerTests : ContextDependentTests
{
  [Test]
  public void Test()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var sut = new V2Controller(mockContext.Object);
    var result = sut.Test();
    Assert.That(result.IsSuccess, Is.True);
    Assert.That(result.ErrorCode, Is.EqualTo(ErrorCode.None));
    Assert.That(result.Data, Is.Not.Null);
    Assert.That(result.Data, Is.EqualTo("Congratulations! You have successfully connected."));
  }

  [Test]
  public void ApplicationInfo_Invalid_App_Id()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var invalidAppId = Guid.Empty;
    mockContext.Setup(m => m.Application).Returns(GetDbSet(Applications));
    mockContext.Setup(m => m.Release).Returns(GetDbSet(Releases));

    var sut = new V2Controller(mockContext.Object);

    var result = sut.ApplicationInfo(invalidAppId);

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.Message, Is.EqualTo($"ApplicationNotFoundException: Application ID, {invalidAppId} does not exist"));
  }

  [Test]
  public void ApplicationInfo_NoRelease()
  {
    var appId = Applications.First().ID;
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Application).Returns(GetDbSet(Applications));
    mockContext.Setup(m => m.Release).Returns(GetDbSet(new List<Release>()));

    var sut = new V2Controller(mockContext.Object);
    var result = sut.ApplicationInfo(appId);

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.Message, Is.EqualTo($"ReleaseNotFoundException: Release associated with application ID, {appId}, could not be found"));
  }

  [Test]
  public void ApplicationInfo_Valid()
  {
    var appId = Applications.First().ID;
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Application).Returns(GetDbSet(Applications));
    mockContext.Setup(m => m.Release).Returns(GetDbSet(Releases));

    var sut = new V2Controller(mockContext.Object);

    var result = sut.ApplicationInfo(appId);
    Assert.That(result.IsSuccess, Is.True);
    Assert.That(string.IsNullOrWhiteSpace(result.Message), Is.True);

    var applicationInfo = result.Data;
    var releaseDate = Releases[0].Date;

    Assert.That(applicationInfo, Is.Not.Null);
    Assert.That(applicationInfo.ApplicationId, Is.EqualTo(Applications[0].ID));
    Assert.That(applicationInfo.Name, Is.EqualTo(Applications[0].Name));
    Assert.That(applicationInfo.ReleaseID, Is.EqualTo(Releases[0].ID));
    Assert.That(applicationInfo.ReleaseDate, Is.EqualTo(new DateTimeOffset(releaseDate)));
    Assert.That(applicationInfo.ReleaseVersion, Is.EqualTo(Releases[0].Version));
  }

  [Test]
  public void ReleaseInfo_InvalidReleaseID()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Application).Returns(GetDbSet(Applications));
    mockContext.Setup(m => m.Release).Returns(GetDbSet(new List<Release>()));

    var sut = new V2Controller(mockContext.Object);
    var result = sut.ReleaseInfo(1);

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.Message, Is.EqualTo("ReleaseNotFoundException: Release ID, 1, could not be found"));
  }

  [Test]
  public void ReleaseInfo_Valid()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Application).Returns(GetDbSet(Applications));
    mockContext.Setup(m => m.Release).Returns(GetDbSet(Releases));

    var sut = new V2Controller(mockContext.Object);
    var result = sut.ReleaseInfo(1);
    Assert.That(result.IsSuccess, Is.True);

    var releaseInfo = result.Data;
    DateTimeOffset dateTimeOffset = Releases[0].Date;

    Assert.That(releaseInfo, Is.Not.Null);
    Assert.That(releaseInfo.ReleaseDate, Is.EqualTo(dateTimeOffset));
    Assert.That(releaseInfo.Package, Is.EqualTo(Convert.ToBase64String(Releases[0].Package!)));
    Assert.That(releaseInfo.FileName, Is.EqualTo(Releases[0].FileName));
  }

  [Test]
  public void LicenseeInfo_Invalid()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Application).Returns(GetDbSet(Applications));
    mockContext.Setup(m => m.Licensee).Returns(GetDbSet(new List<Licensee>()));

    var sut = new V2Controller(mockContext.Object);
    var result = sut.LicenseeInfo(Licensees[0].ID, Applications[0].ID);

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.Message, Is.EqualTo("LicenseeNotFoundException: Licensee could not be found"));
  }

  [Test]
  public void LicenseeInfo_Valid()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Licensee).Returns(GetDbSet(Licensees));

    var sut = new V2Controller(mockContext.Object);
    var result = sut.LicenseeInfo(Licensees[0].ID, Applications[0].ID);
    Assert.That(result.IsSuccess, Is.True);

    var releaseInfo = result.Data;

    Assert.That(releaseInfo, Is.Not.Null);
    Assert.That(releaseInfo.ID, Is.EqualTo(Licensees[0].ID));
    Assert.That(releaseInfo.Name, Is.EqualTo(Licensees[0].Name));
    Assert.That(releaseInfo.ApplicationId, Is.EqualTo(Applications[0].ID));
    Assert.That(releaseInfo.ValidUntil, Is.EqualTo(Licensees[0].ValidUntil));
    Assert.That(releaseInfo.IsRegistered, Is.False);
    Assert.That(releaseInfo.RegisteredOn, Is.Null);
  }

  [Test]
  public void LicenseeInfo_Registered_ReturnsRegistrationStatus()
  {
    var registeredOn = DateTimeOffset.UtcNow.AddDays(-2);
    var licensee = new Licensee
    {
      ID = Guid.NewGuid(),
      Name = "Store 1",
      ApplicationId = Applications[0].ID,
      ValidUntil = DateTimeOffset.UtcNow.AddMonths(1),
      RegisteredOn = registeredOn
    };

    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Licensee).Returns(GetDbSet([licensee]));

    var sut = new V2Controller(mockContext.Object);
    var result = sut.LicenseeInfo(licensee.ID, Applications[0].ID);

    Assert.That(result.IsSuccess, Is.True);
    Assert.That(result.ErrorCode, Is.EqualTo(ErrorCode.None));
    Assert.That(result.Data, Is.Not.Null);
    Assert.That(result.Data!.IsRegistered, Is.True);
    Assert.That(result.Data.RegisteredOn, Is.EqualTo(registeredOn));
  }

  private sealed class SqliteTestScope : IDisposable
  {
    public SqliteConnection Connection { get; }
    public ApplicationDbContext Context { get; }

    public SqliteTestScope()
    {
      Connection = new SqliteConnection("DataSource=:memory:");
      Connection.Open();
      var options = new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseSqlite(Connection)
        .Options;
      Context = new ApplicationDbContext(options);
      Context.Database.EnsureCreated();
    }

    public void Dispose()
    {
      Context.Dispose();
      Connection.Dispose();
    }
  }

  private static SqliteTestScope CreateSqliteContext() => new();

  private static void SetApplicationClaim(V2Controller controller, Guid applicationId)
  {
    var identity = new ClaimsIdentity([new Claim("Id", applicationId.ToString())], "Test");
    controller.ControllerContext = new ControllerContext
    {
      HttpContext = new DefaultHttpContext
      {
        User = new ClaimsPrincipal(identity)
      }
    };
  }

  [Test]
  public void RegisterLicense_Valid_SetsRegisteredOnAndSaves()
  {
    var appId = Applications[0].ID;
    var licensee = new Licensee
    {
      ID = Guid.NewGuid(),
      Name = "Store 1",
      ApplicationId = appId,
      ValidUntil = DateTimeOffset.UtcNow.AddMonths(1)
    };

    using var resources = CreateSqliteContext();
    resources.Context.Licensee.Add(licensee);
    resources.Context.SaveChanges();

    var sut = new V2Controller(resources.Context);
    SetApplicationClaim(sut, appId);

    var before = DateTimeOffset.UtcNow;
    var result = sut.RegisterLicense(new RegisterLicenseRequest
    {
      ApplicationId = appId,
      LicenseeId = licensee.ID
    });
    var after = DateTimeOffset.UtcNow;

    Assert.That(result.IsSuccess, Is.True);
    Assert.That(result.ErrorCode, Is.EqualTo(ErrorCode.None));
    Assert.That(result.Data, Is.Not.Null);
    Assert.That(result.Data!.IsRegistered, Is.True);
    Assert.That(result.Data.RegisteredOn, Is.InRange(before, after));

    var persisted = resources.Context.Licensee.AsNoTracking().Single(l => l.ID == licensee.ID);
    Assert.That(persisted.RegisteredOn, Is.Not.Null);
  }

  [Test]
  public void RegisterLicense_AlreadyRegistered_ReturnsFailure()
  {
    var appId = Applications[0].ID;
    var licensee = new Licensee
    {
      ID = Guid.NewGuid(),
      Name = "Store 1",
      ApplicationId = appId,
      ValidUntil = DateTimeOffset.UtcNow.AddMonths(1),
      RegisteredOn = DateTimeOffset.UtcNow.AddDays(-1)
    };

    using var resources = CreateSqliteContext();
    resources.Context.Licensee.Add(licensee);
    resources.Context.SaveChanges();

    var sut = new V2Controller(resources.Context);
    SetApplicationClaim(sut, appId);

    var result = sut.RegisterLicense(new RegisterLicenseRequest
    {
      ApplicationId = appId,
      LicenseeId = licensee.ID
    });

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.ErrorCode, Is.EqualTo(ErrorCode.LicenseAlreadyRegistered));
    Assert.That(result.Message, Does.Contain("LicenseAlreadyRegisteredException"));
  }

  [Test]
  public void RegisterLicense_Expired_ReturnsFailure()
  {
    var appId = Applications[0].ID;
    var licensee = new Licensee
    {
      ID = Guid.NewGuid(),
      Name = "Store 1",
      ApplicationId = appId,
      ValidUntil = DateTimeOffset.UtcNow.AddDays(-1)
    };

    using var resources = CreateSqliteContext();
    resources.Context.Licensee.Add(licensee);
    resources.Context.SaveChanges();

    var sut = new V2Controller(resources.Context);
    SetApplicationClaim(sut, appId);

    var result = sut.RegisterLicense(new RegisterLicenseRequest
    {
      ApplicationId = appId,
      LicenseeId = licensee.ID
    });

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.ErrorCode, Is.EqualTo(ErrorCode.LicenseExpired));
    Assert.That(result.Message, Does.Contain("LicenseExpiredException"));

    var persisted = resources.Context.Licensee.AsNoTracking().Single(l => l.ID == licensee.ID);
    Assert.That(persisted.RegisteredOn, Is.Null);
  }

  [Test]
  public void RegisterLicense_ValidThroughTodayUtc_Succeeds()
  {
    var appId = Applications[0].ID;
    var licensee = new Licensee
    {
      ID = Guid.NewGuid(),
      Name = "Store Today",
      ApplicationId = appId,
      ValidUntil = new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero)
    };

    using var resources = CreateSqliteContext();
    resources.Context.Licensee.Add(licensee);
    resources.Context.SaveChanges();

    var sut = new V2Controller(resources.Context);
    SetApplicationClaim(sut, appId);

    var result = sut.RegisterLicense(new RegisterLicenseRequest
    {
      ApplicationId = appId,
      LicenseeId = licensee.ID
    });

    Assert.That(result.IsSuccess, Is.True);
    Assert.That(result.ErrorCode, Is.EqualTo(ErrorCode.None));
  }

  [Test]
  public void RegisterLicense_NotFound_ReturnsFailure()
  {
    var appId = Applications[0].ID;
    using var resources = CreateSqliteContext();

    var sut = new V2Controller(resources.Context);
    SetApplicationClaim(sut, appId);

    var result = sut.RegisterLicense(new RegisterLicenseRequest
    {
      ApplicationId = appId,
      LicenseeId = Guid.NewGuid()
    });

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.ErrorCode, Is.EqualTo(ErrorCode.LicenseeNotFound));
    Assert.That(result.Message, Does.Contain("LicenseeNotFoundException"));
  }

  [Test]
  public void RegisterLicense_MismatchedApplicationClaim_ReturnsUnauthorized()
  {
    var appId = Applications[0].ID;
    var otherAppId = Applications[1].ID;
    var licensee = new Licensee
    {
      ID = Guid.NewGuid(),
      Name = "Store 1",
      ApplicationId = appId,
      ValidUntil = DateTimeOffset.UtcNow.AddMonths(1)
    };

    using var resources = CreateSqliteContext();
    resources.Context.Licensee.Add(licensee);
    resources.Context.SaveChanges();

    var sut = new V2Controller(resources.Context);
    SetApplicationClaim(sut, otherAppId);

    var result = sut.RegisterLicense(new RegisterLicenseRequest
    {
      ApplicationId = appId,
      LicenseeId = licensee.ID
    });

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.ErrorCode, Is.EqualTo(ErrorCode.Unauthorized));
    Assert.That(result.Message, Does.Contain("UnauthorizedAccessException"));

    var persisted = resources.Context.Licensee.AsNoTracking().Single(l => l.ID == licensee.ID);
    Assert.That(persisted.RegisteredOn, Is.Null);
  }

  [Test]
  public void RegisterLicense_MissingApplicationClaim_ReturnsUnauthorized()
  {
    var appId = Applications[0].ID;
    using var resources = CreateSqliteContext();

    var sut = new V2Controller(resources.Context);
    var result = sut.RegisterLicense(new RegisterLicenseRequest
    {
      ApplicationId = appId,
      LicenseeId = Guid.NewGuid()
    });

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.ErrorCode, Is.EqualTo(ErrorCode.Unauthorized));
    Assert.That(result.Message, Does.Contain("UnauthorizedAccessException"));
  }

  [Test]
  public void RegisterLicense_InvalidRequest_ReturnsFailure()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var sut = new V2Controller(mockContext.Object);

    var nullResult = sut.RegisterLicense(null!);
    Assert.That(nullResult.IsSuccess, Is.False);
    Assert.That(nullResult.ErrorCode, Is.EqualTo(ErrorCode.InvalidRequest));
    Assert.That(nullResult.Message, Does.Contain("ArgumentNullException"));

    var emptyAppResult = sut.RegisterLicense(new RegisterLicenseRequest
    {
      ApplicationId = Guid.Empty,
      LicenseeId = Guid.NewGuid()
    });
    Assert.That(emptyAppResult.IsSuccess, Is.False);
    Assert.That(emptyAppResult.ErrorCode, Is.EqualTo(ErrorCode.InvalidRequest));
    Assert.That(emptyAppResult.Message, Does.Contain("ArgumentException"));

    var emptyLicenseeResult = sut.RegisterLicense(new RegisterLicenseRequest
    {
      ApplicationId = Guid.NewGuid(),
      LicenseeId = Guid.Empty
    });
    Assert.That(emptyLicenseeResult.IsSuccess, Is.False);
    Assert.That(emptyLicenseeResult.ErrorCode, Is.EqualTo(ErrorCode.InvalidRequest));
    Assert.That(emptyLicenseeResult.Message, Does.Contain("ArgumentException"));
  }

  [Test]
  public void AddAnalytic_Valid()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var analyticsList = new List<Analytic>();
    var mockAnalyticsDbSet = GetDbSet(analyticsList);

    mockContext.Setup(m => m.Analytics).Returns(mockAnalyticsDbSet);
    mockContext.Setup(m => m.Analytics.Add(It.IsAny<Analytic>()))
      .Callback<Analytic>(a => {
        a.Id = analyticsList.Count + 1;
        analyticsList.Add(a);
      });
    mockContext.Setup(m => m.SaveChanges()).Returns(1);

    var sut = new V2Controller(mockContext.Object);
    var analyticDto = new AnalyticDto("TestEvent")
    {
      Metadata = new Dictionary<string, string> { { "key1", "value1" }, { "key2", "value2" } }
    };

    var result = sut.AddAnalytic(analyticDto);

    Assert.That(result.IsSuccess, Is.True);
    Assert.That(result.Data, Is.GreaterThan(0));
    mockContext.Verify(m => m.SaveChanges(), Times.Once);
  }

  [Test]
  public void AddAnalytic_NullDto()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var sut = new V2Controller(mockContext.Object);

    var result = sut.AddAnalytic(null!);

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.Message, Does.Contain("ArgumentNullException"));
    mockContext.Verify(m => m.SaveChanges(), Times.Never);
  }

  [Test]
  public void AddAnalytic_SerializesMetadata()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    Analytic? capturedAnalytic = null;
    var analyticsList = new List<Analytic>();
    var mockAnalyticsDbSet = GetDbSet(analyticsList);

    mockContext.Setup(m => m.Analytics).Returns(mockAnalyticsDbSet);
    mockContext.Setup(m => m.Analytics.Add(It.IsAny<Analytic>()))
      .Callback<Analytic>(a => capturedAnalytic = a);
    mockContext.Setup(m => m.SaveChanges()).Returns(1);

    var sut = new V2Controller(mockContext.Object);
    var appId = Guid.NewGuid();
    var licenseeId = Guid.NewGuid();
    var analyticDto = new AnalyticDto("ApplicationStart", appId, licenseeId)
    {
      Metadata = new Dictionary<string, string> { { "version", "1.0" }, { "platform", "Windows" } }
    };

    var result = sut.AddAnalytic(analyticDto);

    Assert.That(result.IsSuccess, Is.True);
    Assert.That(capturedAnalytic, Is.Not.Null);
    Assert.That(capturedAnalytic!.EventType, Is.EqualTo("ApplicationStart"));
    Assert.That(capturedAnalytic.ApplicationId, Is.EqualTo(appId));
    Assert.That(capturedAnalytic.LicenseeId, Is.EqualTo(licenseeId));
    Assert.That(capturedAnalytic.Timestamp, Is.EqualTo(analyticDto.Timestamp));
    Assert.That(capturedAnalytic.Metadata, Does.Contain("version"));
    Assert.That(capturedAnalytic.Metadata, Does.Contain("Windows"));
  }

  [Test]
  public void AddAnalytics_Valid_AddsAllAndSaves()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var captured = new List<Analytic>();
    var mockAnalyticsDbSet = GetDbSet(new List<Analytic>());

    mockContext.Setup(m => m.Analytics).Returns(mockAnalyticsDbSet);
    mockContext.Setup(m => m.Analytics.AddRange(It.IsAny<IEnumerable<Analytic>>()))
      .Callback<IEnumerable<Analytic>>(items => captured.AddRange(items));
    mockContext.Setup(m => m.SaveChanges()).Returns(2);

    var sut = new V2Controller(mockContext.Object);
    var appId = Guid.NewGuid();
    var dtos = new List<AnalyticDto>
    {
      new("Event1", appId),
      new("Event2", appId)
    };

    var result = sut.AddAnalytics(dtos);

    Assert.That(result.IsSuccess, Is.True);
    Assert.That(result.Data, Is.EqualTo(2));
    Assert.That(captured, Has.Count.EqualTo(2));
    mockContext.Verify(m => m.SaveChanges(), Times.Once);
  }

  [Test]
  public void AddAnalytics_EmptyList_ReturnsZeroWithoutSaving()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var sut = new V2Controller(mockContext.Object);

    var result = sut.AddAnalytics([]);

    Assert.That(result.IsSuccess, Is.True);
    Assert.That(result.Data, Is.EqualTo(0));
    mockContext.Verify(m => m.SaveChanges(), Times.Never);
  }

  [Test]
  public void AddAnalytics_NullList_ReturnsFailure()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var sut = new V2Controller(mockContext.Object);

    var result = sut.AddAnalytics(null!);

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.Message, Does.Contain("ArgumentNullException"));
  }

  [Test]
  public void AddAnalytics_ContainsNullElement_ReturnsFailure()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var sut = new V2Controller(mockContext.Object);

    var result = sut.AddAnalytics([new AnalyticDto("Event1", Guid.NewGuid()), null!]);

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.Message, Does.Contain("ArgumentException"));
    mockContext.Verify(m => m.SaveChanges(), Times.Never);
  }

  [Test]
  public void AddAnalytics_ExceedsMaxBatchSize_ReturnsFailure()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var sut = new V2Controller(mockContext.Object);
    var dtos = Enumerable.Range(0, 501).Select(i => new AnalyticDto($"Event{i}", Guid.NewGuid())).ToList();

    var result = sut.AddAnalytics(dtos);

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.Message, Does.Contain("ArgumentException"));
    mockContext.Verify(m => m.SaveChanges(), Times.Never);
  }

  [Test]
  public void AddAnalytics_SaveFailure_ReturnsFailure()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Analytics).Returns(GetDbSet(new List<Analytic>()));
    mockContext.Setup(m => m.SaveChanges()).Throws(new InvalidOperationException("DB error"));
    var sut = new V2Controller(mockContext.Object);

    var result = sut.AddAnalytics([new AnalyticDto("Event1", Guid.NewGuid())]);

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(result.ErrorCode, Is.EqualTo(ErrorCode.UnknownError));
    Assert.That(result.Message, Does.Contain("InvalidOperationException"));
  }
}
