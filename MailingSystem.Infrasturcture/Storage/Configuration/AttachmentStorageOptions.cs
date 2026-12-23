namespace MailingSystem.Infrastructure.Storage;

public sealed class AttachmentStorageOptions
{
    public string RootPath { get; set; } = "App_Data/Attachments";
    public long MaxFileSizeBytes { get; set; } = 20 * 1024 * 1024;
    public int MaxAttachmentsPerMail { get; set; } = 10;
    public long MaxTotalSizeBytes { get; set; } = 100 * 1024 * 1024;

    public long RequestSizeLimit => MaxFileSizeBytes + 64 * 1024;

    public void ResolveAndValidate(string contentRoot, string webRoot)
    {
        if (string.IsNullOrWhiteSpace(RootPath) || MaxFileSizeBytes <= 0 ||
            MaxFileSizeBytes > long.MaxValue - 64 * 1024 || MaxAttachmentsPerMail <= 0 ||
            MaxTotalSizeBytes < MaxFileSizeBytes)
            throw new InvalidOperationException("Invalid AttachmentStorage configuration.");

        var configuredPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(RootPath, contentRoot));
        RootPath = ResolveLinks(configuredPath);
        if (IsWithin(configuredPath, webRoot) || IsWithin(RootPath, ResolveLinks(webRoot)))
            throw new InvalidOperationException("Attachment storage must be outside the web root.");
    }

    private static bool IsWithin(string path, string directory)
    {
        directory = Path.TrimEndingDirectorySeparator(directory);
        return string.Equals(path, directory, StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveLinks(string path)
    {
        var current = Path.GetPathRoot(path)!;
        foreach (var part in path[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            var next = new DirectoryInfo(Path.Combine(current, part));
            current = next.LinkTarget is null
                ? next.FullName
                : next.ResolveLinkTarget(returnFinalTarget: true)!.FullName;
        }
        return Path.TrimEndingDirectorySeparator(current);
    }
}
