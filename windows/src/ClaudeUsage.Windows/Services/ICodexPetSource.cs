using System.Windows.Media;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

/// <summary>The pet selected in the installed Codex app. It is read only, never changed.</summary>
public interface ICodexPetSource
{
    /// <summary>Raised on the UI thread when another pet, or none, was found.</summary>
    event EventHandler? Changed;

    /// <summary>Null when no usable pet was found.</summary>
    string? PetName { get; }

    /// <summary>The frozen frame for a mood, or null when no usable pet was found.</summary>
    /// <param name="mood">Decides the row of the sheet.</param>
    /// <param name="time">Animation clock. Use <see cref="TimeSpan.Zero"/> for a still pet.</param>
    ImageSource? Frame(PetMood mood, TimeSpan time);

    /// <summary>Looks for the selected pet again. Calls less than four seconds apart do nothing.</summary>
    Task RefreshAsync();
}
