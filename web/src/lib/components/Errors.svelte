<script lang="ts">
  type Props = { count: number; errorRate: number; naiveErrorRate: number }
  let { count, errorRate, naiveErrorRate }: Props = $props()

  const verdict = $derived(
    errorRate < naiveErrorRate
      ? '모델의 답이 조금이라도 더 가까웠습니다.'
      : errorRate > naiveErrorRate
        ? '아무것도 배우지 않은 답이 더 가까웠습니다.'
        : '두 답이 똑같이 벗어났습니다.',
  )
</script>

<dl>
  <div>
    <dt class="pen">모델의 답</dt>
    <dd class="number">{errorRate.toFixed(3)}%</dd>
  </div>
  <div>
    <dt>“직전 종가 그대로”라는 답</dt>
    <dd class="number">{naiveErrorRate.toFixed(3)}%</dd>
  </div>
</dl>
<p class="note">답 {count}개가 실제 종가에서 벗어난 정도의 평균입니다. {verdict}</p>

<style>
  dl {
    display: grid;
    gap: 0.35rem;
    margin-bottom: 0.6rem;
  }

  div {
    display: flex;
    justify-content: space-between;
    gap: 1rem;
  }

  dd {
    font-weight: 700;
  }

  .pen {
    color: var(--pen);
  }
</style>
