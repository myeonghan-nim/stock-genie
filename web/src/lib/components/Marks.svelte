<script lang="ts">
  type Props = {
    /** Oldest first; null for a day on which the price did not move. */
    hits: (boolean | null)[]
    /** Draws the marks one after another, as if they were being graded now. */
    animated?: boolean
  }
  let { hits, animated = false }: Props = $props()

  const right = $derived(hits.filter((hit) => hit).length)
  const graded = $derived(hits.filter((hit) => hit !== null).length)
</script>

<div class={['marks', { animated }]} role="img" aria-label="최근 {graded}번 중 {right}번 맞힘">
  {#each hits as hit, i (i)}
    <!-- Turned a little differently each time: a hand never draws the same circle twice. -->
    <svg viewBox="0 0 24 24" style:--turn="{hit ? (i * 67) % 360 : ((i * 7) % 15) - 7}deg" style:--order={i}>
      {#if hit}
        <path pathLength="1" d="M14 3.6C8 2.2 3.4 6.2 3.4 12.2c0 5 4 8.6 8.8 8.4 5-.2 8.6-4 8.4-9C20.4 7 17 4.2 11.8 4.2" />
      {:else if hit === false}
        <path pathLength="1" d="M18.5 3.5C15 9 10.5 15 5 20.5" />
      {:else}
        <circle cx="12" cy="12" r="1.5" />
      {/if}
    </svg>
  {/each}
</div>

<style>
  .marks {
    display: flex;
    flex-wrap: wrap;
    gap: var(--mark-gap, 0.2em);
  }

  svg {
    width: 1em;
    height: 1em;
    rotate: var(--turn);
    fill: none;
    stroke: var(--grade);
    stroke-width: 2.4;
    stroke-linecap: round;
  }

  circle {
    fill: var(--grade);
    stroke: none;
  }

  @media (prefers-reduced-motion: no-preference) {
    .animated path {
      stroke-dasharray: 1;
      animation: draw 0.25s calc(0.3s + var(--order) * 22ms) ease-out backwards;
    }
  }

  @keyframes draw {
    from {
      stroke-dashoffset: 1;
      opacity: 0;
    }
  }
</style>
