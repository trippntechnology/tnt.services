using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using TNT.Cryptography;
using TNT.Services.Client;
using TNT.Services.Models;
using TNT.Services.Models.Request;
using TNT.Services.Service.Controllers;
using TNT.Services.Service.Data;
using TNT.Services.Service.Models.Entities;

namespace NUnitTests;

[ExcludeFromCodeCoverage]
public class LicenseKeyTests : ContextDependentTests
{
  private (LicenseesController controller, Mock<ApplicationDbContext> mockContext) CreateController(List<Application> applications, List<Licensee> licensees)
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    mockContext.Setup(m => m.Application).Returns(GetDbSet(applications));
    mockContext.Setup(m => m.Licensee).Returns(GetDbSet(licensees));
    var mockLogger = new Mock<ILogger<LicenseesController>>();
    return (new LicenseesController(mockContext.Object, mockLogger.Object), mockContext);
  }

  [TestCase(false)]
  [TestCase(true)]
  public void GenerateLicenseKey_Valid_RoundTripsWithClientDecrypt(bool formatWithTags)
  {
    var cipherKey = CipherKey.Create("Secret").EncodedValue;
    var cipherIV = InitializationVector.Create().Value;
    var app = new Application
    {
      ID = Guid.NewGuid(),
      Name = "TestApp",
      Secret = "Secret",
      CipherKey = cipherKey,
      CipherIV = cipherIV
    };
    var licensee = new Licensee
    {
      ID = Guid.NewGuid(),
      Name = "TestLicensee",
      ApplicationId = app.ID,
      ValidUntil = DateTimeOffset.UtcNow.AddMonths(1)
    };

    var (sut, mockContext) = CreateController([app], [licensee]);
    var request = new GenerateLicenseKeyRequest
    {
      LicenseeId = licensee.ID,
      ServiceUrl = "https://example.com/api",
      FormatWithTags = formatWithTags
    };

    var actionResult = sut.GenerateLicenseKey(request) as OkObjectResult;
    Assert.That(actionResult, Is.Not.Null);

    var json = System.Text.Json.JsonSerializer.Serialize(actionResult!.Value);
    using var doc = System.Text.Json.JsonDocument.Parse(json);
    var encryptedKey = doc.RootElement.GetProperty("licenseKey").GetString();

    Assert.That(encryptedKey, Is.Not.Null.And.Not.Empty);
    Assert.That(licensee.LicenseKey, Is.EqualTo(encryptedKey));
    mockContext.Verify(m => m.SaveChanges(), Times.Once);
    if (formatWithTags)
    {
      Assert.That(encryptedKey, Does.StartWith("--- BEGIN ---"));
    }
    else
    {
      Assert.That(encryptedKey, Does.Not.StartWith("--- BEGIN ---"));
    }

    LicenseKey decrypted = LicenseKeyHelper.Decrypt(encryptedKey!, cipherKey, cipherIV);
    Assert.That(decrypted.ApplicationId, Is.EqualTo(app.ID));
    Assert.That(decrypted.ApplicationSecret, Is.EqualTo(app.Secret));
    Assert.That(decrypted.LicenseeId, Is.EqualTo(licensee.ID));
    Assert.That(decrypted.ServiceUrl, Is.EqualTo("https://example.com/api"));
  }

  [Test]
  public void GenerateLicenseKey_MissingCipherCredentials_ReturnsBadRequest()
  {
    var app = new Application
    {
      ID = Guid.NewGuid(),
      Name = "TestApp",
      Secret = "Secret"
    };
    var licensee = new Licensee
    {
      ID = Guid.NewGuid(),
      Name = "TestLicensee",
      ApplicationId = app.ID,
      ValidUntil = DateTimeOffset.UtcNow.AddMonths(1)
    };

    var (sut, _) = CreateController([app], [licensee]);
    var request = new GenerateLicenseKeyRequest
    {
      LicenseeId = licensee.ID,
      ServiceUrl = "https://example.com/api"
    };

    var result = sut.GenerateLicenseKey(request);
    Assert.That(result, Is.InstanceOf<BadRequestObjectResult>());
  }

  [Test]
  public void GenerateLicenseKey_LicenseeNotFound_ReturnsNotFound()
  {
    var (sut, _) = CreateController(Applications, Licensees);
    var request = new GenerateLicenseKeyRequest
    {
      LicenseeId = Guid.NewGuid(),
      ServiceUrl = "https://example.com/api"
    };

    var result = sut.GenerateLicenseKey(request);
    Assert.That(result, Is.InstanceOf<NotFoundObjectResult>());
  }

  [Test]
  public void GenerateLicenseKey_EmptyId_ReturnsBadRequest()
  {
    var (sut, _) = CreateController(Applications, Licensees);
    var result = sut.GenerateLicenseKey(new GenerateLicenseKeyRequest { LicenseeId = Guid.Empty, ServiceUrl = "https://example.com/api" });
    Assert.That(result, Is.InstanceOf<BadRequestObjectResult>());
  }

  [Test]
  public void GenerateLicenseKey_ApplicationNotFound_ReturnsNotFound()
  {
    var licensee = new Licensee
    {
      ID = Guid.NewGuid(),
      Name = "Orphan",
      ApplicationId = Guid.NewGuid(),
      ValidUntil = DateTimeOffset.UtcNow.AddMonths(1)
    };
    var (sut, _) = CreateController(Applications, [licensee]);
    var result = sut.GenerateLicenseKey(new GenerateLicenseKeyRequest { LicenseeId = licensee.ID, ServiceUrl = "https://example.com/api" });
    Assert.That(result, Is.InstanceOf<NotFoundObjectResult>());
  }

  [TestCase("not-a-url")]
  [TestCase("ftp://example.com/api")]
  public void GenerateLicenseKey_InvalidServiceUrl_ReturnsBadRequest(string serviceUrl)
  {
    var app = new Application
    {
      ID = Guid.NewGuid(),
      Name = "TestApp",
      Secret = "Secret",
      CipherKey = CipherKey.Create("Secret").EncodedValue,
      CipherIV = InitializationVector.Create().Value
    };
    var licensee = new Licensee { ID = Guid.NewGuid(), Name = "Test", ApplicationId = app.ID };
    var (sut, _) = CreateController([app], [licensee]);

    var result = sut.GenerateLicenseKey(new GenerateLicenseKeyRequest { LicenseeId = licensee.ID, ServiceUrl = serviceUrl });
    Assert.That(result, Is.InstanceOf<BadRequestObjectResult>());
  }

  [Test]
  public void GenerateLicenseKey_InvalidCipherCredentials_ReturnsBadRequest()
  {
    var app = new Application
    {
      ID = Guid.NewGuid(),
      Name = "TestApp",
      Secret = "Secret",
      CipherKey = "not-base64!!!",
      CipherIV = "not-base64!!!"
    };
    var licensee = new Licensee { ID = Guid.NewGuid(), Name = "Test", ApplicationId = app.ID };
    var (sut, _) = CreateController([app], [licensee]);

    var result = sut.GenerateLicenseKey(new GenerateLicenseKeyRequest { LicenseeId = licensee.ID, ServiceUrl = "https://example.com/api" });
    Assert.That(result, Is.InstanceOf<BadRequestObjectResult>());
  }

  [Test]
  public void UpdateLicensee_Valid_UpdatesNameAndValidUntilAndSaves()
  {
    var licensee = new Licensee { ID = Guid.NewGuid(), Name = "OldName", ApplicationId = Guid.NewGuid(), ValidUntil = DateTimeOffset.UtcNow };
    var (sut, mockContext) = CreateController(Applications, [licensee]);
    var newDate = new DateTimeOffset(2027, 12, 31, 0, 0, 0, TimeSpan.Zero);

    var result = sut.UpdateLicensee(new UpdateLicenseeRequest { LicenseeId = licensee.ID, Name = " NewName ", ValidUntil = newDate });

    Assert.That(result, Is.InstanceOf<OkResult>());
    Assert.That(licensee.Name, Is.EqualTo("NewName"));
    Assert.That(licensee.ValidUntil, Is.EqualTo(newDate));
    mockContext.Verify(m => m.SaveChanges(), Times.Once);
  }

  [Test]
  public void UpdateLicensee_EmptyId_ReturnsBadRequest()
  {
    var (sut, _) = CreateController(Applications, Licensees);
    var result = sut.UpdateLicensee(new UpdateLicenseeRequest { LicenseeId = Guid.Empty, Name = "Name", ValidUntil = DateTimeOffset.UtcNow });
    Assert.That(result, Is.InstanceOf<BadRequestObjectResult>());
  }

  [TestCase(null)]
  [TestCase("")]
  [TestCase("   ")]
  public void UpdateLicensee_EmptyName_ReturnsBadRequest(string? name)
  {
    var (sut, _) = CreateController(Applications, Licensees);
    var result = sut.UpdateLicensee(new UpdateLicenseeRequest { LicenseeId = Guid.NewGuid(), Name = name, ValidUntil = DateTimeOffset.UtcNow });
    Assert.That(result, Is.InstanceOf<BadRequestObjectResult>());
  }

  [Test]
  public void UpdateLicensee_NotFound_ReturnsNotFound()
  {
    var (sut, _) = CreateController(Applications, Licensees);
    var result = sut.UpdateLicensee(new UpdateLicenseeRequest { LicenseeId = Guid.NewGuid(), Name = "Name", ValidUntil = DateTimeOffset.UtcNow });
    Assert.That(result, Is.InstanceOf<NotFoundObjectResult>());
  }

  [TestCase("", "key", "iv")]
  [TestCase("enc", "", "iv")]
  [TestCase("enc", "key", "")]
  public void Decrypt_InvalidArguments_ThrowsArgumentException(string enc, string key, string iv)
  {
    Assert.Throws<ArgumentException>(() => LicenseKeyHelper.Decrypt(enc, key, iv));
  }

  [Test]
  public void Decrypt_InvalidBase64_ThrowsFormatException()
  {
    var key = CipherKey.Create("Secret").EncodedValue;
    var iv = InitializationVector.Create().Value;
    Assert.Throws<FormatException>(() => LicenseKeyHelper.Decrypt("not-valid-base64!!!", key, iv));
  }

  [Test]
  public void Decrypt_WrongKey_ThrowsCryptographicException()
  {
    var key1 = CipherKey.Create("Secret1").EncodedValue;
    var key2 = CipherKey.Create("Secret2").EncodedValue;
    var iv = InitializationVector.Create().Value;
    var cipher = new SymmetricCipher(new CipherAttributes(new CipherKey(key1), new InitializationVector(iv)));
    var encrypted = Convert.ToBase64String(cipher.Encrypt(System.Text.Encoding.UTF8.GetBytes("{\"ServiceUrl\":\"https://example.com\"}")));

    Assert.Throws<System.Security.Cryptography.CryptographicException>(() => LicenseKeyHelper.Decrypt(encrypted, key2, iv));
  }

  [Test]
  public void GetLicenseeInfo_InvalidInputs_ThrowsArgumentException()
  {
    Assert.Throws<ArgumentException>(() => LicenseKeyHelper.GetLicenseeInfo(new LicenseKey { ServiceUrl = "not-a-url" }, "secret"));
    Assert.Throws<ArgumentException>(() => LicenseKeyHelper.GetLicenseeInfo(new LicenseKey { ServiceUrl = "https://example.com/api" }, ""));
  }
}
