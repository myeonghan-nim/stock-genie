<script lang="ts">
  import { send } from '#lib/send.js'

  type Values = Partial<
    Record<'stock_code' | 'name' | 'code' | 'currency' | 'category' | 'quantity' | 'buy_price' | 'manual_price', string | number | null>
  >
  type Props = {
    kind: 'listed' | 'typed'
    markets: { market: string; currency: string; stocks: { code: string; name: string }[] }[]
    /** What the fields start with: the holding being changed, or what was typed before a refusal. */
    values?: Values
    /** The number of the holding being changed; without it a new one is added. */
    id?: number
    message?: string
    settled?: (message: string | null, form: HTMLFormElement) => void
  }
  let { kind, markets, values = {}, id, message, settled }: Props = $props()
</script>

<form method="POST" action={id === undefined ? '?/add' : '?/edit'} {@attach send(settled)}>
  <input type="hidden" name="kind" value={kind} />
  {#if id !== undefined}<input type="hidden" name="id" value={id} />{/if}
  {#if message}<p class="failure" role="alert">{message}</p>{/if}

  {#if kind === 'listed'}
    <label class="field">
      종목
      <select name="stock_code" defaultValue={values.stock_code ?? ''} required>
        <option value="" disabled>고르세요</option>
        {#each markets as { market, currency, stocks } (market)}
          <optgroup label="{market} ({currency === 'KRW' ? '원' : '달러'})">
            {#each stocks as { code, name } (code)}<option value={code}>{name}</option>{/each}
          </optgroup>
        {/each}
      </select>
    </label>
  {:else}
    <label class="field">이름 <input name="name" defaultValue={values.name ?? ''} required maxlength="100" /></label>
    <label class="field">코드 <input name="code" defaultValue={values.code ?? ''} required maxlength="20" /></label>
    <label class="field">
      통화
      <select name="currency" defaultValue={values.currency ?? 'KRW'}>
        <option value="KRW">원</option>
        <option value="USD">달러</option>
      </select>
    </label>
    <label class="field">
      상품
      <select name="category" defaultValue={values.category ?? 'stock'}>
        <option value="stock">주식</option>
        <option value="derivative">파생상품</option>
      </select>
    </label>
  {/if}
  <label class="field">
    수량
    <input name="quantity" type="number" defaultValue={values.quantity ?? ''} required min="1" max="1000000000" step="1" />
  </label>
  <label class="field">
    매수 가격(한 주)
    <input name="buy_price" type="number" defaultValue={values.buy_price ?? ''} required min="0.0001" max="1000000000" step="0.0001" />
  </label>
  {#if kind === 'typed'}
    <label class="field">
      현재가(한 주)
      <input name="manual_price" type="number" defaultValue={values.manual_price ?? ''} required min="0.0001" max="1000000000" step="0.0001" />
    </label>
  {/if}
  <button>{id === undefined ? '담기' : '고치기'}</button>
</form>

<style>
  form {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(11rem, 100%), 1fr));
    align-items: end;
    gap: 1rem;
    margin-block: 1rem 1.5rem;
  }

  .failure {
    grid-column: 1 / -1;
  }

  button {
    justify-self: start;
  }
</style>
