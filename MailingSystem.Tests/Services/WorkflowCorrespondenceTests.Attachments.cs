using System.ComponentModel.DataAnnotations;
using System.IO.Compression;
using System.Text;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Persistence;
using MailingSystem.Infrastructure.Persistence.Repositories;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Storage;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Execution;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MailingSystem.Tests.Services;

public partial class WorkflowCorrespondenceTests
{
    [Fact]
    public async Task AttachmentsPersistWithDraftAndOrdinaryRecipientsCanReadAfterSending()
    {
        var draft = await CreateDraftAsync(Message(to: [_hr], cc: [_it]));
        var original = await ReadMailAsync(draft);
        var options = StorageOptions();
        await using var db = OpenContext();
        var service = Attachments(db, options);
        var first = await service.UploadAsync(draft, _sender, "التقرير.txt", Text("النص"));
        var second = await service.UploadAsync(
            draft,
            _sender,
            first.FileName,
            Text("another file")
        );
        Assert.NotEqual(original.Version, (await ReadMailAsync(draft)).Version);
        Assert.Equal(
            new[] { first.Id, second.Id },
            (await service.GetByMailAsync(draft, _sender)).Select(item => item.Id)
        );
        Assert.Equal(
            2,
            (
                await db.MailAttachments.Select(item => item.StorageKey).Distinct().ToListAsync()
            ).Count
        );
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.DownloadAsync(first.Id, _hr));
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.UploadAsync(draft, _hr, "other.txt", Text("other"))
        );
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.DeleteAsync(first.Id, _hr));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.DownloadAsync(first.Id, _inactiveHr)
        );

        await SendDraftAsync(draft, Message(to: [_hr], cc: [_it]));
        await AssertAttachmentReadAsync(service, first.Id, _hr, first.FileName, "النص");
        await AssertAttachmentReadAsync(service, first.Id, _it, first.FileName, "النص");
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.DownloadAsync(first.Id, _unrelated)
        );
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.DeleteAsync(first.Id, _sender)
        );
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.UploadAsync(draft, _sender, "after.txt", Text("after"))
        );
    }

    [Fact]
    public async Task AttachmentAccessFollowsWorkflowHandoffs()
    {
        var draft = await CreateDraftAsync(Message(_version));
        var options = StorageOptions();
        await using var db = OpenContext();
        var service = Attachments(db, options);
        var attachment = await service.UploadAsync(draft, _sender, "request.txt", Text("request"));
        await SendDraftAsync(draft, Message(_version));

        await AssertAttachmentReadAsync(service, attachment.Id, _hr, "request.txt", "request");
        await AssertAttachmentReadAsync(service, attachment.Id, _otherHr, "request.txt", "request");
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.DownloadAsync(attachment.Id, _it)
        );
        var workflow = (await MailService(db).GetByIdAsync(draft, _sender))!.Workflow!;
        var tracking = await new WorkflowTaskService(
            new WorkflowTaskRepository(
                db,
                Parser(),
                MailService(db),
                new UserRepository(db),
                new WorkflowTaskAccess(db)
            )
        ).GetRequesterTrackingAsync(workflow.InstanceId, _sender);
        Assert.Equal(attachment.Id, Assert.Single(tracking!.Attachments).Id);

        await CompletePendingTaskAsync(_hr);
        await AssertAttachmentReadAsync(service, attachment.Id, _hr, "request.txt", "request");
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.DownloadAsync(attachment.Id, _otherHr)
        );
        await AssertAttachmentReadAsync(service, attachment.Id, _it, "request.txt", "request");
    }

    [Theory]
    [InlineData("bad.exe", "text", "AttachmentUnsupportedType")]
    [InlineData("../report.pdf", "text", "AttachmentInvalidName")]
    [InlineData("report.pdf", "text", "AttachmentInvalidContent")]
    [InlineData("report.png", "text", "AttachmentInvalidContent")]
    [InlineData("report.jpg", "text", "AttachmentInvalidContent")]
    [InlineData("report.txt", "<html>", "AttachmentInvalidContent")]
    [InlineData("report.txt", "", "AttachmentEmpty")]
    [InlineData("report.txt", "too much text", "AttachmentFileLimit")]
    public async Task ValidationRejectsInvalidUploadsWithoutLeavingFiles(
        string name,
        string value,
        string error
    )
    {
        var draft = await CreateDraftAsync(Message());
        var options = StorageOptions(maxFile: 10);
        await using var db = OpenContext();
        var service = Attachments(db, options);
        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            service.UploadAsync(draft, _sender, name, Text(value))
        );
        Assert.Equal(error, exception.Message);
        Assert.Empty(Directory.EnumerateFiles(options.RootPath));
        Assert.Empty(await db.MailAttachments.ToListAsync());
    }

    [Theory]
    [InlineData(
        "docx",
        "word/document.xml",
        "wordprocessingml.document",
        "wordprocessingml",
        "document"
    )]
    [InlineData("xlsx", "xl/workbook.xml", "spreadsheetml.sheet", "spreadsheetml", "workbook")]
    [InlineData(
        "pptx",
        "ppt/presentation.xml",
        "presentationml.presentation",
        "presentationml",
        "presentation"
    )]
    public async Task OfficeUploadsRequireMatchingOpenXmlPackages(
        string extension,
        string name,
        string mainType,
        string mainNamespace,
        string root
    )
    {
        var draft = await CreateDraftAsync(Message());
        await using var db = OpenContext();
        var options = StorageOptions();
        var service = Attachments(db, options);
        using var package = new MemoryStream();
        using (var zip = new ZipArchive(package, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddZipEntry(
                zip,
                "[Content_Types].xml",
                $"""<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Override PartName="/{name}" ContentType="application/vnd.openxmlformats-officedocument.{mainType}.main+xml"/></Types>"""
            );
            AddZipEntry(
                zip,
                "_rels/.rels",
                $"""<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Target="{name}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"/></Relationships>"""
            );
            AddZipEntry(
                zip,
                name,
                $"""<{root} xmlns="http://schemas.openxmlformats.org/{mainNamespace}/2006/main" />"""
            );
        }
        package.Position = 0;
        await service.UploadAsync(draft, _sender, $"official.{extension}", package);
        package.Position = 0;
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.UploadAsync(
                draft,
                _sender,
                extension == "docx" ? "spoof.xlsx" : "spoof.docx",
                package
            )
        );

        using var arbitraryZip = new MemoryStream();
        using (var zip = new ZipArchive(arbitraryZip, ZipArchiveMode.Create, leaveOpen: true))
            AddZipEntry(zip, name, "<document />");
        arbitraryZip.Position = 0;
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.UploadAsync(draft, _sender, $"zip.{extension}", arbitraryZip)
        );
        Assert.Single(await db.MailAttachments.ToListAsync());
        Assert.Single(Directory.EnumerateFiles(options.RootPath));
    }

    [Theory]
    [InlineData(1, 24, "AttachmentCountLimit")]
    [InlineData(10, 10, "AttachmentTotalLimit")]
    public async Task ConcurrentUploadsCannotExceedCountOrTotalSize(
        int count,
        int total,
        string expected
    )
    {
        var draft = await CreateDraftAsync(Message());
        var options = StorageOptions(maxFile: 10, count: count, total: total);
        var gate = new UploadGate(Storage(options), 2);
        async Task<Exception?> AttemptAsync()
        {
            await using var context = OpenContext();
            return await Record.ExceptionAsync(() =>
                Attachments(context, options, gate)
                    .UploadAsync(draft, _sender, "report.txt", Text("123456"))
            );
        }
        var first = AttemptAsync();
        var second = AttemptAsync();
        await gate.Ready.WaitAsync(TimeSpan.FromSeconds(10));
        gate.Release();
        var results = await Task.WhenAll(first, second);
        Assert.Single(results, error => error is null);
        Assert.Equal(
            expected,
            Assert
                .IsType<ValidationException>(Assert.Single(results, error => error is not null))
                .Message
        );
        Assert.Single(Directory.EnumerateFiles(options.RootPath));
    }

    [Fact]
    public async Task SendingWhileAnUploadIsStagedLeavesTheSentMailUnchanged()
    {
        var draft = await CreateDraftAsync(Message(to: [_hr]));
        var options = StorageOptions();
        var gate = new UploadGate(Storage(options), 1);
        await using var context = OpenContext();
        var upload = Attachments(context, options, gate)
            .UploadAsync(draft, _sender, "late.txt", Text("late"));
        await gate.Ready.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            await SendDraftAsync(draft, Message(to: [_hr]));
        }
        finally
        {
            gate.Release();
        }
        await Assert.ThrowsAsync<KeyNotFoundException>(() => upload);
        Assert.Empty(await context.MailAttachments.ToListAsync());
        Assert.Empty(Directory.EnumerateFiles(options.RootPath));
    }

    [Fact]
    public async Task FailedMetadataInsertAndPartialCopyLeaveNoFiles()
    {
        var options = StorageOptions();
        var storage = Storage(options);
        await using var context = OpenContext();
        var draft = await CreateDraftAsync(Message());
        var version = (await ReadMailAsync(draft)).Version;
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE TRIGGER deny_upload BEFORE INSERT ON MailAttachments
            BEGIN
                SELECT RAISE(ABORT, 'forced upload failure');
            END;
            """
        );
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            Attachments(context, options).UploadAsync(draft, _sender, "report.txt", Text("test"))
        );
        Assert.Empty(await context.MailAttachments.ToListAsync());
        Assert.Equal(version, (await ReadMailAsync(draft)).Version);
        Assert.Empty(Directory.EnumerateFiles(options.RootPath));

        await Assert.ThrowsAsync<IOException>(() =>
            storage.SaveAsync(Guid.NewGuid().ToString("N"), new BrokenCopy())
        );
        Assert.Empty(Directory.EnumerateFiles(options.RootPath));
    }

    [Fact]
    public async Task DeleteAttachmentAndDraftCleanUpAfterMetadataRemoval()
    {
        var draft = await CreateDraftAsync(Message());
        var options = StorageOptions();
        await using var db = OpenContext();
        var service = Attachments(db, options);
        var first = await service.UploadAsync(draft, _sender, "first.txt", Text("first"));
        await service.UploadAsync(draft, _sender, "second.txt", Text("second"));
        await service.DeleteAsync(first.Id, _sender);
        Assert.Single(Directory.EnumerateFiles(options.RootPath));
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.DownloadAsync(first.Id, _sender)
        );

        var mail = new MailService(
            new MailRepository(db, new WorkflowTaskAccess(db)),
            new WorkflowEngine(db, Parser()),
            new NotificationService(new NotificationRepository(db, new WorkflowTaskAccess(db))),
            fileStorage: Storage(options)
        );
        await mail.DeleteDraftAsync(draft, _sender);
        Assert.Empty(await db.MailAttachments.ToListAsync());
        Assert.Empty(Directory.EnumerateFiles(options.RootPath));
    }

    [Fact]
    public async Task DownloadReturnsNotFoundWhenThePhysicalFileIsMissing()
    {
        var draft = await CreateDraftAsync(Message());
        var options = StorageOptions();
        await using var db = OpenContext();
        var service = Attachments(db, options);
        var item = await service.UploadAsync(draft, _sender, "report.txt", Text("report"));
        File.Delete(Assert.Single(Directory.EnumerateFiles(options.RootPath)));

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.DownloadAsync(item.Id, _sender)
        );
    }

    private AttachmentStorageOptions StorageOptions(
        long maxFile = 20_971_520,
        int count = 10,
        long total = 104_857_600
    )
    {
        var root = _directory.CreateSubdirectory("files");
        return new()
        {
            RootPath = root.FullName,
            MaxFileSizeBytes = maxFile,
            MaxAttachmentsPerMail = count,
            MaxTotalSizeBytes = total,
        };
    }

    private static IFileStorage Storage(AttachmentStorageOptions options) =>
        new LocalFileStorage(options, NullLogger<LocalFileStorage>.Instance);

    private AttachmentService Attachments(
        AppDbContext db,
        AttachmentStorageOptions options,
        IFileStorage? storage = null
    ) =>
        new(
            new AttachmentContextFactory(() => OpenContext()),
            MailService(db),
            storage ?? Storage(options),
            options,
            NullLogger<AttachmentService>.Instance
        );

    private static MemoryStream Text(string value) => new(Encoding.UTF8.GetBytes(value));

    private static void AddZipEntry(ZipArchive zip, string name, string contents)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
        writer.Write(contents);
    }

    private static async Task AssertAttachmentReadAsync(
        IAttachmentService service,
        Guid id,
        Guid user,
        string name,
        string text
    )
    {
        var download = await service.DownloadAsync(id, user);
        using var reader = new StreamReader(download.Content);
        Assert.Equal(name, download.FileName);
        Assert.Equal("text/plain", download.ContentType);
        Assert.Equal(text, await reader.ReadToEndAsync());
    }

    private sealed class AttachmentContextFactory(Func<AppDbContext> open)
        : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => open();
    }

    private sealed class UploadGate(IFileStorage storage, int expected) : IFileStorage
    {
        private readonly TaskCompletionSource _ready = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private readonly TaskCompletionSource _release = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private int _arrived;
        public Task Ready => _ready.Task;

        public void Release() => _release.SetResult();

        public async Task SaveAsync(string key, Stream content, CancellationToken cancellationToken)
        {
            await storage.SaveAsync(key, content, cancellationToken);
            if (Interlocked.Increment(ref _arrived) == expected)
                _ready.SetResult();
            await _release.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
        }

        public Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken) =>
            storage.OpenReadAsync(key, cancellationToken);

        public Task DeleteAsync(string key, CancellationToken cancellationToken) =>
            storage.DeleteAsync(key, cancellationToken);
    }

    private sealed class BrokenCopy : MemoryStream
    {
        public override async Task CopyToAsync(
            Stream destination,
            int bufferSize,
            CancellationToken cancellationToken
        )
        {
            await destination.WriteAsync(new byte[] { 1 }, cancellationToken);
            throw new IOException("forced copy failure");
        }
    }
}
