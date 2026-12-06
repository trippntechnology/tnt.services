using System.Collections.Concurrent;
using System.Text.Json;
using TNT.Services.Models.Dto;

namespace TNT.Services.Client;

/// <summary>
/// Thread-safe, file-backed store-and-forward queue for unsent <see cref="AnalyticDto"/> events.
/// </summary>
public class AnalyticQueue
{
    /// <summary>
    /// Default maximum number of queued events retained on disk.
    /// </summary>
    public const int DefaultMaxQueueSize = 1000;

    private static readonly ConcurrentDictionary<string, object> _directoryLocks =
        new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    private readonly string _queueDirectory;
    private readonly int _maxQueueSize;
    private readonly object _syncLock;

    /// <summary>
    /// Initializes a new <see cref="AnalyticQueue"/> for the specified <paramref name="applicationId"/>.
    /// </summary>
    /// <param name="applicationId">The application identifier used to scope the queue directory.</param>
    /// <param name="baseDirectory">Optional base directory override; defaults to <see cref="Environment.SpecialFolder.LocalApplicationData"/>.</param>
    /// <param name="maxQueueSize">Maximum number of queued events to retain before dropping the oldest.</param>
    public AnalyticQueue(Guid applicationId, string? baseDirectory = null, int maxQueueSize = DefaultMaxQueueSize)
    {
        if (maxQueueSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxQueueSize), "Max queue size must be positive.");

        var root = string.IsNullOrWhiteSpace(baseDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TNT.Services", "AnalyticsQueue")
            : baseDirectory;

        _queueDirectory = Path.GetFullPath(Path.Combine(root, applicationId.ToString()))
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        _maxQueueSize = maxQueueSize;
        _syncLock = _directoryLocks.GetOrAdd(_queueDirectory, _ => new object());
    }

    internal object SyncRoot => _syncLock;

    /// <summary>
    /// Gets the number of queued event files currently on disk.
    /// </summary>
    public int Count
    {
        get
        {
            lock (_syncLock)
            {
                if (!Directory.Exists(_queueDirectory)) return 0;
                return Directory.GetFiles(_queueDirectory, "*.json").Length;
            }
        }
    }

    /// <summary>
    /// Persists an <see cref="AnalyticDto"/> to the local queue directory, dropping the oldest files if the cap is exceeded.
    /// </summary>
    public void Enqueue(AnalyticDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        lock (_syncLock)
        {
            Directory.CreateDirectory(_queueDirectory);

            var fileName = $"{dto.Timestamp.UtcDateTime:yyyyMMddHHmmssfff}_{Guid.NewGuid():N}.json";
            var finalPath = Path.Combine(_queueDirectory, fileName);
            var tempPath = $"{finalPath}.tmp";

            var json = JsonSerializer.Serialize(dto);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, finalPath, overwrite: true);

            EnforceRetentionCap();
        }
    }

    /// <summary>
    /// Reads all queued events in chronological order along with their file paths.
    /// </summary>
    internal List<(string FilePath, AnalyticDto Dto)> PeekAll()
    {
        lock (_syncLock)
        {
            if (!Directory.Exists(_queueDirectory))
            {
                return [];
            }

            var files = Directory.GetFiles(_queueDirectory, "*.json")
                .OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal)
                .ToList();

            var items = new List<(string FilePath, AnalyticDto Dto)>(files.Count);
            foreach (var file in files)
            {
                try
                {
                    var json = File.ReadAllText(file);
                    var dto = JsonSerializer.Deserialize<AnalyticDto>(json);
                    if (dto != null)
                    {
                        items.Add((file, dto));
                    }
                    else
                    {
                        File.Delete(file);
                    }
                }
                catch (FileNotFoundException)
                {
                    // File was removed externally between GetFiles and ReadAllText
                }
                catch (JsonException)
                {
                    // Remove corrupt queue file so it does not block subsequent flushes
                    File.Delete(file);
                }
            }

            return items;
        }
    }

    /// <summary>
    /// Deletes the specified queue files after successful delivery.
    /// </summary>
    internal void RemoveFiles(IEnumerable<string> filePaths)
    {
        lock (_syncLock)
        {
            foreach (var path in filePaths)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }
    }

    private void EnforceRetentionCap()
    {
        var files = Directory.GetFiles(_queueDirectory, "*.json")
            .OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal)
            .ToList();

        var excess = files.Count - _maxQueueSize;
        for (int i = 0; i < excess; i++)
        {
            File.Delete(files[i]);
        }
    }
}
