<script lang="ts">
  import { resolve } from '$app/paths'
  import Errors from '#lib/components/Errors.svelte'
  import Marks from '#lib/components/Marks.svelte'
  import Score from '#lib/components/Score.svelte'
  import { change, forPair, money, shortDate } from '#lib/format.js'
  import type { PageProps } from './$types'

  let { data }: PageProps = $props()
  const words = { up: '▲ 오름', down: '▼ 내림', flat: '그대로' }
</script>

<svelte:head><title>{data.list ? `${data.list.market} 시장의 예측` : '종목'} | 스톡지니</title></svelte:head>

{#if !data.list}
  <h1>아직 종목이 없습니다</h1>
  <p>서버에서 seed 명령을 실행하면 가상 종목이 들어갑니다.</p>
{:else}
  {const { market, currency, is_virtual, score, stocks } = $derived(data.list)}
  <nav aria-label="시장">
    {#each data.markets as { name } (name)}
      <a href="{resolve('/stocks')}?market={encodeURIComponent(name)}" aria-current={name === market ? 'page' : undefined}>{name}</a>
    {/each}
  </nav>

  <div class="head">
    <div>
      <h1>{market} 시장의 다음 종가</h1>
      <p class="note">
        {is_virtual ? '지어낸 종목과 시세입니다.' : '직접 넣은 시세입니다.'}
        {#if stocks[0]}{shortDate(stocks[0].date)} 종가까지 보고 예측했습니다.{/if}
      </p>
      {#if score}
        <div class="errors">
          <h2>얼마나 벗어났나</h2>
          <Errors count={score.count} errorRate={score.error_rate} naiveErrorRate={score.naive_error_rate} />
        </div>
      {/if}
    </div>
    {#if score?.direction_hit_rate != null}
      <div class="score">
        <Score rate={score.direction_hit_rate} />
        <p class="note">방향을 맞힌 비율</p>
      </div>
    {/if}
  </div>

  <table>
    <thead>
      <tr>
        <th scope="col">종목과 최근 채점</th>
        <th scope="col" class="wide">전일 종가</th>
        <th scope="col" class="wide">시가</th>
        <th scope="col">종가</th>
        <th scope="col">예측</th>
      </tr>
    </thead>
    <tbody>
      {#each stocks as stock (stock.code)}
        <tr>
          <th scope="row">
            <a href={resolve('/stocks/[code]', { code: stock.code })}>{stock.name}</a>
            {#if stock.recent_hits.length > 0}<Marks hits={stock.recent_hits} />{/if}
          </th>
          <td class="number wide">{stock.previous_close === null ? '없음' : money(stock.previous_close, currency)}</td>
          <td class="number wide">{money(stock.open, currency)}</td>
          <td class="number">
            {money(stock.close, currency)}
            {#if stock.change_rate !== null}<small>{change(stock.change_rate)}</small>{/if}
          </td>
          <td class="number predicted">
            {#if stock.predicted_close !== null && stock.direction}
              {forPair(stock.predicted_close, stock.close, currency)(stock.predicted_close, currency)}
              <small>{words[stock.direction]}</small>
            {:else}
              <span class="note">시세가 60일보다 짧음</span>
            {/if}
          </td>
        </tr>
      {/each}
    </tbody>
  </table>
{/if}

<style>
  nav {
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem;
    margin-bottom: 2rem;
  }

  nav a {
    padding: 0.3rem 1rem;
    border: 1.5px solid var(--print);
    text-decoration: none;
  }

  nav a[aria-current] {
    background: var(--print);
    color: #fff;
    font-weight: 700;
  }

  .head {
    display: flex;
    flex-wrap: wrap;
    align-items: end;
    justify-content: space-between;
    gap: 2rem;
    margin-bottom: 2.5rem;
  }

  .errors {
    max-width: 27rem;
    margin-top: 1.25rem;
  }

  .errors h2 {
    margin-bottom: 0.6rem;
  }

  .score {
    padding-inline: 1rem;
    text-align: center;
  }

  .score p:last-child {
    margin-top: 0.75rem;
  }

  table {
    width: 100%;
    border-collapse: collapse;
  }

  th,
  td {
    padding: 0.8rem 0 0.8rem 1.25rem;
    border-bottom: 1px solid var(--rule);
    text-align: right;
    vertical-align: top;
  }

  th:first-child {
    padding-left: 0;
    text-align: left;
  }

  thead th {
    padding-block: 0.5rem;
    border-bottom: 2px solid var(--print);
    font-size: 0.9rem;
  }

  tbody th {
    font-weight: 700;
  }

  tbody :global(.marks) {
    --mark-gap: 0.12em;
    margin-top: 0.3rem;
    font-size: 1rem;
  }

  small {
    display: block;
    font-size: 0.85rem;
  }

  .predicted {
    color: var(--pen);
  }

  .predicted .note {
    white-space: normal;
  }

  @media (max-width: 48rem) {
    .wide {
      display: none;
    }

    th,
    td {
      padding-left: 0.6rem;
    }

    tbody :global(.marks) {
      font-size: 0.75rem;
    }
  }
</style>
