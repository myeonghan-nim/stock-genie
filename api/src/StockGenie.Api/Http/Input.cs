using System.Text;

namespace StockGenie.Api.Http;

public static class Input
{
    /// <summary>
    /// Trims the text and checks its length in characters as people count them.
    /// Control characters are refused: PostgreSQL cannot store a zero character, and none belongs in a name.
    /// </summary>
    public static string Text(string? value, string label, int max)
    {
        var text = (value ?? "").Trim();
        if (text.EnumerateRunes().Any(Rune.IsControl) || text.Contains('\uFFFD'))
            throw ApiException.Invalid($"{label}에 쓸 수 없는 글자가 있습니다.");
        if (text.EnumerateRunes().Count() is var length && (length < 1 || length > max))
            throw ApiException.Invalid($"{label}은(는) 1자에서 {max}자까지 적어 주세요.");
        return text;
    }
}
