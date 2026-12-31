using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using StockGenie.Api.Auth;
using StockGenie.Api.Data;
using StockGenie.Api.Http;
using StockGenie.Api.Market;
using StockGenie.Api.Stocks;

namespace StockGenie.Api.Portfolios;

/// <summary>Every query here carries the user's id: what belongs to someone else is simply not found.</summary>
public static class PortfolioRoutes
{
    private const int MaxTags = 10;
    private const long MaxQuantity = 1_000_000_000;
    private const decimal MaxPrice = 1_000_000_000;

    // The 60 days of the trend and the value carried into its first day.
    private const int DaysForTrend = 61;

    public static void MapPortfolios(this IEndpointRouteBuilder routes)
    {
        var mine = routes.MapGroup("").RequireAuthorization();
        mine.MapGet("/portfolios", ListAsync);
        mine.MapPost("/portfolios", CreateAsync);
        mine.MapGet("/portfolios/{id:int}", GetAsync);
        mine.MapPatch("/portfolios/{id:int}", RenameAsync);
        mine.MapDelete("/portfolios/{id:int}", DeleteAsync);
        mine.MapPut("/portfolios/{id:int}/tags/{name}", AddTagAsync);
        mine.MapDelete("/portfolios/{id:int}/tags/{name}", RemoveTagAsync);
        mine.MapPost("/portfolios/{id:int}/holdings", AddHoldingAsync);
        mine.MapPut("/holdings/{id:int}", ReplaceHoldingAsync);
        mine.MapDelete("/holdings/{id:int}", DeleteHoldingAsync);
    }

    private static async Task<List<PortfolioSummary>> ListAsync(ClaimsPrincipal user, Db db, CancellationToken cancel)
    {
        var portfolios = await WithContents(Mine(db, user)).OrderBy(p => p.Id).ToListAsync(cancel);
        var book = await PriceBook.LoadAsync(db, portfolios.SelectMany(p => p.Holdings), 1, cancel);
        return [.. portfolios.Select(p => new PortfolioSummary(
            p.Id, p.Name, p.CreatedAt, TagNames(p),
            Valuation.Total([.. p.Holdings.Select(book.PositionOf)]).ProfitRate))];
    }

    private static async Task<PortfolioSummary> CreateAsync(
        PortfolioRequest body, ClaimsPrincipal user, Db db, TimeProvider time, CancellationToken cancel)
    {
        var portfolio = new Portfolio { UserId = user.UserId(), Name = PortfolioName(body), CreatedAt = time.GetUtcNow() };
        db.Portfolios.Add(portfolio);
        await db.SaveChangesAsync(cancel);
        return new PortfolioSummary(portfolio.Id, portfolio.Name, portfolio.CreatedAt, [], null);
    }

    private static async Task<PortfolioDetail> GetAsync(
        int id, ClaimsPrincipal user, Db db, TimeProvider time, CancellationToken cancel)
    {
        var portfolio = await WithContents(Mine(db, user)).SingleOrDefaultAsync(p => p.Id == id, cancel)
            ?? throw ApiException.NotFound();
        var holdings = portfolio.Holdings.OrderBy(h => h.Id).ToList();
        var book = await PriceBook.LoadAsync(db, holdings, DaysForTrend, cancel);
        var positions = holdings.Select(book.PositionOf).ToList();
        var totals = Valuation.Total(positions);

        return new PortfolioDetail(
            portfolio.Id, portfolio.Name, portfolio.CreatedAt, TagNames(portfolio), totals.ProfitRate,
            holdings.Exists(h => h.Stock is { IsVirtual: true }),
            [.. holdings.Zip(positions, ToResponse)],
            totals,
            Valuation.Split(positions, p => p.Currency == Currency.KRW) is var (krw, usd) ? new CurrencySplit(krw, usd) : null,
            Valuation.Split(positions, p => p.Category == HoldingCategory.Stock) is var (stock, derivative)
                ? new CategorySplit(stock, derivative)
                : null,
            book.RatesUsedFor(holdings),
            Valuation.Trend(positions, TradingDays.LastClosed(time.GetUtcNow())));
    }

