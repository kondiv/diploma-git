namespace DiplomaGit.Application.Documents;

public sealed partial class DocumentService
{
    // Объекты хранилища неизменяемы: каждое сохранение получает новый ключ.
    // Кэш не заменяет проверку прав, SHA или сохранение в MinIO и PostgreSQL.
    private const int MaximumSnapshots = 8;
    private const long MaximumSnapshotWeight = 64L * 1024 * 1024;
    private static readonly object SnapshotCacheLock = new();
    private static readonly Dictionary<(Guid DocumentId, string StorageKey), CachedSnapshot> Snapshots = [];
    private static long snapshotWeight;

    private sealed record CachedSnapshot(DocumentSnapshot Snapshot, long Weight, DateTime LastReadUtc);

    private static DocumentSnapshot? FindSnapshot(Guid documentId, string storageKey)
    {
        lock (SnapshotCacheLock)
        {
            var key = (documentId, storageKey);
            if (!Snapshots.TryGetValue(key, out var cached)) return null;
            var now = DateTime.UtcNow;
            if (now - cached.LastReadUtc > TimeSpan.FromMinutes(2))
            {
                Snapshots.Remove(key);
                snapshotWeight -= cached.Weight;
                return null;
            }
            Snapshots[key] = cached with { LastReadUtc = now };
            return cached.Snapshot;
        }
    }

    private static void RememberSnapshot(Guid documentId, string storageKey, DocumentSnapshot snapshot)
    {
        // Консервативная оценка учитывает байты пакета и объектную проекцию с форматированием.
        var weight = (snapshot.FileContent?.LongLength ?? 0) * 8
            + snapshot.Content.Blocks.Sum(block => (long)block.Text.Length * 2);
        if (weight > MaximumSnapshotWeight) return;
        lock (SnapshotCacheLock)
        {
            var key = (documentId, storageKey);
            if (Snapshots.Remove(key, out var previous)) snapshotWeight -= previous.Weight;
            while (Snapshots.Count >= MaximumSnapshots || snapshotWeight + weight > MaximumSnapshotWeight)
            {
                var oldest = Snapshots.MinBy(item => item.Value.LastReadUtc);
                Snapshots.Remove(oldest.Key);
                snapshotWeight -= oldest.Value.Weight;
            }
            Snapshots[key] = new CachedSnapshot(snapshot, weight, DateTime.UtcNow);
            snapshotWeight += weight;
        }
    }
}
