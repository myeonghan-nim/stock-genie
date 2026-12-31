<script lang="ts">
  import { money, price, type Currency } from '#lib/format.js'

  type Props = { predicted: number; close: number; direction: 'up' | 'down' | 'flat' | null; currency: Currency }
  let { predicted, close, direction, currency }: Props = $props()

  const words = { up: '보다 ▲ 오른다', down: '보다 ▼ 내린다', flat: ' 그대로라' }
  // Rounded alike, two different prices would contradict the direction below them.
  const show = $derived(predicted !== close && money(predicted, currency) === money(close, currency) ? price : money)
</script>

<!-- The answer box of an exam paper, filled in with a pen. -->
<div class="answer">
  <p class="label">답</p>
  <p class="value">{show(predicted, currency)}</p>
</div>
<p class="note">직전 종가 {show(close, currency)}{direction ? words[direction] : ''}고 봤습니다.</p>

<style>
  .answer {
    display: flex;
    width: fit-content;
    max-width: 100%;
    border: 2px solid var(--print);
    background: #fff;
  }

  .label {
    display: grid;
    place-items: center;
    padding-inline: 1rem;
    border-right: 2px solid var(--print);
    font-weight: 700;
  }

  .value {
    padding: 0.35rem 1.75rem 0.15rem 1.25rem;
    color: var(--pen);
    font-family: var(--hand);
    font-size: clamp(3rem, 2rem + 4.5vw, 4.75rem);
    line-height: 1;
    white-space: nowrap;
  }

  .note {
    margin-top: 0.75rem;
  }
</style>
