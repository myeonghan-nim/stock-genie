<script lang="ts">
  import { money, shortDate, type Currency } from '#lib/format.js'
  import { createChart, LineSeries, LineStyle } from 'lightweight-charts'

  type Point = { date: string; actual: number | null; predicted: number | null }
  let { points, currency }: { points: Point[]; currency: Currency } = $props()

  function draw(container: HTMLElement) {
    const color = (name: string) => getComputedStyle(container).getPropertyValue(name)
    const chart = createChart(container, {
      autoSize: true,
      // The page scrolls instead; sixty days always fit.
      handleScroll: false,
      handleScale: false,
      layout: {
        background: { color: 'transparent' },
        textColor: color('--pencil'),
        fontFamily: getComputedStyle(container).fontFamily,
      },
      grid: { vertLines: { visible: false }, horzLines: { color: color('--rule') } },
      rightPriceScale: { borderVisible: false },
      timeScale: { borderColor: color('--print'), fixLeftEdge: true, fixRightEdge: true },
      localization: {
        locale: 'ko-KR',
        priceFormatter: (price: number) => money(price, currency),
        timeFormatter: (time: unknown) => shortDate(String(time)),
      },
    })
    const line = (key: 'actual' | 'predicted') =>
      points.flatMap((point) => (point[key] === null ? [] : [{ time: point.date, value: point[key] }]))
    chart
      .addSeries(LineSeries, { color: color('--print'), lineWidth: 2, priceLineVisible: false, lastValueVisible: false })
      .setData(line('actual'))
    chart
      .addSeries(LineSeries, {
        color: color('--pen'),
        lineWidth: 2,
        lineStyle: LineStyle.Dashed,
        priceLineVisible: false,
        lastValueVisible: false,
      })
      .setData(line('predicted'))
    chart.timeScale().fitContent()
    return () => chart.remove()
  }
</script>

<figure>
  <figcaption>
    <span class="actual">실제 종가</span>
    <span class="predicted">하루 전에 적은 답</span>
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
