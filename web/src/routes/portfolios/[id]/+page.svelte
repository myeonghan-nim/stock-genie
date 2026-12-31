<script lang="ts">
  import { resolve } from '$app/paths'
  import HoldingForm from '#lib/components/HoldingForm.svelte'
  import LineChart from '#lib/components/LineChart.svelte'
  import Split from '#lib/components/Split.svelte'
  import { change, count, money, price, shortDate } from '#lib/format.js'
  import { send } from '#lib/send.js'
  import { untrack } from 'svelte'
  import type { PageProps } from './$types'

  let { data, form }: PageProps = $props()
  const portfolio = $derived(data.portfolio)
  const totals = $derived(portfolio.totals)

  type Refusal = { message: string; values?: NonNullable<typeof form>['values'] }

  /**
   * What each form was last refused for. The page itself remembers only the form sent last.
   * The typed values are needed only when the server drew the page; otherwise the fields still hold them.
   */
  const refusals: Record<string, Refusal | undefined> = $state(untrack(() => (form ? { [form.at]: form } : {})))

  const remember = (at: string) => (message: string | null) => {
    refusals[at] = message === null ? undefined : { message }
  }

  /** For forms that change what is there already: there is nothing more to do in them once the change is saved. */
  const rememberAndFold = (at: string) => (message: string | null, sent: HTMLFormElement) => {
    remember(at)(message)
    const fold = sent.closest('details')
    if (message === null && fold) fold.open = false
  }

  /** Leaves the attribute out instead of setting it to false, which would close what was opened before the scripts arrived. */
  const unfolded = (at: string) => (refusals[at] ? { open: true } : {})

  const won = (value: number) => money(value, 'KRW')
  const signed = (value: number) => (value > 0 ? '+' : '') + won(value)
</script>

<svelte:head><title>{portfolio.name} | 스톡지니</title></svelte:head>

<p><a href={resolve('/portfolios')}>내 포트폴리오</a></p>
<h1>{portfolio.name}</h1>

