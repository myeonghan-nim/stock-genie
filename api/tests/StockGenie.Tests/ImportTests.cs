using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using StockGenie.Api.Data;
using StockGenie.Api.Import;
using StockGenie.Api.Jobs;
using StockGenie.Api.Market;

namespace StockGenie.Tests;

public sealed class ImportTests(TestDatabases databases) : IDisposable
{
    private const string StockHeader = "code,name,market,currency,shares_outstanding,eps,dividend,revenue\n";
    private const string PriceHeader = "code,date,open,high,low,close,volume\n";
    private const string OneStock = StockHeader + "AAA,\"가나, 다라\",실제,KRW,1000,,,\n";
    private const string OnePrice = PriceHeader + "AAA,2026-12-30,100,110,90,105,1000\n";

    private static readonly List<DateOnly> Days = [.. TradingDays.Between(new(2026, 1, 1), new(2026, 12, 30)).TakeLast(130)];

    private readonly string _directory = Directory.CreateTempSubdirectory("stock-genie-import-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task Imported_stocks_are_listed_predicted_and_valued_with_the_real_rate()
    {
        var connection = await databases.CreateSeededAsync();
        WriteTwoStocks();

        var result = await ImportAsync(connection);
        // The daily job goes on filling virtual rates only.
        await TestDatabases.RunJobAsync(connection, TestApp.Now.AddDays(1));

        Assert.Equal(new ImportResult(2, 260, 130, 122), result);
        await using var app = await TestApp.StartAsync(connection);
        var list = (await app.GetAsync("/stocks?market=실제달러")).Body;
        Assert.Equal((false, "USD"), (list.GetProperty("is_virtual").GetBoolean(), list.Text("currency")));
        var row = Assert.Single(list.GetProperty("stocks").EnumerateArray());
        Assert.Equal(("BRK-B", "2026-12-30"), (row.Text("code"), row.Text("date")));
        Assert.True(row.Number("predicted_close") > 0);
        Assert.Equal(61, (await app.GetAsync("/stocks/BRK-B/chart")).Body.GetArrayLength());

        var token = await app.SignUpAsync();
        var id = (await app.SendAsync(HttpMethod.Post, "/portfolios", new { name = "실제" }, token)).Body.GetProperty("id").GetInt32();
        await app.SendAsync(HttpMethod.Post, $"/portfolios/{id}/holdings", new { stock_code = "BRK-B", quantity = 1, buy_price = 10 }, token);
        var detail = (await app.GetAsync($"/portfolios/{id}", token)).Body;
        Assert.Equal(Math.Round(row.Number("close") * 1450, MidpointRounding.AwayFromZero), detail.GetProperty("totals").Number("value_krw"));
        Assert.False(Assert.Single(detail.GetProperty("fx_rates").EnumerateArray()).GetProperty("is_virtual").GetBoolean());
    }

    [Fact]
    public async Task Importing_again_replaces_values_and_only_the_imported_predictions()
    {
        var connection = await databases.CreateSeededAsync();
        WriteTwoStocks();
        await ImportAsync(connection);
        var (virtualBefore, realBefore) = (await PredictionsAsync(connection, true), await PredictionsAsync(connection, false));

        // Only one of the two, with one earlier day changed: the shared model changes for both.
        Write("stocks.csv", StockHeader + "AAA,새 이름,실제,KRW,,,,\n");
        Write("prices.csv", PriceHeader + $"AAA,{Days[60]:yyyy-MM-dd},100,900,50,800,5\n");
        File.Delete(Path.Combine(_directory, "fx.csv"));
        Assert.Equal(new ImportResult(1, 1, 0, 122), await ImportAsync(connection));

        await using var db = TestDatabases.Open(connection);
        var stock = await db.Stocks.Include(s => s.Prices).SingleAsync(s => s.Code == "AAA", TestContext.Current.CancellationToken);
        Assert.Equal(("새 이름", 130, 800m), (stock.Name, stock.Prices.Count, stock.Prices.Single(p => p.Date == Days[60]).Close));
        Assert.Equal(virtualBefore, await PredictionsAsync(connection, true));
        var realAfter = await PredictionsAsync(connection, false);
        Assert.Equal(realBefore.Count, realAfter.Count);
        Assert.NotEqual(
            realBefore.Where(p => p.Code == "BRK-B"), realAfter.Where(p => p.Code == "BRK-B"));
    }

    [Fact]
    public async Task A_wrong_line_is_named_and_nothing_is_kept()
    {
        var connection = await databases.CreateEmptyAsync();
        Write("stocks.csv", OneStock);
        Write("prices.csv", OnePrice + "AAA,2026-12-29,100,110,90,백,1000\n");

        Assert.StartsWith("prices.csv 3번째 줄: close", (await Assert.ThrowsAsync<ImportException>(() => ImportAsync(connection))).Message);

        await using var db = TestDatabases.Open(connection);
        Assert.False(await db.Stocks.AnyAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_import_that_fails_at_the_end_leaves_nothing_behind()
    {
        var connection = await databases.CreateEmptyAsync();
        await TestDatabases.RefusePredictionsAsync(connection);
        WriteTwoStocks();

        await Assert.ThrowsAsync<DbUpdateException>(() => ImportAsync(connection));

        await using var db = TestDatabases.Open(connection);
        Assert.False(await db.Stocks.AnyAsync(TestContext.Current.CancellationToken));
        Assert.False(await db.Prices.AnyAsync(TestContext.Current.CancellationToken));
        Assert.False(await db.FxRates.AnyAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Virtual_stocks_do_not_influence_the_predictions_of_imported_ones()
    {
        var (alone, together) = (await databases.CreateEmptyAsync(), await databases.CreateSeededAsync());
        WriteTwoStocks();

        await ImportAsync(alone);
        await ImportAsync(together);

        var predictions = await PredictionsAsync(alone, false);
        Assert.Equal(122, predictions.Count);
        Assert.Equal(predictions, await PredictionsAsync(together, false));
    }

    private static readonly (string Stocks, string Prices, string Message)[] WrongFiles =
    [
        (StockHeader + "GR01,이름,실제,KRW,,,,\n", OnePrice, "stocks.csv 2번째 줄: 가상 종목이 쓰는 코드"),
        (StockHeader + "AAA,이름,가람,KRW,,,,\n", OnePrice, "stocks.csv 2번째 줄: 가상 시장이 쓰는 이름"),
        (StockHeader + "AAA,이름,실제,EUR,,,,\n", OnePrice, "stocks.csv 2번째 줄: currency"),
        (StockHeader + "..,이름,실제,KRW,,,,\n", OnePrice, "stocks.csv 2번째 줄: code"),
        (StockHeader + "AAA,,실제,KRW,,,,\n", OnePrice, "stocks.csv 2번째 줄: name"),
        (StockHeader + "AAA,이름,실제,KRW,,,,\nAAA,이름,실제,KRW,,,,\n", OnePrice, "stocks.csv 3번째 줄: 같은 종목"),
        (StockHeader + "AAA,이름,실제,KRW,,,,\nBBB,이름,실제,USD,,,,\n", OnePrice, "stocks.csv 3번째 줄: 한 시장"),
        (StockHeader + "AAA,이름,실제,KRW,,,,\nBBB,이름,실제,KRW,,,,\n", OnePrice, "prices.csv에 시세가 없는 종목이 있습니다: BBB"),
        (StockHeader + "AAA,이름,실제,USD,,,,\n", OnePrice, "fx.csv 파일이 없습니다"),
        (StockHeader + "AAA,이름,실제,KRW\n", OnePrice, "stocks.csv 2번째 줄: 칸이 8개"),
        (StockHeader + "AAA,\"이름,실제,KRW,,,,\n", OnePrice, "stocks.csv 2번째 줄: 따옴표"),
        ("code,name,market\nAAA,이름,실제\n", OnePrice, "stocks.csv 1번째 줄: 열이 없습니다: currency"),
        ("code,name,market,currency,epss\nAAA,이름,실제,KRW,1\n", OnePrice, "stocks.csv 1번째 줄: 모르는 열입니다: epss"),
        (StockHeader, OnePrice, "stocks.csv에 내용이 없습니다"),
        ("", OnePrice, "stocks.csv에 내용이 없습니다"),
        (OneStock, OnePrice + "\n\nBBB,2026-12-29,1,1,1,1,1\n", "prices.csv 5번째 줄: stocks.csv에 없는 종목"),
        (OneStock, OnePrice + "AAA,2026-12-30,1,1,1,1,1\n", "prices.csv 3번째 줄: 같은 종목의 같은 날짜"),
        (OneStock, PriceHeader + "AAA,2026-12-31,1,1,1,1,1\n", "prices.csv 2번째 줄: 날짜는"),
        (OneStock, PriceHeader + "AAA,0001-01-01,1,1,1,1,1\n", "prices.csv 2번째 줄: 날짜는"),
        (OneStock, PriceHeader + "AAA,2026-12-27,1,1,1,1,1\n", "prices.csv 2번째 줄: 토요일과 일요일"),
        (OneStock, PriceHeader + "AAA,2026/12/30,1,1,1,1,1\n", "prices.csv 2번째 줄: date"),
        (OneStock, PriceHeader + "AAA,2026-12-30,1,1,2,1,1\n", "prices.csv 2번째 줄: 시가와 종가는"),
        (OneStock, PriceHeader + "AAA,2026-12-30,1,1,1,2,1\n", "prices.csv 2번째 줄: 시가와 종가는"),
        (OneStock, PriceHeader + "AAA,2026-12-30,1,1,0,1,1\n", "prices.csv 2번째 줄: low"),
        (OneStock, PriceHeader + "AAA,2026-12-30,\"1,000\",1,1,1,1\n", "prices.csv 2번째 줄: open"),
        (OneStock, PriceHeader + "AAA,2026-12-30,1,1,1,1,-1\n", "prices.csv 2번째 줄: volume"),
    ];

    [Fact]
    public async Task Wrong_files_are_refused_with_the_place_of_the_mistake()
    {
        var connection = await databases.CreateEmptyAsync();
        await Assert.AllAsync(WrongFiles, async wrong =>
        {
            Write("stocks.csv", wrong.Stocks);
            Write("prices.csv", wrong.Prices);
            Assert.StartsWith(wrong.Message, (await Assert.ThrowsAsync<ImportException>(() => ImportAsync(connection))).Message);
        });
    }

    [Fact]
    public async Task Files_saved_by_excel_are_read_and_other_encodings_are_explained()
    {
        var connection = await databases.CreateEmptyAsync();
        File.WriteAllText(Path.Combine(_directory, "stocks.csv"), OneStock.Replace("\n", "\r\n"), new UTF8Encoding(true));
        File.WriteAllText(Path.Combine(_directory, "prices.csv"), OnePrice.Replace("\n", "\r\n"), new UTF8Encoding(true));

        Assert.Equal(new ImportResult(1, 1, 0, 0), await ImportAsync(connection));
        await using var db = TestDatabases.Open(connection);
        Assert.Equal("가나, 다라", (await db.Stocks.SingleAsync(TestContext.Current.CancellationToken)).Name);

        File.WriteAllBytes(Path.Combine(_directory, "stocks.csv"), [.. Encoding.ASCII.GetBytes(StockHeader), 0xB0, 0xA1, 0xB3, 0xAA]);
        Assert.StartsWith("stocks.csv: UTF-8이 아닙니다", (await Assert.ThrowsAsync<ImportException>(() => ImportAsync(connection))).Message);
    }

    private void WriteTwoStocks()
    {
        Write("stocks.csv", OneStock + "BRK-B,Example,실제달러,USD,1000,2.5,,\n");
        Write("fx.csv", "date,usd_krw\n" + string.Concat(Days.Select(d => $"{d:yyyy-MM-dd},1450\n")));
        var prices = new StringBuilder(PriceHeader);
        foreach (var (code, currency, start) in new[] { ("AAA", Currency.KRW, 50_000m), ("BRK-B", Currency.USD, 400m) })
        {
            var stock = new VirtualStock(code, "실제", currency, start, 0.02m, 1, 10_000);
            var close = start;
            foreach (var day in Days)
            {
                var bar = VirtualMarket.NextBar(stock, day, close);
                close = bar.Close;
                prices.Append(CultureInfo.InvariantCulture, $"{code},{day:yyyy-MM-dd},{bar.Open},{bar.High},{bar.Low},{bar.Close},{bar.Volume}\n");
            }
        }
        Write("prices.csv", prices.ToString());
    }

    private void Write(string file, string text) => File.WriteAllText(Path.Combine(_directory, file), text);

    private async Task<ImportResult> ImportAsync(string connection)
    {
        await using var db = TestDatabases.Open(connection);
        var time = new FakeTimeProvider(TestApp.Now);
        var job = new DailyJob(db, TestDatabases.Seed, time, NullLogger<DailyJob>.Instance);
        return await new PriceImporter(db, TestDatabases.Seed, job, time).RunAsync(_directory, TestContext.Current.CancellationToken);
    }

    private static async Task<List<(string Code, DateOnly Date, decimal Close)>> PredictionsAsync(string connection, bool isVirtual)
    {
        await using var db = TestDatabases.Open(connection);
        var rows = await (from p in db.Predictions
                          join s in db.Stocks on p.StockId equals s.Id
                          where s.IsVirtual == isVirtual
                          orderby s.Code, p.BaseDate
                          select new { s.Code, p.BaseDate, p.PredictedClose }).ToListAsync(TestContext.Current.CancellationToken);
        return [.. rows.Select(r => (r.Code, r.BaseDate, r.PredictedClose))];
    }
}
