using System.Text.RegularExpressions;

namespace StockGenie.Api.News;

public sealed record WordCount(string Word, int Count);

/// <summary>
/// Counts words without a morphological analyser: text is split at anything that is not a letter or
/// a digit, and a common particle at the end is cut off. Some words come out slightly wrong.
/// </summary>
public static partial class Words
{
    private const int MinLength = 2;

    private static readonly string[] Particles =
    [
        .. "으로부터 에서는 에서도 으로는 으로도 이라고 까지 부터 에서 에게 으로 라고 에는 에도 보다 처럼 마다 은 는 이 가 을 를 의 에 도 로 과 와 만"
            .Split(' ').OrderByDescending(p => p.Length),
    ];

    private static readonly HashSet<string> Ignored =
    [
        .. "있는 있던 위해 따르면 지난 이번 올해 내년 지난해 대한 관련 통해 가운데 것으로 것이 함께 모두 새로 이미 그대로 다시 먼저 이상 넘는 하는 하던 되는 된다 회사 첫날 어려운 연속 때문"
            .Split(' '),
    ];

    public static List<WordCount> Count(IEnumerable<string> texts, int top) =>
    [
        .. texts.SelectMany(text => Separator().Split(text)).Select(Stem).OfType<string>()
            .GroupBy(word => word)
            .Select(group => new WordCount(group.Key, group.Count()))
            .OrderByDescending(w => w.Count).ThenBy(w => w.Word, StringComparer.Ordinal)
            .Take(top),
    ];

    private static string? Stem(string token)
    {
        // Three letters or more ending in "다" are almost always verbs, not topics.
        if (token.Length > MinLength && token.EndsWith('다'))
            return null;
        var particle = Particles.FirstOrDefault(
            p => token.Length - p.Length >= MinLength && token.EndsWith(p, StringComparison.Ordinal));
        var word = particle is null ? token : token[..^particle.Length];
        return word.Length < MinLength || char.IsDigit(word[0]) || Ignored.Contains(word) || Ignored.Contains(token)
            ? null
            : word;
    }

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex Separator();
}
