<script lang="ts">
  import { resolve } from '$app/paths'
  import Answer from '#lib/components/Answer.svelte'
  import Marks from '#lib/components/Marks.svelte'
  import NewsSearch from '#lib/components/NewsSearch.svelte'
  import Score from '#lib/components/Score.svelte'
  import { longDate } from '#lib/format.js'
  import type { PageProps } from './$types'

  let { data }: PageProps = $props()

  // Only days that were predicted and have closed can be graded.
  const graded = $derived(data.example?.chart.filter((point) => point.actual !== null && point.predicted !== null) ?? [])
  const right = $derived(graded.filter((point) => point.hit).length)
  const next = $derived(data.example?.chart.at(-1))
</script>

<svelte:head><title>스톡지니: 예측하고 채점하는 주식 공부</title></svelte:head>

{#if data.example && next}
  {const { stock, currency } = $derived(data.example)}
  <section class="question">
    <div>
      <h1><a href={resolve('/stocks/[code]', { code: stock.code })}>{stock.name}</a>의 {longDate(next.date)} 종가는 얼마일까요?</h1>
      {#if stock.predicted_close !== null}
        <Answer predicted={stock.predicted_close} close={stock.close} direction={stock.direction} {currency} />
      {/if}
    </div>
    <div class="grading">
      <Marks hits={graded.map((point) => point.hit)} animated />
      <p>
        지난 {graded.length}번의 답 가운데 오르고 내리는 방향을 {right}번 맞혔습니다.
        {#if data.markets[0]?.is_virtual}<span class="note">지어낸 종목과 시세입니다.</span>{/if}
      </p>
    </div>
  </section>
{:else}
  <h1>아직 채점할 시세가 없습니다</h1>
{/if}

<section class="about">
  <h2>답을 적고, 다음 날 채점합니다</h2>
  <p>
    스톡지니는 지난 시세로 종목마다 다음 거래일의 종가를 적어 둡니다. 시장이 끝나면 실제 종가와 맞춰 보고, 틀린 답도 지우지 않습니다. 동전을 던진 것과
    비슷한 점수가 나와도 그대로 보여 줍니다.
  </p>
</section>

<section>
  <h2>시장별 점수</h2>
  <p>오르고 내리는 방향을 맞힌 비율을 100점 만점으로 적었습니다.</p>
  <ul class="markets">
    {#each data.markets as market (market.market)}
      <li>
        <a href="{resolve('/stocks')}?market={encodeURIComponent(market.market)}">{market.market}</a>
        <span class="note">{market.is_virtual ? '가상 시장' : '직접 넣은 시장'}, {market.currency === 'KRW' ? '원화' : '달러'} 종목 {market.count}개</span>
        {#if market.score?.direction_hit_rate != null}
          <Score rate={market.score.direction_hit_rate} />
        {/if}
      </li>
    {/each}
  </ul>
</section>

<section>
  <h2>뉴스에 줄 긋기</h2>
  <p>뉴스를 찾아 호재와 악재로 나누고, 그렇게 본 까닭이 된 말에 형광펜을 칠합니다.</p>
  <NewsSearch />
</section>

<style>
  .question {
    display: grid;
    grid-template-columns: minmax(0, 7fr) minmax(0, 4fr);
    gap: 2.5rem 4rem;
    align-items: end;
    margin-top: 0;
  }

  h1 {
    margin-bottom: 1.75rem;
    text-wrap: balance;
  }

  .grading {
    display: grid;
    gap: 1rem;
    font-size: 1rem;
  }

  /* Ten in a row, so that they can be counted. */
  .grading :global(.marks) {
    max-width: 12em;
    font-size: 1.6rem;
  }

  section {
    margin-top: 4.5rem;
  }

  section > p {
    max-width: 40rem;
    margin-block: 0.75rem 1.25rem;
  }

  .markets {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
    gap: 2rem;
    margin-top: 1.25rem;
  }

  .markets li {
    --score-size: 4rem;
    display: grid;
    justify-items: start;
    gap: 0.35rem;
  }

  .markets li > a {
    font-size: 1.1rem;
    font-weight: 700;
  }

  .markets :global(.score) {
    margin-top: 0.75rem;
  }

  @media (max-width: 48rem) {
    .question {
      grid-template-columns: minmax(0, 1fr);
    }

    section {
      margin-top: 3.5rem;
    }
  }
</style>
