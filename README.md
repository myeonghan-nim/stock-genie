# stock-genie

종목별로 다음 거래일의 종가를 예측하고, 뉴스를 호재와 악재로 나누고, 내 포트폴리오의 수익률과 비중을 계산하는 서비스입니다.
2020년에 만든 팀 프로젝트 "스톡지니"를 C#(ASP.NET Core, ML.NET)과 SvelteKit으로 다시 만들었습니다.

API는 `api/`에, 화면은 `web/`에 있습니다.

![종목 상세 화면. 파란 손글씨로 적은 예측과 빨간 동그라미, 빗금으로 매긴 채점](docs/screenshots/stock.png)

화면은 채점된 시험지를 본떴습니다. 예측은 파란 볼펜으로 적은 답이고, 실제 종가는 인쇄된 글씨이며, 방향을 맞혔는지는 빨간 색연필로 매깁니다.

<details>
<summary>뉴스와 포트폴리오 화면</summary>

![뉴스 검색 화면. 호재와 악재의 비율, 형광펜으로 칠한 근거 낱말](docs/screenshots/news.png)

![포트폴리오 화면. 평가 금액, 통화별과 상품별 비중, 평가 금액 그래프, 담은 종목](docs/screenshots/portfolio.png)

</details>

- 기본으로 보이는 종목, 시세, 환율, 뉴스는 모두 지어낸 것입니다. 실제 회사와 관계가 없습니다.
- 예측 옆에는 "다음 날도 오늘과 같다"고 본 단순 예측의 오차를 함께 보입니다. 가상 시세는 무작위라서 단순 예측을 이기지 못하는 것이 정상입니다.
- 투자 권유가 아닙니다.

## 실행

Docker만 있으면 됩니다.

```
docker compose up -d --build --wait
```

| 주소 | 내용 |
| --- | --- |
| http://localhost:3000 | 화면 |
| http://localhost:8080/stocks?market=가람 | 가상 시장 "가람"의 종목과 예측. 다른 시장은 "누리"와 "오로라"입니다. |
| http://localhost:8080/stocks/GR01/chart | 한 종목의 실제 종가와 예측 종가 |
| http://localhost:8080/news?query=반도체 | 예시 뉴스의 호재·악재 판정 |
| http://localhost:8080/openapi.json | OpenAPI 문서 (`api/openapi.json`과 같습니다) |

- 포트가 겹치면 `WEB_PORT`, `API_PORT`, `DB_PORT` 환경 변수로 바꿉니다.
- 화면은 위의 주소 그대로 엽니다. 다른 주소로 열면 폼을 보낼 수 없습니다. 주소를 바꾸려면 `WEB_ORIGIN`에 적습니다.
- `compose.yaml`의 비밀번호와 `JWT_SECRET`은 로컬에서만 쓰는 예시 값입니다. 그래서 포트를 이 PC 안(`127.0.0.1`)에만 엽니다. 다른 곳에 띄울 때는 값을 모두 바꿔야 합니다.

## 실제 시세 넣기

직접 구한 시세를 UTF-8 CSV로 넣으면 가상 종목과 따로 학습해 예측합니다.
시세를 받은 곳의 이용 조건을 먼저 확인하세요.
`api/import/` 폴더를 만들어 아래 파일을 둡니다. 이 폴더는 Git에서 제외되어 있습니다.

| 파일 | 열 |
| --- | --- |
| `api/import/stocks.csv` | `code,name,market,currency,shares_outstanding,eps,dividend,revenue`. 뒤의 네 열은 비워도 됩니다. |
| `api/import/prices.csv` | `code,date,open,high,low,close,volume` |
| `api/import/fx.csv` | `date,usd_krw`. 달러 종목이 있을 때만 필요합니다. |

```
docker compose run --rm -v "$PWD/api/import:/import:ro" --entrypoint /app/StockGenie.Api api import /import
```

- 날짜는 `2026-01-31` 모양이고 `currency`는 `KRW`나 `USD`입니다. 숫자에 자릿수 쉼표를 넣지 않습니다.
- 토요일과 일요일의 값은 받지 않습니다. 환율 파일에 주말 값이 있으면 지우고 넣습니다.
- 한 시장의 종목은 통화가 같아야 하고, `stocks.csv`에 적은 종목은 `prices.csv`에 시세가 있어야 합니다.
- 60거래일보다 적은 종목은 예측하지 않습니다.
- 잘못된 줄이 하나라도 있으면 줄 번호를 알리고 아무것도 넣지 않습니다.
- 새 시세는 자동으로 붙지 않습니다. 파일을 다시 넣으면 같은 날짜의 값이 바뀝니다.

## 검사

.NET 10 SDK가 필요합니다.

```
docker compose up -d db
cd api && dotnet format --verify-no-changes && dotnet test
```

테스트는 DB를 스스로 만들고 지우며 인터넷을 부르지 않습니다.
다른 DB 서버를 쓰려면 `TEST_DATABASE_CONNECTION`에 연결 문자열을 적습니다.

