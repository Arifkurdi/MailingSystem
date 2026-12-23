using System.Buffers.Binary;
using System.ComponentModel.DataAnnotations;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace MailingSystem.Infrastructure.Storage;

internal static class AttachmentContentValidator
{
    private const long MaxExpandedOfficeBytes = 128 * 1024 * 1024;
    private const int MaxOfficeEntries = 4096;
    private const int MaxPackageXmlBytes = 1024 * 1024;

    internal static string GetMediaType(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name != name.Trim() ||
            name.EndsWith('.') || name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c) ||
                c is '\u202a' or '\u202b' or '\u202c' or '\u202d' or '\u202e' or '\u2066' or '\u2067' or '\u2068' or '\u2069') ||
            string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(name)))
            throw new ValidationException("AttachmentInvalidName");

        return Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".txt" => "text/plain",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            _ => throw new ValidationException("AttachmentUnsupportedType"),
        };
    }

    internal static async Task ValidateAsync(Stream content, string name, string mediaType, CancellationToken token)
    {
        try
        {
            var valid = mediaType switch
            {
                "application/pdf" => IsPdf(content),
                "image/jpeg" => IsJpeg(content),
                "image/png" => IsPng(content),
                "text/plain" => await IsTextAsync(content, token),
                _ => await IsOfficeAsync(content, Path.GetExtension(name).ToLowerInvariant(), token),
            };
            if (!valid)
                throw new ValidationException("AttachmentInvalidContent");
        }
        catch (Exception error) when (error is InvalidDataException or EndOfStreamException or
            XmlException or DecoderFallbackException or NotSupportedException)
        {
            throw new ValidationException("AttachmentInvalidContent", error);
        }
    }

    private static bool IsPdf(Stream content)
    {
        Span<byte> header = stackalloc byte[9];
        content.ReadExactly(header);
        if (!header.StartsWith("%PDF-"u8) || header[5] is not ((byte)'1' or (byte)'2') ||
            header[6] != '.' || header[7] is < (byte)'0' or > (byte)'9' || header[8] is not (10 or 13))
            return false;

        Span<byte> tail = stackalloc byte[(int)Math.Min(content.Length, 1024)];
        content.Seek(-tail.Length, SeekOrigin.End);
        content.ReadExactly(tail);
        return tail.TrimEnd(" \t\r\n\f"u8).EndsWith("%%EOF"u8);
    }

    private static bool IsPng(Stream content)
    {
        Span<byte> signature = stackalloc byte[8];
        content.ReadExactly(signature);
        if (!signature.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            return false;

        Span<byte> chunk = stackalloc byte[8];
        Span<byte> dimensions = stackalloc byte[8];
        content.ReadExactly(chunk);
        if (BinaryPrimitives.ReadUInt32BigEndian(chunk) != 13 || !chunk[4..].SequenceEqual("IHDR"u8))
            return false;
        content.ReadExactly(dimensions);
        if (!ValidDimensions(BinaryPrimitives.ReadUInt32BigEndian(dimensions),
                BinaryPrimitives.ReadUInt32BigEndian(dimensions[4..])))
            return false;
        content.Seek(9, SeekOrigin.Current); // Remaining IHDR fields and CRC.
        var hasData = false;
        while (content.Position + 12 <= content.Length)
        {
            content.ReadExactly(chunk);
            var length = BinaryPrimitives.ReadUInt32BigEndian(chunk);
            if (length > content.Length - content.Position - 4)
                return false;
            content.Seek(length + 4L, SeekOrigin.Current);
            if (chunk[4..].SequenceEqual("IEND"u8))
                return hasData && length == 0 && content.Position == content.Length;
            hasData |= length > 0 && chunk[4..].SequenceEqual("IDAT"u8);
        }
        return false;
    }

    private static bool IsJpeg(Stream content)
    {
        if (content.ReadByte() != 0xff || content.ReadByte() != 0xd8 || content.Length < 4)
            return false;
        content.Seek(-2, SeekOrigin.End);
        if (content.ReadByte() != 0xff || content.ReadByte() != 0xd9)
            return false;
        content.Position = 2;
        var hasFrame = false;
        Span<byte> field = stackalloc byte[5];
        while (content.ReadByte() == 0xff)
        {
            int marker;
            do { marker = content.ReadByte(); } while (marker == 0xff);
            if (marker is < 0xc0 or 0xd8 or 0xd9 or >= 0xf0 || marker is >= 0xd0 and <= 0xd7)
                return false;
            content.ReadExactly(field[..2]);
            var length = BinaryPrimitives.ReadUInt16BigEndian(field);
            var end = content.Position + length - 2;
            if (length < 2 || end > content.Length - 2)
                return false;
            if (marker == 0xda)
                return hasFrame && length >= 6 && end < content.Length - 2;
            if (marker is 0xc0 or 0xc1 or 0xc2)
            {
                if (length < 8)
                    return false;
                content.ReadExactly(field);
                if (!ValidDimensions(BinaryPrimitives.ReadUInt16BigEndian(field[3..]),
                        BinaryPrimitives.ReadUInt16BigEndian(field[1..])))
                    return false;
                hasFrame = true;
            }
            content.Position = end;
        }
        return false;
    }

    private static bool ValidDimensions(uint width, uint height) =>
        width > 0 && height > 0 && width <= 16384 && height <= 16384 && (ulong)width * height <= 40_000_000;

    private static async Task<bool> IsTextAsync(Stream content, CancellationToken token)
    {
        using var reader = new StreamReader(content, new UTF8Encoding(false, true),
            detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        var buffer = new char[4096];
        var checkedPrefix = false;
        var hashPrefix = false;
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory(), token)) > 0)
        {
            for (var i = 0; i < count; i++)
            {
                var character = buffer[i];
                if (char.IsControl(character) && character is not ('\r' or '\n' or '\t' or '\f'))
                    return false;
                if (checkedPrefix)
                    continue;
                if (hashPrefix)
                {
                    if (character == '!')
                        return false;
                    checkedPrefix = true;
                }
                else if (!char.IsWhiteSpace(character) && character != '\ufeff')
                {
                    if (character == '<')
                        return false;
                    hashPrefix = character == '#';
                    checkedPrefix = !hashPrefix;
                }
            }
        }
        return true;
    }

    private static async Task<bool> IsOfficeAsync(Stream content, string extension, CancellationToken token)
    {
        var (part, mainType, rootName, rootNamespace) = extension switch
        {
            ".docx" => ("word/document.xml", "wordprocessingml.document", "document", "wordprocessingml"),
            ".xlsx" => ("xl/workbook.xml", "spreadsheetml.sheet", "workbook", "spreadsheetml"),
            _ => ("ppt/presentation.xml", "presentationml.presentation", "presentation", "presentationml"),
        };

        var signature = new byte[4];
        content.ReadExactly(signature);
        if (!signature.AsSpan().SequenceEqual("PK\x03\x04"u8))
            return false;
        content.Position = 0;

        using var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
        if (archive.Entries.Count > MaxOfficeEntries)
            return false;

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var buffer = new byte[81920];
        long expanded = 0;
        foreach (var entry in archive.Entries)
        {
            if (entry.FullName.Contains('\\') || entry.FullName.StartsWith('/') ||
                entry.FullName.Split('/').Any(segment => segment is "." or "..") ||
                !names.Add(entry.FullName) || entry.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) ||
                entry.Length > MaxExpandedOfficeBytes - expanded)
                return false;

            await using var data = entry.Open();
            long entryBytes = 0;
            int bytes;
            while ((bytes = await data.ReadAsync(buffer, token)) > 0)
            {
                expanded += bytes;
                entryBytes += bytes;
                if (expanded > MaxExpandedOfficeBytes || entryBytes > entry.Length)
                    return false;
            }
            if (entryBytes != entry.Length)
                return false;
        }

        var types = ReadPackageXml(archive.GetEntry("[Content_Types].xml"));
        var relationships = ReadPackageXml(archive.GetEntry("_rels/.rels"));
        var main = archive.GetEntry(part);
        if (types is null || relationships is null || main is null)
            return false;

        XNamespace typesNs = "http://schemas.openxmlformats.org/package/2006/content-types";
        XNamespace relationsNs = "http://schemas.openxmlformats.org/package/2006/relationships";
        const string relationshipBase = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        if (types.Name != typesNs + "Types" || relationships.Name != relationsNs + "Relationships" ||
            types.Elements().Any(element =>
                ((string?)element.Attribute("ContentType"))?.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase) == true ||
                ((string?)element.Attribute("ContentType"))?.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) == true) ||
            !types.Elements(typesNs + "Override").Any(element =>
                (string?)element.Attribute("PartName") == "/" + part &&
                (string?)element.Attribute("ContentType") == $"application/vnd.openxmlformats-officedocument.{mainType}.main+xml") ||
            !relationships.Elements(relationsNs + "Relationship").Any(element =>
                (string?)element.Attribute("Type") is relationshipBase + "/officeDocument" or
                    "http://purl.oclc.org/ooxml/officeDocument/relationships/officeDocument" &&
                (string?)element.Attribute("Target") is string target && (target == part || target == "/" + part) &&
                (string?)element.Attribute("TargetMode") is null or "Internal"))
            return false;

        using var mainData = main.Open();
        using var reader = XmlReader.Create(mainData, PackageXmlSettings(MaxExpandedOfficeBytes));
        if (reader.MoveToContent() != XmlNodeType.Element || reader.LocalName != rootName ||
            (reader.NamespaceURI != $"http://schemas.openxmlformats.org/{rootNamespace}/2006/main" &&
             reader.NamespaceURI != $"http://purl.oclc.org/ooxml/{rootNamespace}/main"))
            return false;
        while (reader.Read())
            token.ThrowIfCancellationRequested();
        return true;
    }

    private static XElement? ReadPackageXml(ZipArchiveEntry? entry)
    {
        if (entry is null || entry.Length > MaxPackageXmlBytes)
            return null;
        using var data = entry.Open();
        using var reader = XmlReader.Create(data, PackageXmlSettings(MaxPackageXmlBytes));
        return XElement.Load(reader);
    }

    private static XmlReaderSettings PackageXmlSettings(long limit) => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = limit,
    };
}
