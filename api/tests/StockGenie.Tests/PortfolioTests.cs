using System.Net;
using System.Text.Json;
using StockGenie.Api.Data;
using StockGenie.Api.Market;

namespace StockGenie.Tests;

public sealed class PortfolioTests(TestDatabases databases)
{
    private static readonly object VirtualWon = new { stock_code = "VK", quantity = 10, buy_price = 1000 };
    private static readonly object VirtualDollar = new { stock_code = "VU", quantity = 2, buy_price = 5 };
    private static readonly object RealDollar = new { stock_code = "RU", quantity = 3, buy_price = 10.25 };
    private static readonly object TypedWon = Typed();

    [Fact]
    public async Task Totals_shares_and_trend_match_a_calculation_by_hand()
    {
        await using var app = await StartAsync();
        var token = await app.SignUpAsync();
        var id = await CreateAsync(app, token);
        await AddAsync(app, token, id, VirtualWon);
        await AddAsync(app, token, id, RealDollar);
        await AddAsync(app, token, id, TypedWon);
        await AddAsync(app, token, id, Typed(currency: "USD", category: "stock", quantity: 1, buyPrice: 20, manualPrice: 22.2222m));

        var detail = (await app.GetAsync($"/portfolios/{id}", token)).Body;

        // buy:   10×1000 + 3×10.25×1400.5 (43065.375) + 2×500 + 1×20×1400.5
        // value: 10×1069 + 3×10.5×1400.5 (44115.75) + 2×400 + 1×22.2222×1400.5 (31122.1911)
        var totals = detail.GetProperty("totals");
        Assert.Equal(
            (82_075m, 86_728m, 4_653m, 5.67m),
            (totals.Number("buy_krw"), totals.Number("value_krw"), totals.Number("profit_krw"), totals.Number("profit_rate")));
        Assert.Equal((13.2m, 86.8m), (detail.GetProperty("by_currency").Number("krw"), detail.GetProperty("by_currency").Number("usd")));
        Assert.Equal((99.1m, 0.9m), (detail.GetProperty("by_category").Number("stock"), detail.GetProperty("by_category").Number("derivative")));
        Assert.True(detail.GetProperty("has_virtual").GetBoolean());

        var rate = Assert.Single(detail.GetProperty("fx_rates").EnumerateArray());
        Assert.Equal((false, 1400.5m, "2026-12-30"), (rate.GetProperty("is_virtual").GetBoolean(), rate.Number("usd_krw"), rate.Text("date")));

        var trend = detail.GetProperty("trend").EnumerateArray().ToList();
        Assert.Equal((60, 86_138m, 86_728m), (trend.Count, trend[0].Number("value_krw"), trend[^1].Number("value_krw")));

        var holdings = detail.GetProperty("holdings").EnumerateArray().ToList();
        Assert.Equal(["VK", "RU", "OPT", "OPT"], holdings.Select(h => h.Text("code")));
        Assert.Equal((31.5m, 1_051m, 2.44m), (holdings[1].Number("value_amount"), holdings[1].Number("profit_krw"), holdings[1].Number("profit_rate")));
        Assert.Equal(JsonValueKind.Null, holdings[2].GetProperty("price_date").ValueKind);

        var row = Assert.Single((await app.GetAsync("/portfolios", token)).Body.EnumerateArray());
        Assert.Equal(5.67m, row.Number("profit_rate"));
    }

    [Fact]
    public async Task Virtual_stocks_use_the_virtual_rate_even_when_a_real_one_exists()
    {
        await using var app = await StartAsync();
        var token = await app.SignUpAsync();
        var id = await CreateAsync(app, token);
        await AddAsync(app, token, id, VirtualDollar);

        var detail = (await app.GetAsync($"/portfolios/{id}", token)).Body;

        Assert.True(Assert.Single(detail.GetProperty("fx_rates").EnumerateArray()).GetProperty("is_virtual").GetBoolean());
        Assert.Equal(2 * 7 * 1300, detail.GetProperty("totals").Number("value_krw"));
    }