화면은 Node 24에서 검사합니다.

```
cd web && npm ci
npm run lint && npm run check && npm test && npm run check:api && npm run build
```

흐름 검사는 전체를 띄워 놓고 브라우저로 돌립니다. 검사할 때마다 새 계정이 로컬 DB에 남습니다.

```
docker compose up -d --build --wait
cd web && npx playwright install chromium && npm run e2e
```

화면만 고치면서 볼 때는 `docker compose up -d --wait api`로 나머지를 띄우고 `web/`에서 `API_URL=http://localhost:8080 npm run dev`를 씁니다.

## 코드 읽는 순서

### API

C#과 ASP.NET Core를 처음 읽는다면 아래 순서가 편합니다.
경로는 `api/src/StockGenie.Api/` 기준입니다.

| 순서 | 파일 | 볼 것 |
| --- | --- | --- |
| 1 | `docs/design.md` | 무엇을 왜 이렇게 만들었는지. 경로 표와 규칙이 6절에 있습니다. |
| 2 | `Program.cs` | 실행 파일 하나에 든 하위 명령(`serve`, `seed`, `import`, `openapi`) |
| 3 | `App.cs` | 서버를 조립하는 곳. 필요한 객체를 등록하면 경로 함수의 매개변수로 들어옵니다. |
| 4 | `AppConfig.cs`, `Http/Errors.cs`, `Http/Input.cs` | 환경 변수를 읽는 방법, 예외가 `{ error: { code, message } }` 응답으로 바뀌는 방법, 글자 입력 검사 |
| 5 | `Data/Entities.cs`, `Data/Db.cs` | 표 구조와 EF Core가 그것을 C# 객체로 잇는 방법. `Data/Migrations/`는 도구가 만든 파일입니다. |
| 6 | `Market/TradingDays.cs`, `Market/VirtualMarket.cs` | 거래일 계산, 종목 코드와 날짜만으로 정해지는 가상 시세 |
| 7 | `Forecasting/` | `Features.cs`가 모델의 입력을 만들고 `Forecaster.cs`가 주마다 학습해 예측합니다. `Score.cs`는 단순 예측과 견줍니다. |
| 8 | `Jobs/DailyJob.cs`, `Jobs/DailyWorker.cs` | 빠진 날을 채우는 작업과 그것을 날마다 부르는 작업 |
| 9 | `Stocks/StockRoutes.cs`, `News/` | 로그인 없이 보는 경로. 뉴스 판정은 `Sentiment.cs`에 있습니다. |
| 10 | `Auth/` | 가입과 로그인, 토큰, 로그인 실패 제한 |
| 11 | `Portfolios/` | `Valuation.cs`의 계산을 먼저 읽고 `PriceBook.cs`, `PortfolioRoutes.cs` 순서로 봅니다. |
| 12 | `Import/` | CSV를 읽고 검사해 한 번에 넣는 과정 |
| 13 | `api/tests/StockGenie.Tests/TestApp.cs` | 테스트가 서버를 띄우는 방법. 이어서 `AuthTests.cs`를 읽으면 사용 예가 보입니다. |

### 화면

SvelteKit을 처음 읽는다면 아래 순서가 편합니다.
경로는 `web/src/` 기준입니다. `routes/` 아래의 폴더가 곧 주소이고, `+page.server.ts`는 서버에서, `+page.svelte`는 서버와 브라우저 양쪽에서 돕니다.

| 순서 | 파일 | 볼 것 |
| --- | --- | --- |
| 1 | `routes/stocks/+page.server.ts`, `routes/stocks/+page.svelte` | 화면 하나의 기본 모양. `load`가 가져온 값을 화면이 `data`로 받습니다. |
| 2 | `lib/server/api.ts` | API를 부르는 곳. `schema.d.ts`는 API 명세에서 도구가 만든 타입입니다. |
| 3 | `routes/+layout.svelte`, `app.css` | 모든 화면을 감싸는 틀, 색과 글자 |
| 4 | `routes/stocks/[code]/+page.svelte`, `lib/components/` | 주소에 값이 들어가는 화면. `Answer`, `Marks`, `Score`가 시험지 모양을 그리고 `LineChart`가 그래프를 그립니다. |
| 5 | `routes/news/`, `lib/highlight.ts` | 주소의 검색어로 찾고 근거 낱말에 형광펜을 칠하는 방법 |
| 6 | `lib/server/session.ts`, `lib/server/account.ts`, `lib/server/next.ts` | 로그인 쿠키, 로그인하러 갔다가 보던 화면으로 돌아오는 과정 |
| 7 | `routes/portfolios/[id]/` | 폼 액션. 바꾸는 일은 모두 폼으로 보내므로 스크립트가 없어도 동작합니다. |
| 8 | `web/e2e/` | 브라우저로 처음부터 끝까지 따라가는 검사 |

## 원본 프로젝트

https://github.com/5A-PROJECT/STOCK-GENIE

원본의 코드, 화면, 그림, 학습된 모델은 가져오지 않았습니다.
