using ClaudeUsage.Core.Browser;

namespace ClaudeUsage.Windows.Services;

/// <summary>What the Claude sign-in window needs to connect a session from another browser.</summary>
/// <param name="Source">Lists browser profiles and opens the sign-in page.</param>
/// <param name="Importer">Reads the chosen profile after consent.</param>
/// <param name="ValidateAsync">
/// Checks a session that is not saved yet with one real request, and throws when claude.ai
/// refuses it. It must not read, change or clear the saved session.
/// </param>
public sealed record ClaudeSessionImport(
    IBrowserSessionSource Source,
    IBrowserSessionImporter Importer,
    Func<string, CancellationToken, Task> ValidateAsync);
