<script lang="ts">
  import { money, shortDate, type Currency } from '#lib/format.js'
  import { createChart, LineSeries, LineStyle } from 'lightweight-charts'

  type Line = {
    label: string
    points: { date: string; value: number }[]
    /** Drawn with the model's pen instead of in print. */
    predicted?: boolean
  }
  let { lines, currency }: { lines: Line[]; currency: Currency } = $props()

  function draw(container: HTMLElement) {
    const color = (name: string) => getComputedStyle(container).getPropertyValue(name)
    const chart = createChart(container, {
      autoSize: true,
      // The page scrolls instead; sixty days always fit.
      handleScroll: false,
      handleScale: false,
      layout: {
        // The footer has the notice that the licence asks for; the logo's link would carry the address of this page.
        attributionLogo: false,
        background: { color: 'transparent' },
        textColor: color('--pencil'),
        fontFamily: getComputedStyle(container).fontFamily,
      },
      grid: { vertLines: { visible: false }, horzLines: { color: color('--rule') } },
      rightPriceScale: { borderVisible: false },
      timeScale: { borderColor: color('--print'), fixLeftEdge: true, fixRightEdge: true, lockVisibleTimeRangeOnResize: true },
      localization: {
        locale: 'ko-KR',
        priceFormatter: (price: number) => money(price, currency),
        timeFormatter: (time: unknown) => shortDate(String(time)),
      },
    })
    for (const { points, predicted } of lines) {
      chart
        .addSeries(LineSeries, {
          color: color(predicted ? '--pen' : '--print'),
          lineStyle: predicted ? LineStyle.Dashed : LineStyle.Solid,
          lineWidth: 2,
          priceLineVisible: false,
          lastValueVisible: false,
        })
        .setData(points.map(({ date, value }) => ({ time: date, value })))
    }
    chart.timeScale().fitContent()
    return () => chart.remove()
  }
</script>

<figure>
  <figcaption>
    {#each lines as { label, predicted } (label)}
      <span class={{ predicted }}>{label}</span>
    {/each}
  </figcaption>
  <div class="chart" {@attach draw}></div>
</figure>

<style>
  figcaption {
    display: flex;
    flex-wrap: wrap;
    gap: 0.25rem 1.5rem;
    margin-bottom: 0.5rem;
  }

  figcaption span::before {
    display: inline-block;
    width: 1.75rem;
    margin-right: 0.5rem;
    border-top: 3px solid var(--print);
    vertical-align: middle;
    content: '';
  }

  .predicted {
    color: var(--pen);
  }

  figcaption .predicted::before {
    border-top: 3px dashed var(--pen);
  }

  .chart {
    height: clamp(15rem, 40vw, 22rem);
  }
</style>
