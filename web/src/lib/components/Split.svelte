<script lang="ts">
  /** Two shares of a whole. The API makes them add up to 100. */
  type Props = { title: string; first: [label: string, percent: number]; second: [label: string, percent: number] }
  let { title, first, second }: Props = $props()
</script>

<div>
  <h3>{title}</h3>
  <div class="bar" aria-hidden="true"><span style:width="{first[1]}%"></span></div>
  <p class="labels">
    <span>{first[0]} <strong class="number">{first[1].toFixed(1)}%</strong></span>
    <span>{second[0]} <strong class="number">{second[1].toFixed(1)}%</strong></span>
  </p>
</div>

<style>
  h3 {
    font-size: 1rem;
  }

  .bar {
    height: 1.25rem;
    margin-block: 0.4rem;
    border: 1.5px solid var(--print);
  }

  .bar span {
    display: block;
    height: 100%;
    background: var(--print);
  }

  .labels {
    display: flex;
    justify-content: space-between;
    gap: 1rem;
  }
</style>