    [Fact]
    public async Task Without_a_real_rate_typed_in_dollars_use_the_virtual_one_and_without_any_they_are_refused()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateEmptyAsync());
        var token = await app.SignUpAsync();
        var id = await CreateAsync(app, token);
        var dollars = Typed(currency: "USD", quantity: 1, manualPrice: 10);
        (await app.SendAsync(HttpMethod.Post, $"/portfolios/{id}/holdings", dollars, token)).IsError(422, "validation");

        await using (var db = app.OpenDb())
        {
            db.FxRates.Add(new FxRate { IsVirtual = true, Date = new(2026, 12, 30), UsdKrw = 1300 });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        await AddAsync(app, token, id, dollars);

        Assert.Equal(13_000, (await app.GetAsync($"/portfolios/{id}", token)).Body.GetProperty("totals").Number("value_krw"));
    }

    [Fact]
    public async Task An_empty_portfolio_has_no_rate_no_shares_and_no_trend()
    {
        await using var app = await StartAsync();
        var token = await app.SignUpAsync();
        var id = await CreateAsync(app, token);

        var detail = (await app.GetAsync($"/portfolios/{id}", token)).Body;

        foreach (var name in new[] { "profit_rate", "by_currency", "by_category" })
            Assert.Equal(JsonValueKind.Null, detail.GetProperty(name).ValueKind);
        Assert.Equal(0, detail.GetProperty("totals").Number("value_krw"));
        Assert.Empty(detail.GetProperty("trend").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, (await app.GetAsync("/portfolios", token)).Body[0].GetProperty("profit_rate").ValueKind);
    }

    [Fact]
    public async Task What_belongs_to_someone_else_is_not_found_and_stays_unchanged()
    {
        await using var app = await StartAsync();
        var (owner, other) = (await app.SignUpAsync("owner"), await app.SignUpAsync("other"));
        var id = await CreateAsync(app, owner);
        await AddAsync(app, owner, id, VirtualWon);
        await app.SendAsync(HttpMethod.Put, $"/portfolios/{id}/tags/장기", token: owner);
        var before = (await app.GetAsync($"/portfolios/{id}", owner)).Body;
        var holding = before.GetProperty("holdings")[0].GetProperty("id").GetInt32();

        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, $"/portfolios/{id}", null),
            (HttpMethod.Patch, $"/portfolios/{id}", new { name = "내 것" }),
            (HttpMethod.Delete, $"/portfolios/{id}", null),
            (HttpMethod.Put, $"/portfolios/{id}/tags/단기", null),
            (HttpMethod.Delete, $"/portfolios/{id}/tags/장기", null),
            (HttpMethod.Post, $"/portfolios/{id}/holdings", VirtualWon),
            (HttpMethod.Put, $"/holdings/{holding}", VirtualDollar),
            (HttpMethod.Put, $"/holdings/{holding}", new { quantity = 0, buy_price = 0 }),
            (HttpMethod.Delete, $"/holdings/{holding}", null),
        })
        {
            (await app.SendAsync(method, path, body, other)).IsError(404, "not_found");
        }
        Assert.Empty((await app.GetAsync("/portfolios", other)).Body.EnumerateArray());
        Assert.Equal(before.GetRawText(), (await app.GetAsync($"/portfolios/{id}", owner)).Body.GetRawText());
    }

    [Fact]
    public async Task Names_tags_and_holdings_can_be_changed_and_removed()
    {
        await using var app = await StartAsync();
        var token = await app.SignUpAsync();
        var id = await CreateAsync(app, token);
        await AddAsync(app, token, id, VirtualWon);

        await SucceedAsync(app, HttpMethod.Patch, $"/portfolios/{id}", new { name = "  은퇴 준비  " }, token);
        foreach (var tag in new[] { "장기", "장기", "a%25b", "단기" })
            await SucceedAsync(app, HttpMethod.Put, $"/portfolios/{id}/tags/{tag}", null, token);
        await SucceedAsync(app, HttpMethod.Delete, $"/portfolios/{id}/tags/단기", null, token);
        await SucceedAsync(app, HttpMethod.Delete, $"/portfolios/{id}/tags/단기", null, token);
        var detail = (await app.GetAsync($"/portfolios/{id}", token)).Body;
        Assert.Equal("은퇴 준비", detail.Text("name"));
        Assert.Equal(["a%b", "장기"], detail.GetProperty("tags").EnumerateArray().Select(t => t.GetString()!));

        var holding = detail.GetProperty("holdings")[0].GetProperty("id").GetInt32();
        await SucceedAsync(app, HttpMethod.Put, $"/holdings/{holding}", TypedWon, token);
        var changed = (await app.GetAsync($"/portfolios/{id}", token)).Body.GetProperty("holdings")[0];
        Assert.Equal((JsonValueKind.Null, "옵션", 800m), (changed.GetProperty("stock_code").ValueKind, changed.Text("name"), changed.Number("value_krw")));
        await SucceedAsync(app, HttpMethod.Put, $"/holdings/{holding}", VirtualDollar, token);
        Assert.Equal("VU", (await app.GetAsync($"/portfolios/{id}", token)).Body.GetProperty("holdings")[0].Text("stock_code"));

        await SucceedAsync(app, HttpMethod.Delete, $"/holdings/{holding}", null, token);
        (await app.SendAsync(HttpMethod.Delete, $"/holdings/{holding}", token: token)).IsError(404, "not_found");
        await AddAsync(app, token, id, VirtualWon);
        await SucceedAsync(app, HttpMethod.Delete, $"/portfolios/{id}", null, token);
        (await app.GetAsync($"/portfolios/{id}", token)).IsError(404, "not_found");
    }

    [Fact]
    public async Task Twenty_tags_at_once_leave_ten()
    {
        await using var app = await StartAsync();
        var token = await app.SignUpAsync();
        var id = await CreateAsync(app, token);

        var answers = await Task.WhenAll(Enumerable.Range(0, 20).Select(i =>
            app.SendAsync(HttpMethod.Put, $"/portfolios/{id}/tags/t{i}", token: token)));

        Assert.Equal(10, answers.Count(a => a.Status == HttpStatusCode.NoContent));
        Assert.All(answers.Where(a => a.Status != HttpStatusCode.NoContent), a => a.IsError(422, "validation"));
        Assert.Equal(10, (await app.GetAsync($"/portfolios/{id}", token)).Body.GetProperty("tags").GetArrayLength());
    }

    [Fact]
    public async Task Values_outside_the_rules_are_invalid()
    {
        await using var app = await StartAsync();
        var token = await app.SignUpAsync();
        var id = await CreateAsync(app, token);

        foreach (var name in new[] { "", "   ", new string('가', 101), "a\u0000b" })
            (await app.SendAsync(HttpMethod.Post, "/portfolios", new { name }, token)).IsError(422, "validation");
        foreach (var tag in new[] { "%20", new string('t', 21), "a%2Fb", "a%01b" })
            (await app.SendAsync(HttpMethod.Put, $"/portfolios/{id}/tags/{tag}", token: token)).IsError(422, "validation");

        foreach (var body in new object[]
        {
            new { stock_code = "VK", quantity = 0, buy_price = 1 },
            new { stock_code = "VK", quantity = 1_000_000_001, buy_price = 1 },
            new { stock_code = "VK", quantity = 1, buy_price = 0 },
            new { stock_code = "VK", quantity = 1, buy_price = -1 },
            new { stock_code = "VK", quantity = 1, buy_price = 1_000_000_000.1m },
            new { stock_code = "VK", quantity = 1, buy_price = 1.00001m },
            new { stock_code = "없음", quantity = 1, buy_price = 1 },
            new { stock_code = "a\u0000b", quantity = 1, buy_price = 1 },
            new { stock_code = "NO_PRICE", quantity = 1, buy_price = 1 },
            new { stock_code = "VK", quantity = 1, buy_price = 1, manual_price = 5 },
            new { quantity = 1, buy_price = 1 },
            new { quantity = 1, buy_price = 1, name = "이름만" },
            Typed(name: "a\u0000b"),
            Typed(manualPrice: 0),
        })
        {
            (await app.SendAsync(HttpMethod.Post, $"/portfolios/{id}/holdings", body, token)).IsError(422, "validation");
        }
        foreach (var body in new object[]
        {
            new { stock_code = "VK", quantity = 1.5, buy_price = 1 },
            new { stock_code = "VK", quantity = "1", buy_price = 1 },
            Typed(currency: "EUR"),
            Typed(category: "bond"),
        })
        {
            (await app.SendAsync(HttpMethod.Post, $"/portfolios/{id}/holdings", body, token)).IsError(400, "bad_request");
        }
        Assert.Empty((await app.GetAsync($"/portfolios/{id}", token)).Body.GetProperty("holdings").EnumerateArray());
    }

    private static object Typed(
        string name = "옵션", string currency = "KRW", string category = "derivative",
        long quantity = 2, decimal buyPrice = 500, decimal manualPrice = 400) =>
        new { name, code = "OPT", currency, category, quantity, buy_price = buyPrice, manual_price = manualPrice };

    /// <summary>
    /// Seventy weekdays up to 2026-12-30: VK (virtual, won) rises 1000…1069, VU (virtual, dollar) stays at 7,
    /// RU (imported, dollar) stays at 10.5. One dollar is 1300 virtual won or 1400.5 real won.
    /// </summary>
    private async Task<TestApp> StartAsync()
    {
        var app = await TestApp.StartAsync(await databases.CreateEmptyAsync());
        var days = TradingDays.Between(new(2026, 1, 1), new(2026, 12, 30)).TakeLast(70).ToList();
        await using var db = app.OpenDb();
        db.Stocks.AddRange(
            NewStock("VK", Currency.KRW, true, days, i => 1000 + i),
            NewStock("VU", Currency.USD, true, days, _ => 7),
            NewStock("RU", Currency.USD, false, days, _ => 10.5m),
            NewStock("NO_PRICE", Currency.KRW, true, [], _ => 0));
        db.FxRates.AddRange(days.SelectMany(day => new[]
        {
            new FxRate { IsVirtual = true, Date = day, UsdKrw = 1300 },
            new FxRate { IsVirtual = false, Date = day, UsdKrw = 1400.5m },
        }));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static Stock NewStock(string code, Currency currency, bool isVirtual, List<DateOnly> days, Func<int, decimal> close)
    {
        var stock = new Stock { Code = code, Name = code, Market = code, Currency = currency, IsVirtual = isVirtual };
        stock.Prices.AddRange(days.Select((day, i) => new Price
        {
            Date = day,
            Open = close(i),
            High = close(i),
            Low = close(i),
            Close = close(i),
            Volume = 1,
        }));
        return stock;
    }

    private static async Task<int> CreateAsync(TestApp app, string token)
    {
        var (status, body) = await app.SendAsync(HttpMethod.Post, "/portfolios", new { name = "노후" }, token);
        Assert.Equal(HttpStatusCode.OK, status);
        return body.GetProperty("id").GetInt32();
    }

    private static Task AddAsync(TestApp app, string token, int id, object holding) =>
        SucceedAsync(app, HttpMethod.Post, $"/portfolios/{id}/holdings", holding, token);

    private static async Task SucceedAsync(TestApp app, HttpMethod method, string path, object? body, string token) =>
        Assert.Equal(HttpStatusCode.NoContent, (await app.SendAsync(method, path, body, token)).Status);
}
