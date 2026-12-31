using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using StockGenie.Api.Data;
using StockGenie.Api.Jobs;
using StockGenie.Api.Market;

namespace StockGenie.Api.Import;

public sealed record ImportResult(int Stocks, int Prices, int Rates, int Predictions);

/// <summary>Puts in real prices from the files a person brings. Everything goes in, or nothing does.</summary>
public sealed partial class PriceImporter(Db db, SeedData seed, DailyJob job, TimeProvider time)
{
    // Limits far outside real values; within them no later calculation can overflow.
    private const decimal MinPrice = 0.0001m;
    private const decimal MaxPrice = 1_000_000_000;
    private const decimal MaxRate = 100_000;
    private const decimal MaxCount = 1_000_000_000_000_000;

    private static readonly DateOnly FirstDate = new(1900, 1, 1);

    public async Task<ImportResult> RunAsync(string directory, CancellationToken cancel = default)
    {
        var stockRows = CsvTable.Read(
            directory, "stocks.csv", ["code", "name", "market", "currency"],
            ["shares_outstanding", "eps", "dividend", "revenue"]);
        var priceRows = CsvTable.Read(directory, "prices.csv", ["code", "date", "open", "high", "low", "close", "volume"]);

        await using var transaction = await JobLock.BeginAsync(db, cancel);
        var known = await db.Stocks.ToDictionaryAsync(s => s.Code, cancel);
        var stocks = ReadStocks(stockRows, known);
        var prices = ReadPrices(priceRows, stocks);
        var needsRates = stocks.Values.Any(s => s.Currency == Currency.USD);
        var rates = needsRates || File.Exists(Path.Combine(directory, "fx.csv"))
            ? ReadRates(CsvTable.Read(directory, "fx.csv", ["date", "usd_krw"]))
            : [];

        db.Stocks.AddRange(stocks.Values.Where(s => !known.ContainsKey(s.Code)));
        await db.SaveChangesAsync(cancel);
        foreach (var (code, days) in prices)
        {
            var id = stocks[code].Id;
            var dates = days.Select(p => p.Date).ToList();
            await db.Prices.Where(p => p.StockId == id && dates.Contains(p.Date)).ExecuteDeleteAsync(cancel);
            days.ForEach(price => price.StockId = id);
            db.Prices.AddRange(days);
        }
        var rateDates = rates.Select(r => r.Date).ToList();
        await db.FxRates.Where(r => !r.IsVirtual && rateDates.Contains(r.Date)).ExecuteDeleteAsync(cancel);
        db.FxRates.AddRange(rates);
        await db.SaveChangesAsync(cancel);
        db.ChangeTracker.Clear();

        // Imported stocks share one model, so one changed price can move the predictions of all of them.
        await db.Predictions.Where(p => db.Stocks.Any(s => s.Id == p.StockId && !s.IsVirtual)).ExecuteDeleteAsync(cancel);
        var predictions = await job.PredictAsync(areVirtual: false, cancel);
        await transaction.CommitAsync(cancel);
        return new ImportResult(stocks.Count, prices.Sum(p => p.Value.Count), rates.Count, predictions);
    }

