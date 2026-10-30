using System.Security.Cryptography;
using System.Text;
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Application.Documents;

public static class DocumentBlockIdentity
{
    private const byte UuidVersion5Mask = 0x50;
    private const byte UuidVariantMask = 0x80;

    public static DocumentContent Ensure(DocumentContent content)
    {
        var blocks = content.Blocks
            .Select(EnsureBlockIdentity)
            .ToArray();

        return content with { Blocks = blocks };
    }

    private static DocumentBlock EnsureBlockIdentity(DocumentBlock block, int index) =>
        block.BlockId.HasValue
            ? block
            : block with { BlockId = CreateDeterministicId(block, index) };

    /// <summary>
    /// Creates a repeatable fallback ID for legacy blocks that do not yet store an ID in DOCX.
    /// Once the document is saved, the ID is persisted in the package and this fallback is no longer used.
    /// </summary>
    private static Guid CreateDeterministicId(DocumentBlock block, int index)
    {
        var identity = BuildFallbackIdentity(block, index);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(identity));

        hash[6] = (byte)((hash[6] & 0x0F) | UuidVersion5Mask);
        hash[8] = (byte)((hash[8] & 0x3F) | UuidVariantMask);

        return new Guid(hash[..16]);
    }

    private static string BuildFallbackIdentity(DocumentBlock block, int index) =>
        block.SourceId is null
            ? $"{index}\0{block.Type}\0{block.Text}"
            : $"source\0{block.SourceId}";
}
