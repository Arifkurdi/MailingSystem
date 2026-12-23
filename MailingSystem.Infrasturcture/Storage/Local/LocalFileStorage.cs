using MailingSystem.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace MailingSystem.Infrastructure.Storage;

public sealed class LocalFileStorage(AttachmentStorageOptions options, ILogger<LocalFileStorage> logger) : IFileStorage
{
    public async Task SaveAsync(string storageKey, Stream content, CancellationToken cancellationToken = default)
    {
        var path = GetPath(storageKey);
        var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        try
        {
            await content.CopyToAsync(output, cancellationToken);
            await output.DisposeAsync();
        }
        catch
        {
            try { await output.DisposeAsync(); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(error, "Could not close incomplete attachment {StorageKey}", storageKey);
            }
            try { File.Delete(path); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(error, "Could not remove incomplete attachment {StorageKey}", storageKey);
            }
            throw;
        }
    }

    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Stream stream = new FileStream(GetPath(storageKey), FileMode.Open, FileAccess.Read,
            FileShare.Read | FileShare.Delete, 81920, useAsync: true);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = GetPath(storageKey);
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(error, "Could not remove unreferenced attachment {StorageKey}", storageKey);
        }
        return Task.CompletedTask;
    }

    private static bool IsStorageKey(string value) =>
        Guid.TryParseExact(value, "N", out var id) && id != Guid.Empty && value == id.ToString("N");

    private string GetPath(string storageKey)
    {
        if (!IsStorageKey(storageKey))
            throw new ArgumentException("Invalid attachment storage key.", nameof(storageKey));
        return Path.Combine(options.RootPath, storageKey);
    }
}
