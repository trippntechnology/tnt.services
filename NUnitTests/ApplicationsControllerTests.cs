using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using TNT.Services.Models.Request;
using TNT.Services.Service.Data;
using TNT.Update.Service.Controllers;

namespace NUnitTests;

[ExcludeFromCodeCoverage]
public class ApplicationsControllerTests : ContextDependentTests
{
  [Test]
  public void GenerateCipherKeyAndIV_ValidSecret_ReturnsOkWithKeyAndIV()
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var sut = new ApplicationsController(mockContext.Object);

    var result = sut.GenerateCipherKeyAndIV(new GenerateCipherRequest { Secret = "my-secret" }) as OkObjectResult;
    Assert.That(result, Is.Not.Null);

    var json = System.Text.Json.JsonSerializer.Serialize(result!.Value);
    using var doc = System.Text.Json.JsonDocument.Parse(json);
    Assert.That(doc.RootElement.GetProperty("iv").GetString(), Is.Not.Null.And.Not.Empty);
    Assert.That(doc.RootElement.GetProperty("key").GetString(), Is.Not.Null.And.Not.Empty);
  }

  [TestCase(null)]
  [TestCase("")]
  [TestCase("   ")]
  public void GenerateCipherKeyAndIV_InvalidSecret_ReturnsBadRequest(string? secret)
  {
    var mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
    var sut = new ApplicationsController(mockContext.Object);

    var result = sut.GenerateCipherKeyAndIV(new GenerateCipherRequest { Secret = secret });
    Assert.That(result, Is.InstanceOf<BadRequestObjectResult>());
  }
}