<div class="tags">
  {#each portfolio.tags as tag (tag)}
    <form method="POST" action="?/untag" {@attach send(remember('tag'))}>
      <input type="hidden" name="tag" value={tag} />
      <span class="tag">{tag}</span>
      <button class="plain note" aria-label="{tag} 태그 떼기">떼기</button>
    </form>
  {/each}
  <form method="POST" action="?/tag" {@attach send(remember('tag'))}>
    <label>
      <span class="hidden-label">새 태그</span>
      <input name="tag" defaultValue={refusals.tag?.values?.tag ?? ''} placeholder="태그" required maxlength="20" size="10" />
    </label>
    <button>붙이기</button>
  </form>
</div>
{#if refusals.tag}<p class="failure" role="alert">{refusals.tag.message}</p>{/if}

{#if portfolio.holdings.length === 0}
  <section>
    <h2>아직 담은 종목이 없습니다</h2>
    <p>아래에서 종목을 담으면 합계와 비중, 평가 금액 그래프가 나옵니다.</p>
  </section>
{:else}
  <section class="totals">
    <div>
      <h2>평가 금액</h2>
      <p class="value number">{won(totals.value_krw)}</p>
      <dl>
        <div><dt>매수 금액</dt><dd class="number">{won(totals.buy_krw)}</dd></div>
        <div><dt>손익</dt><dd class="number">{signed(totals.profit_krw)}</dd></div>
        <div><dt>수익률</dt><dd class="number">{change(totals.profit_rate ?? 0)}</dd></div>
      </dl>
    </div>
    <div class="splits">
      {#if portfolio.by_currency}
        <Split title="통화별 비중" first={['원', portfolio.by_currency.krw]} second={['달러', portfolio.by_currency.usd]} />
      {/if}
      {#if portfolio.by_category}
        <Split title="상품별 비중" first={['주식', portfolio.by_category.stock]} second={['파생상품', portfolio.by_category.derivative]} />
      {/if}
    </div>
  </section>
  <div class="note remarks">
    {#if portfolio.has_virtual}<p>지어낸 종목과 시세가 들어 있습니다.</p>{/if}
    {#each portfolio.fx_rates as rate (rate.is_virtual)}
      <p>
        1달러를 {shortDate(rate.date)}의 {rate.is_virtual ? '가상 환율' : '환율'}
        {count(rate.usd_krw)}원으로 바꿨습니다. 환율이 변해 생긴 손익은 넣지 않았습니다.
      </p>
    {/each}
  </div>

  <section>
    <h2>지금 구성으로 본 평가 금액</h2>
    <p class="note">지금 담은 종목을 그대로 들고 있었다면 날마다 얼마였을지 계산한 값입니다. 그날 실제로 가진 금액이 아닙니다.</p>
    <LineChart
      lines={[{ label: '평가 금액', points: portfolio.trend.map(({ date, value_krw }) => ({ date, value: value_krw })) }]}
      currency="KRW"
    />
    <details>
      <summary>날짜별로 보기</summary>
      <div class="scroll">
        <table>
          <thead><tr><th scope="col">날짜</th><th scope="col">평가 금액</th></tr></thead>
          <tbody>
            {#each portfolio.trend.toReversed() as { date, value_krw } (date)}
              <tr><th scope="row">{shortDate(date)}</th><td class="number">{won(value_krw)}</td></tr>
            {/each}
          </tbody>
        </table>
      </div>
    </details>
  </section>

  <section>
    <h2>담은 종목</h2>
    <ul class="holdings">
      {#each portfolio.holdings as holding (holding.id)}
        {const at = $derived(`edit-${holding.id}`)}
        {const refusal = $derived(refusals[at])}
        <li>
          <div class="row">
            <div>
              {#if holding.stock_code}
                <a href={resolve('/stocks/[code]', { code: holding.stock_code })}><strong>{holding.name}</strong></a>
              {:else}
                <strong>{holding.name}</strong>
              {/if}
              <p class="note">
                {holding.code}, {holding.category === 'stock' ? '주식' : '파생상품'}{holding.stock_code ? '' : ', 직접 적음'}
              </p>
            </div>
            <dl>
              <div><dt>수량</dt><dd class="number">{count(holding.quantity)}주</dd></div>
              <div><dt>매수 가격</dt><dd class="number">{price(holding.buy_price, holding.currency)}</dd></div>
              <div><dt>현재가</dt><dd class="number">{price(holding.current_price, holding.currency)}</dd></div>
              <div><dt>평가 금액</dt><dd class="number">{won(holding.value_krw)}</dd></div>
              <div><dt>손익</dt><dd class="number">{signed(holding.profit_krw)} <small>{change(holding.profit_rate)}</small></dd></div>
            </dl>
          </div>
          <details {...unfolded(at)}>
            <summary>고치거나 빼기</summary>
            <HoldingForm
              id={holding.id}
              kind={holding.stock_code ? 'listed' : 'typed'}
              markets={data.markets}
              values={{ ...holding, manual_price: holding.current_price, ...refusal?.values }}
              message={refusal?.message}
              settled={rememberAndFold(at)}
            />
            {@render remove(at, '?/remove', `${holding.name} 빼기`, '이 종목을 포트폴리오에서 뺍니다.', holding.id)}
          </details>
        </li>
      {/each}
    </ul>
  </section>
{/if}

<section>
  <h2>종목 담기</h2>
  <details open>
    <summary>목록에서 고르기</summary>
    <HoldingForm
      kind="listed"
      markets={data.markets}
      values={refusals['add-listed']?.values}
      message={refusals['add-listed']?.message}
      settled={remember('add-listed')}
    />
  </details>
  <details {...unfolded('add-typed')}>
    <summary>목록에 없는 종목 직접 적기</summary>
    <HoldingForm
      kind="typed"
      markets={data.markets}
      values={refusals['add-typed']?.values}
      message={refusals['add-typed']?.message}
      settled={remember('add-typed')}
    />
  </details>
</section>

<section>
  <h2>포트폴리오 관리</h2>
  <details {...unfolded('rename')}>
    <summary>이름 바꾸기</summary>
    <form class="inline" method="POST" action="?/rename" {@attach send(rememberAndFold('rename'))}>
      {#if refusals.rename}<p class="failure" role="alert">{refusals.rename.message}</p>{/if}
      <label class="field">새 이름 <input name="name" defaultValue={refusals.rename?.values?.name ?? portfolio.name} required maxlength="100" /></label>
      <button>바꾸기</button>
    </form>
  </details>
  {@render remove('delete', '?/delete', '포트폴리오 지우기', '담은 종목과 태그까지 모두 지웁니다. 되돌릴 수 없습니다.')}
  {#if refusals.delete}<p class="failure" role="alert">{refusals.delete.message}</p>{/if}
</section>

<!-- Asks once more by opening, which also works before any script has loaded. -->
{#snippet remove(at: string, action: string, label: string, warning: string, id?: number)}
  <details class="remove">
    <summary>{label}</summary>
    <form class="inline" method="POST" {action} {@attach send(remember(at))}>
      {#if id !== undefined}<input type="hidden" name="id" value={id} />{/if}
      <p>{warning}</p>
      <button>{label}</button>
    </form>
  </details>
{/snippet}

<style>
  h1 {
    margin-top: 0.4rem;
  }

  section {
    margin-top: 3.5rem;
  }

  h2 {
    margin-bottom: 0.75rem;
  }

  .tags {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 0.75rem 1.5rem;
    margin-top: 1rem;
  }

  .tags form {
    display: flex;
    align-items: center;
    gap: 0.4rem;
  }

  .tags form:last-child {
    gap: 0;
  }

  .tags input,
  .tags button:not(.plain) {
    padding-block: 0.3rem;
  }

  .tag::before {
    content: '#';
  }

  .tags + .failure {
    margin-top: 1rem;
  }

  .totals {
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
    gap: 2.5rem 4rem;
  }

  .value {
    margin-bottom: 0.75rem;
    font-size: clamp(1.8rem, 1.2rem + 2.5vw, 2.75rem);
    font-weight: 700;
    line-height: 1.2;
    letter-spacing: -0.03em;
    white-space: normal;
  }

  .splits {
    display: grid;
    align-content: start;
    gap: 1.5rem;
  }

  dl div {
    display: flex;
    justify-content: space-between;
    gap: 1rem;
  }

  dt {
    color: var(--pencil);
  }

  .remarks {
    margin-top: 1.25rem;
  }

  section > .note {
    margin-bottom: 1rem;
  }

  .holdings li {
    padding-block: 1.1rem;
    border-top: 1px solid var(--rule);
  }

  .row {
    display: grid;
    grid-template-columns: minmax(0, 2fr) minmax(0, 5fr);
    gap: 0.75rem 2rem;
  }

  .row dl {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(7.5rem, 1fr));
    gap: 0.5rem 1.25rem;
  }

  .row dl div {
    display: block;
  }

  .row dt {
    font-size: 0.85rem;
  }

  .row dd {
    overflow-wrap: anywhere;
    white-space: normal;
  }

  small {
    display: block;
    font-size: 0.85rem;
  }

  details {
    margin-top: 0.6rem;
  }

  summary {
    width: fit-content;
    cursor: pointer;
    text-decoration: underline;
    text-decoration-thickness: 1px;
    text-underline-offset: 0.35em;
  }

  .inline {
    display: flex;
    flex-wrap: wrap;
    align-items: end;
    gap: 0.75rem 1rem;
    margin-block: 0.75rem 1.25rem;
  }

  .inline p {
    width: 100%;
  }

  @media (max-width: 48rem) {
    .totals,
    .row {
      grid-template-columns: minmax(0, 1fr);
    }
  }
</style>
