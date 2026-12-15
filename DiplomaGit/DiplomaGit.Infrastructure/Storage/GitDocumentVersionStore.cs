using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DiplomaGit.Application.Documents;
using ErrorOr;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DiplomaGit.Infrastructure.Storage;

/// <summary>Один bare-репозиторий на документ. Изменяемая ссылка только одна: main.</summary>
public sealed partial class GitDocumentVersionStore(
    IConfiguration configuration,
    ILogger<GitDocumentVersionStore> logger) : IDocumentVersionStore
{
    private const string Main = "refs/heads/main";
    private const string NoHead = "0000000000000000000000000000000000000000";
    private readonly string _root = Path.GetFullPath(configuration["DocumentVersions:RootPath"]
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DiplomaGit", "versions"));

    public Task<ErrorOr<IReadOnlyList<StoredDocumentVersion>>> ListAsync(
        Guid documentId, CancellationToken cancellationToken) =>
        GuardAsync<IReadOnlyList<StoredDocumentVersion>>(documentId, async repo =>
            await HistoryAsync(repo, documentId, cancellationToken));

    public Task<ErrorOr<StoredDocumentVersion>> AppendAsync(
        DocumentRevision revision, byte[] content, string? expectedHead, CancellationToken cancellationToken) =>
        GuardAsync<StoredDocumentVersion>(revision.DocumentId, async repo =>
        {
            var history = await HistoryAsync(repo, revision.DocumentId, cancellationToken);
            var head = history.FirstOrDefault();
            if (head?.Id != expectedHead) return DocumentErrors.StaleVersion;
            if (head?.Revision.Sha256 == revision.Sha256) return DocumentErrors.UnchangedVersion;
            if (!Matches(revision, content)) return DocumentErrors.InvalidStoredContent;

            if (!Directory.Exists(repo))
            {
                Directory.CreateDirectory(repo);
                await RunAsync(repo, ["init", "--bare", "--object-format=sha1", "--initial-branch=main"],
                    null, cancellationToken);
            }

            // Через stdin передаются исходные байты, без распаковки DOCX и преобразования концов строк.
            var manifest = JsonSerializer.SerializeToUtf8Bytes(revision);
            var docxId = await ObjectIdAsync(repo, ["hash-object", "-w", "--stdin"], content, cancellationToken);
            var manifestId = await ObjectIdAsync(repo, ["hash-object", "-w", "--stdin"], manifest, cancellationToken);
            var entries = $"100644 blob {docxId}\tdocument.docx\n100644 blob {manifestId}\tmanifest.json\n";
            var tree = await ObjectIdAsync(repo, ["mktree"], Encoding.UTF8.GetBytes(entries), cancellationToken);

            // Копия манифеста в теле коммита даёт всю ленту за один git log, без чтения бинарных файлов.
            var message = Encoding.UTF8.GetBytes($"{revision.Message}\n\n{Encoding.UTF8.GetString(manifest)}\n");
            string[] args = head is null ? ["commit-tree", tree] : ["commit-tree", tree, "-p", head.Id];
            var id = await ObjectIdAsync(repo, args, message, cancellationToken, revision);

            // Настоящий compare-and-swap Git не позволяет затереть параллельный коммит.
            try
            {
                await RunAsync(repo, ["update-ref", Main, id, head?.Id ?? NoHead], null, cancellationToken);
            }
            catch (IOException)
            {
                if (await HeadAsync(repo, cancellationToken) != expectedHead) return DocumentErrors.StaleVersion;
                throw;
            }

            return new StoredDocumentVersion(id, history.Length + 1, revision);
        });

    public Task<ErrorOr<byte[]>> ReadAsync(
        Guid documentId, string versionId, CancellationToken cancellationToken) =>
        GuardAsync<byte[]>(documentId, async repo =>
        {
            // Сначала проверяем достижимость версии из main именно этого документа.
            var history = await HistoryAsync(repo, documentId, cancellationToken);
            var version = Array.Find(history, item => item.Id == versionId);
            if (version is null) return DocumentErrors.VersionNotFound;
            var content = await RunAsync(repo, ["cat-file", "blob", $"{version.Id}:document.docx"],
                null, cancellationToken);
            return Matches(version.Revision, content) ? content : DocumentErrors.InvalidStoredContent;
        });

    private static bool Matches(DocumentRevision revision, byte[] content) =>
        revision.SizeBytes == content.LongLength &&
        revision.Sha256 == Convert.ToHexStringLower(SHA256.HashData(content));

    private static async Task<string?> HeadAsync(string repo, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(repo)) return null;
        var bytes = await RunAsync(repo, ["for-each-ref", "--format=%(objectname)", Main], null, cancellationToken);
        return bytes.Length == 0 ? null : ObjectId(bytes);
    }

    private static async Task<StoredDocumentVersion[]> HistoryAsync(
        string repo, Guid documentId, CancellationToken cancellationToken)
    {
        var head = await HeadAsync(repo, cancellationToken);
        if (head is null) return [];
        var bytes = await RunAsync(repo, ["log", "--first-parent", "--format=%H%x09%b", head],
            null, cancellationToken);
        var lines = Encoding.UTF8.GetString(bytes).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var history = new StoredDocumentVersion[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            var parts = lines[i].Split('\t', 2);
            if (parts.Length != 2 || parts[0].Length != 40 || !parts[0].All(char.IsAsciiHexDigit))
                throw new InvalidDataException("Invalid Git log entry.");
            var revision = JsonSerializer.Deserialize<DocumentRevision>(parts[1]);
            if (revision is null || revision.DocumentId != documentId)
                throw new InvalidDataException("Invalid document manifest.");
            history[i] = new StoredDocumentVersion(parts[0], lines.Length - i, revision);
        }
        return history;
    }

    private static async Task<string> ObjectIdAsync(
        string repo, string[] arguments, byte[] input, CancellationToken cancellationToken, DocumentRevision? author = null) =>
        ObjectId(await RunAsync(repo, arguments, input, cancellationToken, author));

    private static string ObjectId(byte[] bytes)
    {
        var id = Encoding.ASCII.GetString(bytes).Trim();
        if (id.Length != 40 || !id.All(char.IsAsciiHexDigit))
            throw new InvalidDataException("Invalid Git object identifier.");
        return id;
    }

    private async Task<ErrorOr<T>> GuardAsync<T>(Guid documentId, Func<string, Task<ErrorOr<T>>> operation)
    {
        try
        {
            return await operation(Path.Combine(_root, $"{documentId:N}.git"));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or Win32Exception
            or UnauthorizedAccessException or JsonException or TimeoutException)
        {
            LogStoreFailure(logger, documentId, ex);
            return DocumentErrors.HistoryUnavailable;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Git history operation failed for {DocumentId}")]
    private static partial void LogStoreFailure(ILogger logger, Guid documentId, Exception exception);

    private static async Task<byte[]> RunAsync(string repo, string[] arguments, byte[]? input,
        CancellationToken cancellationToken, DocumentRevision? author = null)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = repo,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.Environment["GIT_DIR"] = repo;
        start.Environment["GIT_TERMINAL_PROMPT"] = "0";
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        if (author is not null)
        {
            start.Environment["GIT_AUTHOR_NAME"] = start.Environment["GIT_COMMITTER_NAME"] = "BranchEd";
            start.Environment["GIT_AUTHOR_EMAIL"] = start.Environment["GIT_COMMITTER_EMAIL"] =
                $"{author.AuthorId:N}@users.invalid";
            start.Environment["GIT_AUTHOR_DATE"] = start.Environment["GIT_COMMITTER_DATE"] =
                author.CreatedAtUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        using var process = Process.Start(start) ?? throw new IOException("Cannot run Git.");
        try
        {
            using var output = new MemoryStream();
            var reader = process.StandardOutput.BaseStream.CopyToAsync(output, token);
            var error = process.StandardError.ReadToEndAsync(token);
            if (input is not null) await process.StandardInput.BaseStream.WriteAsync(input, token);
            process.StandardInput.Close();
            await Task.WhenAll(process.WaitForExitAsync(token), reader, error);
            if (process.ExitCode != 0) throw new IOException($"git {arguments[0]}: {await error}");
            return output.ToArray();
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Git timed out.", ex);
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }
}
