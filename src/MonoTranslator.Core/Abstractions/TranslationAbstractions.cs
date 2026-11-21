using MonoTranslator.Core.Models;

namespace MonoTranslator.Core.Abstractions;

public interface ITranslationProvider
{
    string Id { get; }
    string DisplayName { get; }
    bool IsConfigured { get; }
    IAsyncEnumerable<TranslationDelta> TranslateAsync(
        TranslationRequest request, CancellationToken cancellationToken);
}

public interface ITranslationService
{
    bool IsConfigured { get; }
    IAsyncEnumerable<TranslationUpdate> TranslateAsync(
        TranslationRequest request, CancellationToken cancellationToken);
}
