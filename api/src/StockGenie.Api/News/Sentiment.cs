namespace StockGenie.Api.News;

public enum Verdict { Good, Bad, Neutral }

/// <param name="GoodWords">In the order they appear, without repeats.</param>
public sealed record Judgement(Verdict Verdict, IReadOnlyList<string> GoodWords, IReadOnlyList<string> BadWords);

/// <summary>Judges a text by counting expressions from two word lists. It does not understand sentences.</summary>
public sealed class Sentiment(IEnumerable<string> good, IEnumerable<string> bad)
{
    // Longest first, so "적자 축소" is taken as a whole before "적자" can match inside it.
    private readonly (string Text, bool IsGood)[] _expressions =
    [
        .. good.Select(text => (text, true)).Concat(bad.Select(text => (text, false)))
            .OrderByDescending(e => e.Item1.Length).ThenBy(e => e.Item1, StringComparer.Ordinal),
    ];

    public Judgement Judge(string text)
    {
        var used = new bool[text.Length];
        var found = new List<(int At, string Text, bool IsGood)>();
        foreach (var (expression, isGood) in _expressions)
        {
            for (var at = 0; (at = text.IndexOf(expression, at, StringComparison.Ordinal)) >= 0; at += expression.Length)
            {
                var span = used.AsSpan(at, expression.Length);
                if (span.Contains(true))
                    continue;
                span.Fill(true);
                found.Add((at, expression, isGood));
            }
        }

        var balance = found.Sum(f => f.IsGood ? 1 : -1);
        var verdict = balance > 0 ? Verdict.Good : balance < 0 ? Verdict.Bad : Verdict.Neutral;
        return new Judgement(verdict, Words(isGood: true), Words(isGood: false));

        List<string> Words(bool isGood) =>
            [.. found.Where(f => f.IsGood == isGood).OrderBy(f => f.At).Select(f => f.Text).Distinct()];
    }
}
