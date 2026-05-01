# Hybrid Cache Demo

A .NET 8.0 ASP.NET Core API demonstrating hybrid caching with Redis using Docker Compose.

## Current Implementation

### Architecture
- **API**: ASP.NET Core 8.0 Web API
- **Cache**: Hybrid Cache (L1 in-memory + L2 Redis)
- **External Data**: TVMaze API (shows endpoint)
- **Containerization**: Docker & Docker Compose

### Recent Fixes Applied

1. **Target Framework Update**
   - Changed from `.NET 11.0` to `.NET 8.0` to match SDK availability
   - Updated `Api.csproj` target framework

2. **Dockerfile Optimization**
   - Fixed COPY paths to correctly include subdirectories (Services, Endpoints, Extensions)
   - Explicit project file publishing to avoid `.sln` file conflicts
   - Multi-stage build for optimized image size

3. **Port Conflicts Resolution**
   - Changed Redis port from `6379` to `6380` on host
   - Maintains internal container communication on port `6379`

4. **JSON Deserialization**
   - Created `Show` DTO class with `[JsonPropertyName]` attributes
   - Separates external API contract from internal `Movie` domain model
   - Proper type-safe deserialization instead of dynamic

5. **Dependency Management**
   - Added `Microsoft.Extensions.Caching.Hybrid` NuGet package
   - Proper hybrid cache configuration with Redis backend

### Current Concurrency Control
- **Global Semaphore**: Limits concurrent external API calls to 3 (prevents API throttling)
- **Cache Expiration**: 5-minute TTL on cached results

### Endpoints
```
GET /movies        - Returns 20 cached movies from TVMaze
GET /              - Health check endpoint
```

## Proposed Enhancements

### 1. Advanced Concurrency & Resilience
```csharp
// Implement Polly for retry policies with exponential backoff
var policy = Policy
    .Handle<HttpRequestException>()
    .Or<TimeoutException>()
    .WaitAndRetryAsync(
        retryCount: 3,
        sleepDurationProvider: attempt => 
            TimeSpan.FromSeconds(Math.Pow(2, attempt)),
        onRetry: (outcome, duration) => 
            _logger.LogWarning($"Retry after {duration.TotalSeconds}s"));

// Circuit breaker to prevent cascading failures
var circuitBreaker = Policy
    .Handle<HttpRequestException>()
    .CircuitBreakerAsync(
        handledEventsAllowedBeforeBreaking: 5,
        durationOfBreak: TimeSpan.FromSeconds(30));

// Combine policies
var policyWrap = Policy.WrapAsync(policy, circuitBreaker);
```

### 2. Structured Logging
```csharp
// Add Serilog for structured logging
services.AddSerilog(config => 
    config
        .WriteTo.Console(new CompactJsonFormatter())
        .Enrich.FromLogContext()
        .MinimumLevel.Information());

// Log cache operations
_logger.LogInformation("Cache miss for key {CacheKey}, fetching from API", "movies:all");
_logger.LogInformation("Cache hit for key {CacheKey}", "movies:all");
_logger.LogError(ex, "Failed to fetch movies after {RetryCount} retries", retryCount);
```

### 3. Per-Key Concurrency Control
```csharp
// Replace global semaphore with per-key tracking
private static readonly ConcurrentDictionary<string, SemaphoreSlim> _keyLocks =
    new();

private SemaphoreSlim GetKeyLock(string key)
{
    return _keyLocks.GetOrAdd(key, _ => new SemaphoreSlim(1));
}

// Allows different keys to be fetched concurrently
var keyLock = GetKeyLock(cacheKey);
await keyLock.WaitAsync(ct);
```

### 4. Request Timeout & Cancellation
```csharp
var cts = new CancellationTokenSource(timeout: TimeSpan.FromSeconds(10));
var response = await _httpClient.GetFromJsonAsync<List<Show>>(
    url,
    cts.Token);
```

### 5. Health Check Endpoint
```csharp
services.AddHealthChecks()
    .AddRedis("redis:6379")
    .AddUrlGroup(new Uri("https://api.tvmaze.com/shows"), name: "tvmaze");

app.MapHealthChecks("/health");
```

### 6. Metrics & Monitoring
```csharp
// Add OpenTelemetry instrumentation
services.AddOpenTelemetry()
    .WithTracing(builder => builder
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRedisInstrumentation())
    .WithMetrics(builder => builder
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation());
```

### 7. Docker Improvements
```dockerfile
# Use development image for debugging
RUN dotnet publish "Api.csproj" -c Debug -o /app/publish

# Expose debug port in docker-compose.yml
ports:
  - "5000:8080"
  - "4024:4024"  # Debugger port
```

## Installation & Running

### Prerequisites
- Docker & Docker Compose
- .NET 8.0 SDK (for local development)

### Run with Docker
```bash
cd docker
docker-compose up --build
```

### Access
- API: `http://localhost:5000/movies`
- Redis: `localhost:6380`

### Local Development
```bash
cd src/Api
dotnet restore
dotnet run
```

## Project Structure
```
HybridCacheDemo/
├── docker/
│   ├── Dockerfile
│   └── docker-compose.yml
├── src/
│   ├── Api/
│   │   ├── Endpoints/
│   │   │   └── MovieEndpoints.cs
│   │   ├── Extensions/
│   │   │   └── ServiceExtensions.cs
│   │   ├── Models/
│   │   │   └── Movie.cs
│   │   ├── Services/
│   │   │   └── MovieService.cs
│   │   ├── Program.cs
│   │   └── Api.csproj
│   └── src.slnx
└── README.md
```

## Configuration
### appsettings.json
```json
{
  "Redis": {
    "Connection": "redis:6379"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information"
    }
  }
}
```

## Next Steps
1. Implement Polly resilience policies
2. Add Serilog structured logging
3. Switch to per-key concurrency control
4. Implement health check endpoints
5. Add OpenTelemetry instrumentation
6. Enable remote debugging in Docker
