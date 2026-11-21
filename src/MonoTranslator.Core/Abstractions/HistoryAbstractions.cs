using MonoTranslator.Core.Models;

namespace MonoTranslator.Core.Abstractions;

public interface IHistoryStore
{
    Task<IReadOnlyList<HistoryEntry>> LoadAsync(CancellationToken cancellationToken = default);
    Task AppendAsync(HistoryEntry entry, int maxEntries, CancellationToken cancellationToken = default);
    Task ClearAsync(CancellationToken cancellationToken = default);
    event EventHandler? Changed;
}
