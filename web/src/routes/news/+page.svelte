<script lang="ts">
  import { resolve } from '$app/paths'
  import NewsSearch from '#lib/components/NewsSearch.svelte'
  import { longDate } from '#lib/format.js'
  import { highlight } from '#lib/highlight.js'
  import type { PageProps } from './$types'

  let { data }: PageProps = $props()

  const names = { good: '호재', bad: '악재', neutral: '중립' }
  const search = (query: string, verdict?: string) => new URLSearchParams({ query, ...(verdict && { verdict }) }).toString()
  const most = $derived(data.news?.words[0]?.count ?? 1)
</script>

<svelte:head><title>{data.query ? `${data.query} 뉴스` : '뉴스'} | 스톡지니</title></svelte:head>

<h1>{data.query ? `“${data.query}” 뉴스` : '어떤 뉴스를 찾을까요?'}</h1>
<div class="search"><NewsSearch query={data.query} /></div>

{#if data.refusal}
  <p role="alert">{data.refusal}</p>
{:else if !data.news}
  <p>종목 이름이나 낱말로 찾으면 호재와 악재로 나누어 보여 줍니다. 뉴스는 모두 지어낸 예시입니다.</p>
{:else if data.news.total === 0}
  <p>이 말이 들어간 뉴스가 없습니다. “반도체”나 “신약”처럼 짧은 낱말로 찾아 보세요.</p>
{:else}
  {const { news, query, only } = $derived(data)}
  <section>
    <h2 class="hidden-label">판정</h2>
    <div class="bar" aria-hidden="true">
      {#each ['good', 'neutral', 'bad'] as const as verdict (verdict)}
        {#if news[verdict] > 0}<span class={verdict} style:flex-grow={news[verdict]}></span>{/if}
      {/each}
    </div>
    <ul class="verdicts">
      <li><a href="{resolve('/news')}?{search(query)}" aria-current={only ? undefined : 'true'}>모두 {news.total}</a></li>
      {#each ['good', 'neutral', 'bad'] as const as verdict (verdict)}
        <li>
          <a href="{resolve('/news')}?{search(query, verdict)}" aria-current={only === verdict ? 'true' : undefined}>
            <span class="swatch {verdict}"></span>{names[verdict]}
            {news[verdict]}
          </a>
        </li>
      {/each}
    </ul>
    {#if news.total >= 100}<p class="note">최신 뉴스 100건까지만 찾습니다.</p>{/if}
  </section>

  <div class="columns">
    <section>
      <h2>{only ? `${names[only]}로 본 뉴스` : '찾은 뉴스'}</h2>
      {#each news.items as item (item.id)}
        <article>
          <p class="note">
            <strong class="verdict {item.verdict}">{names[item.verdict]}</strong>
            {longDate(item.published_on)}
            {#if item.stock_code}<a href={resolve('/stocks/[code]', { code: item.stock_code })}>{item.stock_name}</a>{/if}
          </p>
          <h3>{@render marked(item.title, item)}</h3>
          <p>{@render marked(item.summary, item)}</p>
        </article>
      {:else}
        <p>{only ? names[only] : ''}로 본 뉴스가 없습니다.</p>
      {/each}
    </section>

    <aside>
      <h2>자주 나온 낱말</h2>
      <ul class="words">
        {#each news.words as { word, count } (word)}
          <li><a href="{resolve('/news')}?{search(word)}" style:font-size="{0.9 + (0.9 * count) / most}rem" title="{count}번">{word}</a></li>
        {/each}
      </ul>
    </aside>
  </div>
  <p class="note">뉴스는 모두 지어낸 예시이고, 판정은 단어 사전으로 합니다. 문맥은 읽지 못합니다.</p>
{/if}

{#snippet marked(text: string, item: { good_words: string[]; bad_words: string[] })}
  {#each highlight(text, item.good_words, item.bad_words) as part, i (i)}{#if part.mark}<mark class={part.mark}>{part.text}</mark>{:else}{part.text}{/if}{/each}
{/snippet}

<style>
  .search {
    margin-block: 1.5rem 2.5rem;
  }

  .good {
    background: var(--good);
  }

  .bad {
    background: var(--bad);
  }

  .neutral {
    background: var(--rule);
  }

  .bar {
    display: flex;
    height: 1.75rem;
  }

  .verdicts {
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem 1.5rem;
    margin-top: 0.75rem;
  }

  .verdicts a {
    text-decoration: none;
  }

  .verdicts a:hover,
  .verdicts a[aria-current] {
    font-weight: 700;
    text-decoration: underline;
    text-decoration-thickness: 2px;
  }

  .swatch {
    display: inline-block;
    width: 1em;
    height: 1em;
    margin-right: 0.4em;
    vertical-align: -0.12em;
  }

  .columns {
    display: grid;
    grid-template-columns: minmax(0, 7fr) minmax(0, 3fr);
    gap: 3rem 4rem;
    margin-block: 3rem;
  }

  article {
    margin-top: 1.75rem;
  }

  h3 {
    margin-block: 0.25rem;
    font-size: 1.1rem;
    line-height: 1.5;
  }

  mark {
    padding: 0.2em 0.15em 0.12em;
    color: inherit;
  }

  .verdict {
    margin-right: 0.35rem;
    padding: 0.28em 0.5rem 0.15em;
    color: var(--print);
  }

  .words {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    gap: 0.1rem 0.9rem;
    margin-top: 1rem;
  }

  .words a {
    text-decoration: none;
  }

  .words a:hover {
    text-decoration: underline;
  }

  @media (max-width: 48rem) {
    .columns {
      grid-template-columns: minmax(0, 1fr);
    }
  }
</style>
