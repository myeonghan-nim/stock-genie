using System.Globalization;
using System.Text;
using Microsoft.VisualBasic.FileIO;
using StockGenie.Api.Http;

namespace StockGenie.Api.Import;

/// <summary>A problem in the given files, worded for the person who runs the command.</summary>
public sealed class ImportException(string message) : Exception(message);

public static class CsvTable
{
    /// <param name="optional">These columns may be left out or left empty.</param>
    public static List<CsvRow> Read(string directory, string file, string[] required, string[]? optional = null)
    {
        var path = Path.Combine(directory, file);
        if (!File.Exists(path))
            throw new ImportException($"{file} 파일이 없습니다: {path}");

        var text = Decode(File.ReadAllBytes(path), file);
        var lastLine = text.TrimEnd().Count(c => c == '\n') + 1;
        using var parser = new TextFieldParser(new StringReader(text)) { Delimiters = [","] };

        Dictionary<string, int>? columns = null;
        var rows = new List<CsvRow>();
        while (ReadFields(parser, file) is { } fields)
        {
            // The parser already stands on the next line, or on -1 after the last one.
            var line = parser.LineNumber == -1 ? lastLine : (int)parser.LineNumber - 1;
            if (columns is null)
            {
                columns = ReadHeader(fields, file, line, required, optional ?? []);
                continue;
            }
            if (fields.Length != columns.Count)
                throw new ImportException($"{file} {line}번째 줄: 칸이 {columns.Count}개여야 하는데 {fields.Length}개입니다.");
            rows.Add(new CsvRow(file, line, columns, fields));
        }
        return rows.Count > 0 ? rows : throw new ImportException($"{file}에 내용이 없습니다.");
    }

    private static string Decode(byte[] bytes, string file)
    {
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            throw new ImportException($"{file}: UTF-8이 아닙니다. 엑셀에서는 \"CSV UTF-8\" 형식으로 저장해 주세요.");
        }
    }

    private static string[]? ReadFields(TextFieldParser parser, string file)
    {
        try
        {
            return parser.ReadFields();
        }
        catch (MalformedLineException e)
        {
            throw new ImportException($"{file} {e.LineNumber}번째 줄: 따옴표의 짝이 맞지 않습니다.");
        }
    }

    private static Dictionary<string, int> ReadHeader(
        string[] fields, string file, int line, string[] required, string[] optional)
    {
        var columns = new Dictionary<string, int>();
        for (var i = 0; i < fields.Length; i++)
        {
            // An unknown name is more likely a typing mistake than something to pass over in silence.
            if (!required.Contains(fields[i]) && !optional.Contains(fields[i]))
                throw new ImportException($"{file} {line}번째 줄: 모르는 열입니다: {fields[i]}");
            if (!columns.TryAdd(fields[i], i))
                throw new ImportException($"{file} {line}번째 줄: 같은 열이 두 번 있습니다: {fields[i]}");
        }
        var missing = required.Where(name => !columns.ContainsKey(name)).ToList();
        return missing.Count == 0
            ? columns
            : throw new ImportException($"{file} {line}번째 줄: 열이 없습니다: {string.Join(", ", missing)}");
    }
}

public sealed class CsvRow(string file, int line, IReadOnlyDictionary<string, int> columns, string[] fields)
{
    public string this[string column] => columns.TryGetValue(column, out var index) ? fields[index] : "";

    public ImportException Error(string message) => new($"{file} {line}번째 줄: {message}");

    public string Text(string column, int max)
    {
        try
        {
            return Input.Text(this[column], column, max);
        }
        catch (ApiException e)
        {
            throw Error(e.Message);
        }
    }

    public DateOnly Date(string column) =>
        DateOnly.TryParseExact(this[column], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw Error($"{column}에는 2026-01-31 모양의 날짜를 적어야 합니다: {this[column]}");

    public decimal? OptionalNumber(string column, decimal min, decimal max) =>
        this[column].Length == 0 ? null : Number(column, min, max);

    /// <summary>Rounded to eight decimals, which removes the noise of files written from floating point numbers.</summary>
    public decimal Number(string column, decimal min, decimal max)
    {
        const NumberStyles Plain = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        if (!decimal.TryParse(this[column], Plain, CultureInfo.InvariantCulture, out var number))
            throw Error($"{column}에는 쉼표 없는 숫자를 적어야 합니다: {this[column]}");
        return number >= min && number <= max
            ? Math.Round(number, 8)
            : throw Error($"{column}에는 {min}에서 {max}까지만 적을 수 있습니다: {this[column]}");
    }
}
