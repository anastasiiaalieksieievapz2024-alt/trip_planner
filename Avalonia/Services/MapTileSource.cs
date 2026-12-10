using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace TripPlanner.Avalonia.Services;

internal sealed class MapTileSource
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly SemaphoreSlim Downloads = new(4);
    private static readonly string Cache = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TripPlanner", "MapTiles");

    static MapTileSource() => Http.DefaultRequestHeaders.UserAgent.ParseAdd(
        "TripPlanner-Avalonia/1.0 (+https://github.com/anastasiiaalieksieievapz2024-alt/trip_planner)");

    public static async Task<byte[]?> GetAsync(int zoom, int x, int y, CancellationToken cancellationToken)
    {
        var path = Path.Combine(Cache, zoom.ToString(), x.ToString(), y + ".png");
        var cached = await ReadCacheAsync(path, cancellationToken);
        if (cached is not null && cached.Value.Expires > DateTimeOffset.UtcNow)
        {
            return cached.Value.Data;
        }

        await Downloads.WaitAsync(cancellationToken);
        try
        {
            using var response = await Http.GetAsync($"https://tile.openstreetmap.org/{zoom}/{x}/{y}.png", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return cached?.Data;
            }

            var data = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var cacheControl = response.Headers.CacheControl;
            if (cacheControl is not { NoStore: true })
            {
                var expires = cacheControl is { NoCache: true } ? DateTimeOffset.UtcNow
                    : cacheControl?.MaxAge is { } maxAge ? DateTimeOffset.UtcNow + maxAge - (response.Headers.Age ?? TimeSpan.Zero)
                    : response.Content.Headers.Expires ?? DateTimeOffset.UtcNow.AddDays(7);
                await WriteCacheAsync(path, data, expires, cancellationToken);
            }
            return data;
        }
        catch (HttpRequestException)
        {
            return cached?.Data;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return cached?.Data;
        }
        finally
        {
            Downloads.Release();
        }
    }

    private static async Task<(byte[] Data, DateTimeOffset Expires)?> ReadCacheAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
            return (bytes, File.GetLastWriteTimeUtc(path));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static async Task WriteCacheAsync(string path, byte[] data, DateTimeOffset expires, CancellationToken cancellationToken)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(temporary, data, cancellationToken);
            File.SetLastWriteTimeUtc(temporary, expires.UtcDateTime);
            File.Move(temporary, path, true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The current map can still use the tile when the disk cache is unavailable.
        }
        finally
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
