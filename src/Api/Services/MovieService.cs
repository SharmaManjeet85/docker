using Microsoft.Extensions.Caching.Hybrid;
using Api.Models;
using System.Text.Json.Serialization;
using System.Collections.Concurrent;

namespace Api.Services;

public class MovieService
{
    private readonly HttpClient _httpClient;
    private readonly HybridCache _cache;
    private readonly ILogger<MovieService> _logger;

    // Per-key locks: Each cache key gets its own SemaphoreSlim for independent concurrency control
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> _keyLocks = new();
    private const int LockTimeoutMs = 10000; // 10 second timeout
    private const int MaxConcurrentPerKey = 1; // 1 concurrent call per key (adjust as needed)

    public MovieService(HttpClient httpClient, HybridCache cache, ILogger<MovieService> logger)
    {
        _httpClient = httpClient;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// Gets or creates a SemaphoreSlim for the specified cache key.
    /// Allows independent concurrency control per cache key.
    /// </summary>
    private SemaphoreSlim GetKeyLock(string key)
    {
        return _keyLocks.GetOrAdd(key, _ => new SemaphoreSlim(MaxConcurrentPerKey));
    }

    public async Task<List<Movie>> GetMoviesAsync()
    {
        const string cacheKey = "movies:all";
        
        var cacheOptions = new HybridCacheEntryOptions
        {
            Expiration = TimeSpan.FromMinutes(5)
        };

        return await _cache.GetOrCreateAsync(
            cacheKey,
            async ct =>
            {
                // Get the lock for this specific cache key
                var keyLock = GetKeyLock(cacheKey);
                
                // Acquire key-level lock with timeout
                if (!await keyLock.WaitAsync(LockTimeoutMs, ct))
                {
                    _logger.LogWarning("Failed to acquire key lock for {CacheKey} within {Timeout}ms", 
                        cacheKey, LockTimeoutMs);
                    throw new TimeoutException($"Could not acquire lock for key '{cacheKey}' within {LockTimeoutMs}ms");
                }

                try
                {
                    _logger.LogInformation("Key lock acquired for {CacheKey}. Queue count: {QueueCount}", 
                        cacheKey, keyLock.CurrentCount);

                    var response = await _httpClient.GetFromJsonAsync<List<Show>>(
                        "https://api.tvmaze.com/shows",
                        ct);

                    _logger.LogInformation("Successfully fetched {MovieCount} shows from API for cache key {CacheKey}", 
                        response?.Count, cacheKey);

                    return response!.Take(20).Select(x => new Movie
                    {
                        Id = x.Id,
                        Title = x.Name,
                        Year = x.Premiered ?? "N/A"
                    }).ToList();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error fetching movies from external API for cache key {CacheKey}", cacheKey);
                    throw;
                }
                finally
                {
                    keyLock.Release();
                    _logger.LogInformation("Key lock released for {CacheKey}. Queue count: {QueueCount}", 
                        cacheKey, keyLock.CurrentCount);
                }
            },
            cacheOptions);
    }
}

public class Show
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("premiered")]
    public string? Premiered { get; set; }
}