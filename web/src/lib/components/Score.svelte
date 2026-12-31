<script lang="ts">
  /** The big number a teacher writes on the paper: how often the direction was right. */
  let { rate }: { rate: number } = $props()
</script>

<p class="score">
  <span class="value">{rate.toFixed(1)}</span><span class="unit">점</span>
  <svg viewBox="0 0 120 14" preserveAspectRatio="none" aria-hidden="true">
    <path d="M3 5C40 2.5 80 2 117 4M9 11.5C45 8.5 82 8 112 10" />
  </svg>
</p>

<style>
  .score {
    display: inline-block;
    color: var(--grade);
    font-family: var(--hand);
    font-size: var(--score-size, 6rem);
    line-height: 0.8;
    white-space: nowrap;
    rotate: -3deg;
  }

  .unit {
    margin-left: 0.08em;
    font-size: 0.5em;
  }

  svg {
    display: block;
    width: 100%;
    height: 0.16em;
    fill: none;
    stroke: currentColor;
    stroke-width: 2.2;
    stroke-linecap: round;
  }
</style>