    /// <summary>Changes the known stocks in place and makes the new ones.</summary>
    private Dictionary<string, Stock> ReadStocks(List<CsvRow> rows, Dictionary<string, Stock> known)
    {
        var virtualCodes = known.Values.Where(s => s.IsVirtual).Select(s => s.Code)
            .Concat(seed.Stocks.Select(s => s.Code)).ToHashSet();
        var virtualMarkets = known.Values.Where(s => s.IsVirtual).Select(s => s.Market)
            .Concat(seed.Stocks.Select(s => s.Market)).ToHashSet();
        // Stocks this file does not mention stay as they are, and a market has one currency.
        var given = rows.Select(r => r["code"]).ToHashSet();
        var currencies = known.Values.Where(s => !s.IsVirtual && !given.Contains(s.Code))
            .GroupBy(s => s.Market).ToDictionary(g => g.Key, g => g.First().Currency);

        var stocks = new Dictionary<string, Stock>();
        foreach (var row in rows)
        {
            var (code, name, market) = (row["code"], row.Text("name", 100), row.Text("market", 50));
            if (!CodePattern().IsMatch(code))
                throw row.Error($"code는 영문자, 숫자와 . _ ^ = - 로 20자까지이고 영문자나 숫자로 시작해야 합니다: {code}");
            if (virtualCodes.Contains(code))
                throw row.Error($"가상 종목이 쓰는 코드입니다: {code}");
            if (virtualMarkets.Contains(market))
                throw row.Error($"가상 시장이 쓰는 이름입니다: {market}");
            var currency = row["currency"] switch
            {
                "KRW" => Currency.KRW,
                "USD" => Currency.USD,
                var other => throw row.Error($"currency는 KRW나 USD여야 합니다: {other}"),
            };
            if (!currencies.TryAdd(market, currency) && currencies[market] != currency)
                throw row.Error($"한 시장의 종목은 통화가 같아야 합니다: {market}");

            var stock = known.GetValueOrDefault(code)
                ?? new Stock { Code = code, Name = name, Market = market, Currency = currency, IsVirtual = false };
            (stock.Name, stock.Market, stock.Currency) = (name, market, currency);
            stock.SharesOutstanding = row.OptionalNumber("shares_outstanding", 0, MaxCount);
            stock.Eps = row.OptionalNumber("eps", -MaxPrice, MaxPrice);
            stock.Dividend = row.OptionalNumber("dividend", 0, MaxPrice);
            stock.Revenue = row.OptionalNumber("revenue", -MaxCount * 1000, MaxCount * 1000);
            if (!stocks.TryAdd(code, stock))
                throw row.Error($"같은 종목이 두 번 있습니다: {code}");
        }
        return stocks;
    }

    private Dictionary<string, List<Price>> ReadPrices(List<CsvRow> rows, Dictionary<string, Stock> stocks)
    {
        var prices = stocks.Keys.ToDictionary(code => code, _ => new List<Price>());
        var seen = new HashSet<(string, DateOnly)>();
        foreach (var row in rows)
        {
            var code = row["code"];
            if (!prices.TryGetValue(code, out var days))
                throw row.Error($"stocks.csv에 없는 종목입니다: {code}");
            var price = new Price
            {
                Date = ReadDay(row),
                Open = row.Number("open", MinPrice, MaxPrice),
                High = row.Number("high", MinPrice, MaxPrice),
                Low = row.Number("low", MinPrice, MaxPrice),
                Close = row.Number("close", MinPrice, MaxPrice),
                Volume = (long)row.Number("volume", 0, MaxCount),
            };
            if (price.Low > Math.Min(price.Open, price.Close) || price.High < Math.Max(price.Open, price.Close))
                throw row.Error("시가와 종가는 저가와 고가 사이에 있어야 합니다.");
            if (!seen.Add((code, price.Date)))
                throw row.Error($"같은 종목의 같은 날짜가 두 번 있습니다: {code} {price.Date:yyyy-MM-dd}");
            days.Add(price);
        }
        var empty = prices.Where(p => p.Value.Count == 0).Select(p => p.Key).ToList();
        return empty.Count == 0
            ? prices
            : throw new ImportException($"prices.csv에 시세가 없는 종목이 있습니다: {string.Join(", ", empty)}");
    }

    private List<FxRate> ReadRates(List<CsvRow> rows)
    {
        var rates = new Dictionary<DateOnly, FxRate>();
        foreach (var row in rows)
        {
            var date = ReadDay(row);
            if (!rates.TryAdd(date, new FxRate { IsVirtual = false, Date = date, UsdKrw = row.Number("usd_krw", MinPrice, MaxRate) }))
                throw row.Error($"같은 날짜가 두 번 있습니다: {date:yyyy-MM-dd}");
        }
        return [.. rates.Values];
    }

    private DateOnly ReadDay(CsvRow row)
    {
        var date = row.Date("date");
        var today = DateOnly.FromDateTime(time.GetUtcNow().ToOffset(TradingDays.KoreaOffset).DateTime);
        if (date < FirstDate || date > today)
            throw row.Error($"날짜는 {FirstDate:yyyy-MM-dd}에서 오늘까지여야 합니다: {date:yyyy-MM-dd}");
        // Predictions and trends count weekdays only.
        if (!TradingDays.IsTradingDay(date))
            throw row.Error($"토요일과 일요일의 값은 넣을 수 없습니다: {date:yyyy-MM-dd}");
        return date;
    }

    // Codes appear in addresses such as /stocks/AAPL, where a slash or a lone dot would change the path.
    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9._^=-]{0,19}\z")]
    private static partial Regex CodePattern();
}
