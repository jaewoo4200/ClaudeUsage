using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Gemini;

/// <summary>One successful reading and the session as Google left it.</summary>
public sealed record GeminiUsageFetch(GeminiUsageData Usage, GeminiWebSession Session);
