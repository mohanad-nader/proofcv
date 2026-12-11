using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace ProofCV.Infrastructure.Files;

// ======[ LocalFileStorage ]=========
// {Storage:Root}/{container}/{yyyy}/{MM}/{guid}{ext}. Outside wwwroot, random names, traversal refused.
public sealed partial class LocalFileStorage : IFileStorage
{
    private readonly string _root;
    private readonly IClock _clock;

    public LocalFileStorage(IConfiguration cfg, IHostEnvironment env, IClock clock)
    {
        var configured = cfg["Storage:Root"];
        if (string.IsNullOrWhiteSpace(configured)) configured = Path.Combine("App_Data", "uploads");
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.IsPathRooted(configured) ? configured : Path.Combine(env.ContentRootPath, configured)));
        _clock = clock;
    }

    [GeneratedRegex("^[a-z0-9_-]{1,40}$")] private static partial Regex ContainerRx();
    [GeneratedRegex("^\\.[a-z0-9]{1,8}$")] private static partial Regex ExtRx();

    public async Task<StoredFile> SaveAsync(Stream content, string originalName, string contentType, string container, CancellationToken ct = default)
    {
        if (!ContainerRx().IsMatch(container ?? "")) throw new ArgumentException("Invalid container name.", nameof(container));
        var name = CleanName(originalName);
        var ext = Path.GetExtension(name).ToLowerInvariant();
        if (!ExtRx().IsMatch(ext)) ext = "";

        var now = _clock.UtcNow;
        var relative = Path.Combine(container!, now.ToString("yyyy"), now.ToString("MM"), Guid.NewGuid().ToString("N") + ext);
        var full = Resolve(relative) ?? throw new InvalidOperationException("Resolved path escaped the storage root.");
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long size = 0;
        await using (var fs = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            var buffer = new byte[81920]; int read;
            while ((read = await content.ReadAsync(buffer, ct)) > 0)
            {
                hash.AppendData(buffer, 0, read);
                await fs.WriteAsync(buffer.AsMemory(0, read), ct);
                size += read;
            }
        }
        return new StoredFile(relative.Replace('\\', '/'), name, contentType, size, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
    }

    public Task<Stream?> OpenReadAsync(string storedPath, CancellationToken ct = default)
    {
        var full = Resolve(storedPath);
        if (full is null || !File.Exists(full)) return Task.FromResult<Stream?>(null);
        return Task.FromResult<Stream?>(new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));
    }

    public Task DeleteAsync(string storedPath, CancellationToken ct = default)
    {
        var full = Resolve(storedPath);
        if (full is not null && File.Exists(full)) File.Delete(full);
        return Task.CompletedTask;
    }

    // Returns null when the path would leave the root (path traversal)
    private string? Resolve(string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative)) return null;
        var full = Path.GetFullPath(Path.Combine(_root, relative));
        return full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? full : null;
    }

    private static string CleanName(string? original)
    {
        var name = Path.GetFileName((original ?? "file").Replace('\\', '/'));
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c.ToString(), "");
        if (name.Length > 200) name = name[^200..];
        return string.IsNullOrWhiteSpace(name) ? "file" : name;
    }
}