    private static HoldingResponse ToResponse(Holding holding, Position position)
    {
        var price = position.Prices[^1];
        return new HoldingResponse(
            holding.Id, holding.Stock?.Code, holding.Stock?.Name ?? holding.Name!, holding.Stock?.Code ?? holding.Code!,
            position.Currency, holding.Category, holding.Quantity, holding.BuyPrice,
            price.Value, holding.Stock is null ? null : price.Date, holding.Stock is { IsVirtual: true },
            holding.Quantity * holding.BuyPrice, holding.Quantity * price.Value,
            position.BuyKrw, position.ValueKrw, position.ValueKrw - position.BuyKrw,
            Figures.Change(holding.BuyPrice, price.Value));
    }

    private static async Task<NoContent> RenameAsync(
        int id, PortfolioRequest body, ClaimsPrincipal user, Db db, CancellationToken cancel)
    {
        var name = PortfolioName(body);
        return Done(await Mine(db, user).Where(p => p.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.Name, name), cancel));
    }

    private static async Task<NoContent> DeleteAsync(int id, ClaimsPrincipal user, Db db, CancellationToken cancel) =>
        Done(await Mine(db, user).Where(p => p.Id == id).ExecuteDeleteAsync(cancel));

    private static async Task<NoContent> AddTagAsync(
        int id, string name, ClaimsPrincipal user, Db db, CancellationToken cancel)
    {
        var tag = TagName(name);
        await using var transaction = await LockAsync(db, id, user, cancel);
        var tags = await db.PortfolioTags.Where(t => t.PortfolioId == id).Select(t => t.Name).ToListAsync(cancel);
        if (!tags.Contains(tag))
        {
            if (tags.Count >= MaxTags)
                throw ApiException.Invalid($"태그는 포트폴리오마다 {MaxTags}개까지 붙일 수 있습니다.");
            db.PortfolioTags.Add(new PortfolioTag { PortfolioId = id, Name = tag });
            await db.SaveChangesAsync(cancel);
        }
        await transaction.CommitAsync(cancel);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> RemoveTagAsync(
        int id, string name, ClaimsPrincipal user, Db db, CancellationToken cancel)
    {
        var tag = TagName(name);
        if (!await Mine(db, user).AnyAsync(p => p.Id == id, cancel))
            throw ApiException.NotFound();
        await db.PortfolioTags.Where(t => t.PortfolioId == id && t.Name == tag).ExecuteDeleteAsync(cancel);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> AddHoldingAsync(
        int id, HoldingRequest body, ClaimsPrincipal user, Db db, CancellationToken cancel)
    {
        await using var transaction = await LockAsync(db, id, user, cancel);
        var holding = await ReadHoldingAsync(body, db, cancel);
        holding.PortfolioId = id;
        db.Holdings.Add(holding);
        await db.SaveChangesAsync(cancel);
        await transaction.CommitAsync(cancel);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> ReplaceHoldingAsync(
        int id, HoldingRequest body, ClaimsPrincipal user, Db db, CancellationToken cancel)
    {
        // Before the body is checked, so the answer for someone else's holding never depends on it.
        if (!await MyHoldings(db, user).AnyAsync(h => h.Id == id, cancel))
            throw ApiException.NotFound();
        var holding = await ReadHoldingAsync(body, db, cancel);
        return Done(await MyHoldings(db, user).Where(h => h.Id == id).ExecuteUpdateAsync(
            set => set
                .SetProperty(h => h.StockId, holding.StockId)
                .SetProperty(h => h.Name, holding.Name)
                .SetProperty(h => h.Code, holding.Code)
                .SetProperty(h => h.Currency, holding.Currency)
                .SetProperty(h => h.ManualPrice, holding.ManualPrice)
                .SetProperty(h => h.Category, holding.Category)
                .SetProperty(h => h.Quantity, holding.Quantity)
                .SetProperty(h => h.BuyPrice, holding.BuyPrice),
            cancel));
    }

    private static async Task<NoContent> DeleteHoldingAsync(int id, ClaimsPrincipal user, Db db, CancellationToken cancel) =>
        Done(await MyHoldings(db, user).Where(h => h.Id == id).ExecuteDeleteAsync(cancel));

    private static IQueryable<Portfolio> Mine(Db db, ClaimsPrincipal user)
    {
        var userId = user.UserId();
        return db.Portfolios.Where(p => p.UserId == userId);
    }

    private static IQueryable<Holding> MyHoldings(Db db, ClaimsPrincipal user)
    {
        var userId = user.UserId();
        return db.Holdings.Where(h => h.Portfolio!.UserId == userId);
    }

    private static IQueryable<Portfolio> WithContents(IQueryable<Portfolio> portfolios) =>
        portfolios.AsNoTracking().Include(p => p.Tags).Include(p => p.Holdings).ThenInclude(h => h.Stock).AsSplitQuery();

    private static NoContent Done(int changedRows) => changedRows == 0 ? throw ApiException.NotFound() : TypedResults.NoContent();

    /// <summary>
    /// Holds the portfolio until the transaction ends, so tags added at the same time are counted one by one
    /// and the portfolio cannot be deleted halfway.
    /// </summary>
    private static async Task<IDbContextTransaction> LockAsync(
        Db db, int id, ClaimsPrincipal user, CancellationToken cancel)
    {
        var userId = user.UserId();
        var transaction = await db.Database.BeginTransactionAsync(cancel);
        var found = await db.Database
            .SqlQuery<int>($"SELECT id FROM portfolios WHERE id = {id} AND user_id = {userId} FOR UPDATE")
            .ToListAsync(cancel);
        if (found.Count == 0)
        {
            await transaction.DisposeAsync();
            throw ApiException.NotFound();
        }
        return transaction;
    }

    private static string PortfolioName(PortfolioRequest body) => Input.Text(body.Name, "포트폴리오 이름", 100);

    private static List<string> TagNames(Portfolio portfolio) =>
        [.. portfolio.Tags.Select(t => t.Name).Order(StringComparer.Ordinal)];

    private static string TagName(string name)
    {
        // The server leaves an encoded slash in a path as it is, so it cannot be told apart from the text "%2F".
        if (name.Contains("%2F", StringComparison.OrdinalIgnoreCase))
            throw ApiException.Invalid("태그에는 빗금(/)을 쓸 수 없습니다.");
        return Input.Text(name, "태그", 20);
    }

    private static async Task<Holding> ReadHoldingAsync(HoldingRequest body, Db db, CancellationToken cancel)
    {
        if (body.Quantity is < 1 or > MaxQuantity)
            throw ApiException.Invalid("수량은 1에서 10억까지의 정수로 적어 주세요.");

        var holding = new Holding
        {
            Category = body.Category ?? HoldingCategory.Stock,
            Quantity = body.Quantity,
            BuyPrice = CheckPrice(body.BuyPrice, "매수 가격"),
        };
        var typedIn = new object?[] { body.Name, body.Code, body.Currency, body.Category, body.ManualPrice };
        if (body.StockCode is not null)
        {
            if (typedIn.Any(field => field is not null))
                throw ApiException.Invalid("목록의 종목을 고르면 이름, 코드, 통화, 상품, 현재가는 적지 않습니다.");
            var code = Input.Text(body.StockCode, "종목 코드", 20);
            holding.Stock = await db.Stocks.AsNoTracking().SingleOrDefaultAsync(s => s.Code == code, cancel)
                ?? throw ApiException.Invalid("목록에 없는 종목입니다.");
            holding.StockId = holding.Stock.Id;
        }
        else
        {
            if (typedIn.Any(field => field is null))
                throw ApiException.Invalid("직접 적는 종목은 이름, 코드, 통화, 상품, 현재가를 모두 적어 주세요.");
            holding.Name = Input.Text(body.Name, "종목 이름", 100);
            holding.Code = Input.Text(body.Code, "종목 코드", 20);
            holding.Currency = body.Currency;
            holding.ManualPrice = CheckPrice(body.ManualPrice!.Value, "현재가");
        }

        var book = await PriceBook.LoadAsync(db, [holding], 1, cancel);
        if (!book.CanValue(holding))
            throw ApiException.Invalid("아직 시세나 환율이 없어 평가할 수 없는 종목입니다.");
        // Only needed to choose the rate; saving it along would add the stock again.
        holding.Stock = null;
        return holding;
    }

    private static decimal CheckPrice(decimal price, string label) =>
        price is > 0 and <= MaxPrice && decimal.Round(price, 4) == price
            ? price
            : throw ApiException.Invalid($"{label}은(는) 0보다 크고 10억 이하인 값으로, 소수 넷째 자리까지 적어 주세요.");
}
