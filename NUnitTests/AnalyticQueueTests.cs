using System.Diagnostics.CodeAnalysis;
using TNT.Services.Client;
using TNT.Services.Models;
using TNT.Services.Models.Dto;

namespace NUnitTests;

[ExcludeFromCodeCoverage]
public class AnalyticQueueTests
{
  private string _tempDir = string.Empty;

  [SetUp]
  public void SetUp()
  {
    _tempDir = Path.Combine(Path.GetTempPath(), $"tnt_analytics_test_{Guid.NewGuid():N}");
  }

  [TearDown]
  public void TearDown()
  {
    if (Directory.Exists(_tempDir))
    {
      Directory.Delete(_tempDir, recursive: true);
    }
  }

  [Test]
  public void Enqueue_RespectsMaxQueueSize_DropsOldest()
  {
    var appId = Guid.NewGuid();
    var queue = new AnalyticQueue(appId, _tempDir, maxQueueSize: 3);

    for (int i = 0; i < 5; i++)
    {
      var dto = new AnalyticDto($"Event{i}", appId)
      {
        Timestamp = DateTimeOffset.UtcNow.AddSeconds(i)
      };
      queue.Enqueue(dto);
    }

    Assert.That(queue.Count, Is.EqualTo(3));

    var remainingEvents = Directory.GetFiles(Path.Combine(_tempDir, appId.ToString()), "*.json")
      .OrderBy(Path.GetFileName, StringComparer.Ordinal)
      .Select(f => System.Text.Json.JsonSerializer.Deserialize<AnalyticDto>(File.ReadAllText(f))!.EventType)
      .ToList();

    Assert.That(remainingEvents, Is.EqualTo(new[] { "Event2", "Event3", "Event4" }));
  }

  [Test]
  public void AddAnalytic_WhenUnreachable_QueuesEventWhenEnabled()
  {
    var appId = Guid.NewGuid();
    var client = new AuthenticatedClient(new Uri("http://127.0.0.1:1/api"), new JWT("h.p.s"), _tempDir);
    var dto = new AnalyticDto("OfflineEvent", appId, Guid.NewGuid());

    var response = client.AddAnalytic(dto, queueOnFailure: true);

    Assert.That(response.IsSuccess, Is.False);
    Assert.That(new AnalyticQueue(appId, _tempDir).Count, Is.EqualTo(1));
  }

  [Test]
  public void AddAnalytic_WhenUnreachable_DoesNotQueueWhenDisabled()
  {
    var appId = Guid.NewGuid();
    var client = new AuthenticatedClient(new Uri("http://127.0.0.1:1/api"), new JWT("h.p.s"), _tempDir);
    var dto = new AnalyticDto("OfflineEvent", appId);

    var response = client.AddAnalytic(dto, queueOnFailure: false);

    Assert.That(response.IsSuccess, Is.False);
    Assert.That(new AnalyticQueue(appId, _tempDir).Count, Is.EqualTo(0));
  }

  [Test]
  public void FlushQueuedAnalytics_WhenUnreachable_RetainsQueuedEvents()
  {
    var appId = Guid.NewGuid();
    var queue = new AnalyticQueue(appId, _tempDir);
    queue.Enqueue(new AnalyticDto("Event1", appId));
    queue.Enqueue(new AnalyticDto("Event2", appId));

    var client = new AuthenticatedClient(new Uri("http://127.0.0.1:1/api"), new JWT("h.p.s"), _tempDir);
    var result = client.FlushQueuedAnalytics(appId);

    Assert.That(result.IsSuccess, Is.False);
    Assert.That(queue.Count, Is.EqualTo(2));
  }
}
