using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace InsightHub.Infrastructure.Services;

public static class TextMatch
{
    private static readonly ConcurrentDictionary<string, Regex> Patterns = new();

    /// <summary>
    /// Whether the text contains the keyword as a whole word, so "ai" is not found in "retail". Common endings still
    /// match: "testers", "NodeJS", "Vue.js", "HTML5". A keyword that starts with a symbol, such as ".net", may follow
    /// a letter.
    /// </summary>
    public static bool ContainsWord(string text, string keyword) =>
        Patterns.GetOrAdd(keyword, k => new Regex(
            (char.IsLetterOrDigit(k[0]) ? @"(?<![\p{L}\p{N}])" : "") + Regex.Escape(k) + @"(?:s|\.?js)?\d*(?![\p{L}\p{N}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).IsMatch(text);
}
