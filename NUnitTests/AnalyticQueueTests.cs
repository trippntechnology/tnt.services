using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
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

  [TestCase(0)]
  [TestCase(-1)]
  public void Constructor_NonPositiveMaxQueueSize_ThrowsArgumentOutOfRangeException(int maxQueueSize)
  {
    Assert.Throws<ArgumentOutOfRangeException>(() => new AnalyticQueue(Guid.NewGuid(), _tempDir, maxQueueSize));
  }

  [Test]
  public void FlushQueuedAnalytics_CorruptAndNullFiles_CleansUpSafely()
  {
    var appId = Guid.NewGuid();
    var queueDir = Path.Combine(_tempDir, appId.ToString());
    Directory.CreateDirectory(queueDir);
    File.WriteAllText(Path.Combine(queueDir, "20260101000000001_corrupt.json"), "{not valid json");
    File.WriteAllText(Path.Combine(queueDir, "20260101000000002_null.json"), "null");

    var client = new AuthenticatedClient(new Uri("http://127.0.0.1:1/api"), new JWT("h.p.s"), _tempDir);
    var result = client.FlushQueuedAnalytics(appId);

    Assert.That(result.IsSuccess, Is.True);
    Assert.That(result.Data, Is.EqualTo(0));
    Assert.That(new AnalyticQueue(appId, _tempDir).Count, Is.EqualTo(0));
  }

  [Test]
  public void FlushQueuedAnalytics_MultiBatch_SendsAllAndDeletesFiles()
  {
    var appId = Guid.NewGuid();
    var queue = new AnalyticQueue(appId, _tempDir);
    for (int i = 0; i < 105; i++)
    {
      queue.Enqueue(new AnalyticDto($"Event{i}", appId) { Timestamp = DateTimeOffset.UtcNow.AddMilliseconds(i) });
    }

    var batchSizes = new List<int>();
    RunWithLocalServer(
      ctx =>
      {
        using var reader = new StreamReader(ctx.Request.InputStream);
        var body = reader.ReadToEnd();
        var items = JsonSerializer.Deserialize<List<AnalyticDto>>(body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        batchSizes.Add(items?.Count ?? 0);
        return JsonSerializer.Serialize(new DtoResponse<int>(items?.Count ?? 0));
      },
      baseUri =>
      {
        var client = new AuthenticatedClient(baseUri, new JWT("h.p.s"), _tempDir);
        var result = client.FlushQueuedAnalytics(appId);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data, Is.EqualTo(105));
        Assert.That(queue.Count, Is.EqualTo(0));
        Assert.That(batchSizes, Is.EqualTo(new[] { 100, 5 }));
      });
  }

  [Test]
  public void AddAnalytic_WhenReachable_AutoFlushesQueuedEvents()
  {
    var appId = Guid.NewGuid();
    var queue = new AnalyticQueue(appId, _tempDir);
    queue.Enqueue(new AnalyticDto("QueuedEvent", appId));

    var paths = new List<string>();
    RunWithLocalServer(
      ctx =>
      {
        paths.Add(ctx.Request.Url!.AbsolutePath);
        return JsonSerializer.Serialize(new DtoResponse<int>(1));
      },
      baseUri =>
      {
        var client = new AuthenticatedClient(baseUri, new JWT("h.p.s"), _tempDir);
        var result = client.AddAnalytic(new AnalyticDto("LiveEvent", appId));

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(queue.Count, Is.EqualTo(0));
        Assert.That(paths, Is.EqualTo(new[] { "/api/v2/AddAnalytic", "/api/v2/AddAnalytics" }));
      });
  }

  [Test]
  public async Task ConcurrentFlush_AcrossSeparateInstances_NoDuplicatesOrFileNotFound()
  {
    var appId = Guid.NewGuid();
    var queue = new AnalyticQueue(appId, _tempDir);
    for (int i = 0; i < 25; i++)
    {
      queue.Enqueue(new AnalyticDto($"Event{i}", appId) { Timestamp = DateTimeOffset.UtcNow.AddMilliseconds(i) });
    }

    var deliveredEvents = new System.Collections.Concurrent.ConcurrentBag<string>();
    RunWithLocalServer(
      ctx =>
      {
        using var reader = new StreamReader(ctx.Request.InputStream);
        var body = reader.ReadToEnd();
        var items = JsonSerializer.Deserialize<List<AnalyticDto>>(body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        foreach (var item in items)
        {
          deliveredEvents.Add(item.EventType);
        }
        return JsonSerializer.Serialize(new DtoResponse<int>(items.Count));
      },
      baseUri =>
      {
        var tasks = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
          var client = new AuthenticatedClient(baseUri, new JWT("h.p.s"), _tempDir);
          return client.FlushQueuedAnalytics(appId);
        })).ToArray();

        Task.WaitAll(tasks);

        Assert.That(tasks.All(t => t.Result.IsSuccess), Is.True);
        Assert.That(queue.Count, Is.EqualTo(0));
        Assert.That(deliveredEvents, Has.Count.EqualTo(25));
      });

    await Task.CompletedTask;
  }

  private static void RunWithLocalServer(Func<HttpListenerContext, string> handler, Action<Uri> testAction)
  {
    var listenerTcp = new TcpListener(IPAddress.Loopback, 0);
    listenerTcp.Start();
    int port = ((IPEndPoint)listenerTcp.LocalEndpoint).Port;
    listenerTcp.Stop();

    using var listener = new HttpListener();
    listener.Prefixes.Add($"http://127.0.0.1:{port}/api/");
    listener.Start();

    var serverTask = Task.Run(() =>
    {
      while (listener.IsListening)
      {
        try
        {
          var ctx = listener.GetContext();
          var responseJson = handler(ctx);
          var bytes = Encoding.UTF8.GetBytes(responseJson);
          ctx.Response.StatusCode = 200;
          ctx.Response.ContentType = "application/json";
          ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
          ctx.Response.Close();
        }
        catch (HttpListenerException)
        {
          break;
        }
      }
    });

    try
    {
      testAction(new Uri($"http://127.0.0.1:{port}/api"));
    }
    finally
    {
      listener.Stop();
      serverTask.Wait(TimeSpan.FromSeconds(2));
    }
  }
}
