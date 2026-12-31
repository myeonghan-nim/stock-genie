<script lang="ts">
  import { resolve } from '$app/paths'
  import Answer from '#lib/components/Answer.svelte'
  import Errors from '#lib/components/Errors.svelte'
  import LineChart from '#lib/components/LineChart.svelte'
  import Marks from '#lib/components/Marks.svelte'
    import Score from '#lib/components/Score.svelte'
  import { change, count, largeMoney, longDate, money, shortDate } from '#lib/format.js'
  import type { PageProps } from './$types'

  let { data }: PageProps = $props()
  const stock = $derived(data.stock)
  const graded = $derived(data.chart.filter((point) => point.actual !== null && point.predicted !== null))
  const next = $derived(data.chart.at(-1))

  const points = (key: 'actual' | 'predicted') =>
    data.chart.flatMap(({ date, [key]: value }) => (value === null ? [] : [{ date, value }]))
  const lines = $derived([
    { label: '실제 종가', points: points('actual') },
    { label: '하루 전에 적은 답', points: points('predicted'), predicted: true },
  ])

  const facts = $derived.by(() => {
    const { currency } = stock
    const price = (value: number) => money(value, currency)
    const or = <T,>(value: T | null, show: (value: T) => string) => (value === null ? '없음' : show(value))
    return [
      ['시가', price(stock.open)],
      ['당일 범위', `${price(stock.low)}에서 ${price(stock.high)}`],
      ['52주 범위', `${price(stock.year_low)}에서 ${price(stock.year_high)}`],
      ['1년 변동률', or(stock.year_change_rate, change)],
      ['거래량', `${count(stock.volume)}주`],
      ['3개월 평균 거래량', `${count(stock.average_volume)}주`],
      ['시가총액', or(stock.market_cap, (value) => largeMoney(value, currency))],
      ['발행 주식', or(stock.shares_outstanding, (value) => `${count(value)}주`)],
      ['주당순이익(EPS)', or(stock.eps, price)],
      ['주가수익비율(PER)', or(stock.per, (value) => `${value.toFixed(2)}배`)],
      ['배당률', or(stock.dividend_yield, (value) => `${value.toFixed(2)}%`)],
      ['매출', or(stock.revenue, (value) => largeMoney(value, currency))],
      ['베타(시장 평균과 견준 움직임)', or(stock.beta, (value) => value.toFixed(2))],
    ] as const
  })
</script>

<svelte:head><title>{stock.name}의 예측과 채점 | 스톡지니</title></svelte:head>

<p>
  <a href="{resolve('/stocks')}?market={encodeURIComponent(stock.market)}">{stock.market} 시장</a>
</p>
<h1>{stock.name}</h1>
<p class="note">{stock.code}, {stock.is_virtual ? '지어낸 종목과 시세' : '직접 넣은 시세'}</p>

