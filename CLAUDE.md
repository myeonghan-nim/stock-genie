# stock-genie

C# (ASP.NET Core, ML.NET) API and SvelteKit web app for stock-genie. Self-contained: no dependency on rules outside this repository.

## Where things are

| What | Where |
| --- | --- |
| Design | `docs/design.md` |
| Implementation plans | `docs/plans/` |
| API | `api/src/StockGenie.Api/` |
| API tests | `api/tests/StockGenie.Tests/` |
| Web app | `web/src/` |
| Browser checks | `web/e2e/` |
| Schema | `api/src/StockGenie.Api/Data/Migrations/` |
| Virtual stocks, example news, sentiment words | `api/seed/` |
| Local stack | `compose.yaml` |

Before changing behavior: read `docs/design.md`. The design is the authority; the plans argue from it.

## Checks

A change is done only when these pass.

```
cd api && dotnet format --verify-no-changes && dotnet test
```

Needs the .NET 10 SDK. API tests need PostgreSQL: `docker compose up -d db`. They create their own databases and never call the internet.

```
cd web && npm run lint && npm run check && npm test && npm run check:api && npm run build
```

Browser checks, against the whole stack (`docker compose up -d --build --wait` first, again after each change to the code):

```
cd web && npm run e2e
```

After changing a route or a response: `dotnet run --project src/StockGenie.Api -- openapi` in `api/`, `npm run gen:api` in `web/`, commit both results.

## Rules

- Failing test first, watch it fail, then implement.
- No library calls from memory: read the installed version's docs or sources first.
- Configuration: environment variables only. No secret value in the repository.
- A prediction never uses data later than its base date.
- Virtual and imported prices: never trained together, never converted with each other's exchange rate.
- No real price data and no press articles in the repository.
- Another user's portfolio or holding: 404 on every route.
- Every route: its own response type. Never serialize a `User`. JSON field names: snake_case.
- Web: SvelteKit 3, not 2: no `svelte.config.js`, `#lib/` imports with extension, `$app/env/private`, `{@attach enhance()}`. The browser calls only the SvelteKit server, never the API. Every change: a form action that also works without scripts.
- Web design: red only for grading marks, blue only for predictions. Meaning never by color alone.
- Error bodies: `{ "error": { "code", "message" } }`, Korean `message`.
- Money: `decimal` and `numeric`. `float` only inside `Forecasting/`.
- Time: read through the injected `TimeProvider`, never `DateTime.Now`.
- Compiler warnings: treated as errors. Versions: `api/Directory.Packages.props`; no preview or RC.
- Comments: only what code cannot show (reason, invariant, risk).
- Original repository: never copy code, screens, models or assets teammates made.

## Working agreement

- Replies, documents: Korean. Code, identifiers, commit messages, Claude files (this file, `.claude/`): English.
- Claude files: noun phrases, full sentence where shortening could change the meaning; no history.
- Commit message: one line `<type>: <message>` plus `Co-Authored-By` trailer. One commit, one meaning. Table of commit groups before committing.
- Commit directly to `main`. Local commits: no further approval; pushing: approval needed.