<p class="close">
  <strong class="number">{money(stock.close, stock.currency)}</strong>
  {#if stock.change_rate !== null}<span class="number">{change(stock.change_rate)}</span>{/if}
  <span class="note">{shortDate(stock.date)} 종가</span>
</p>

<section class="question">
  <div>
    {#if next && stock.predicted_close !== null}
      <h2>{longDate(next.date)} 종가는 얼마일까요?</h2>
      <Answer predicted={stock.predicted_close} close={stock.close} direction={stock.direction} currency={stock.currency} />
    {:else}
      <h2>아직 답을 적지 않았습니다</h2>
      <p>시세가 60거래일은 쌓여야 예측합니다.</p>
    {/if}
  </div>
  {#if stock.score?.direction_hit_rate != null}
    <div class="score">
      <Score rate={stock.score.direction_hit_rate} />
      <p class="note">방향을 맞힌 비율</p>
    </div>
  {/if}
</section>

{#if stock.score}
  <section class="grading">
    <div>
      <h2>지난 {graded.length}번의 채점</h2>
      <Marks hits={graded.map((point) => point.hit)} animated />
      <p class="note">동그라미는 오르고 내리는 방향을 맞힌 날, 빗금은 틀린 날, 점은 종가가 그대로였던 날입니다. 왼쪽 위가 가장 오래된 날입니다.</p>
    </div>
    <div>
      <h2>얼마나 벗어났나</h2>
      <Errors count={stock.score.count} errorRate={stock.score.error_rate} naiveErrorRate={stock.score.naive_error_rate} />
    </div>
  </section>
{/if}

<section>
  <h2>실제 종가와 답</h2>
  <LineChart {lines} currency={stock.currency} />
  <details>
    <summary>날짜별로 보기</summary>
    <div class="scroll">
      <table>
        <thead>
          <tr><th scope="col">날짜</th><th scope="col">실제</th><th scope="col">답</th><th scope="col">방향</th></tr>
        </thead>
        <tbody>
          {#each data.chart.toReversed() as point (point.date)}
            <tr>
              <th scope="row">{shortDate(point.date)}</th>
              <td class="number">{point.actual === null ? '아직 모름' : money(point.actual, stock.currency)}</td>
              <td class="number pen">{point.predicted === null ? '없음' : money(point.predicted, stock.currency)}</td>
              <td>{point.hit === null ? '' : point.hit ? '맞힘' : '틀림'}</td>
            </tr>
          {/each}
        </tbody>
      </table>
    </div>
  </details>
</section>

<section>
  <h2>종목 정보</h2>
  <dl>
    {#each facts as [label, value] (label)}
      <div>
        <dt>{label}</dt>
        <dd class="number">{value}</dd>
      </div>
    {/each}
  </dl>
</section>

<style>
  h1 {
    margin-top: 0.25rem;
  }

  .close {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    gap: 0.25rem 1rem;
    margin-top: 1rem;
  }

  .close strong {
    font-size: 1.6rem;
  }

  section {
    margin-top: 3.5rem;
  }

  h2 {
    margin-bottom: 1rem;
  }

  .question {
    display: flex;
    flex-wrap: wrap;
    align-items: end;
    justify-content: space-between;
    gap: 2.5rem;
  }

  .score {
    padding-inline: 1rem;
    text-align: center;
  }

  .score p:last-child {
    margin-top: 0.75rem;
  }

  .grading {
    display: grid;
    grid-template-columns: minmax(0, 7fr) minmax(0, 5fr);
    gap: 2.5rem 4rem;
  }

  /* Twenty in a row, or ten where there is less room, so that they can be counted. */
  .grading :global(.marks) {
    max-width: 24em;
    margin-bottom: 1rem;
    font-size: 1.4rem;
  }

  details {
    margin-top: 1rem;
  }

  summary {
    width: fit-content;
    cursor: pointer;
    text-decoration: underline;
    text-underline-offset: 0.35em;
  }

  .scroll {
    max-height: 24rem;
    margin-top: 0.75rem;
    overflow-y: auto;
  }

  table {
    width: min(100%, 36rem);
    border-collapse: collapse;
  }

  th,
  td {
    padding: 0.35rem 0;
    text-align: right;
    font-weight: 400;
  }

  th:first-child {
    text-align: left;
  }

  thead th {
    font-weight: 700;
  }

  .pen {
    color: var(--pen);
  }

  dl {
    columns: 2;
    column-gap: 4rem;
  }

  dl div {
    display: flex;
    flex-wrap: wrap;
    justify-content: space-between;
    gap: 0 1rem;
    padding-block: 0.45rem;
    break-inside: avoid;
  }

  dt {
    color: var(--pencil);
  }

  dd {
    margin-left: auto;
  }

  @media (max-width: 48rem) {
    .grading {
      grid-template-columns: minmax(0, 1fr);
    }

    .grading :global(.marks) {
      max-width: 12em;
      font-size: 1.6rem;
    }

    dl {
      columns: 1;
    }
  }
</style>
