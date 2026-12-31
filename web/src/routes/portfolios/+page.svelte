<script lang="ts">
  import { resolve } from '$app/paths'
  import { change } from '#lib/format.js'
  import { send } from '#lib/send.js'
  import type { PageProps } from './$types'

  let { data, form }: PageProps = $props()
</script>

<svelte:head><title>내 포트폴리오 | 스톡지니</title></svelte:head>

<h1>내 포트폴리오</h1>

{#if data.portfolios.length === 0}
  <p>아직 없습니다. 이름을 정해 하나 만들고 종목을 담아 보세요.</p>
{:else}
  <ul>
    {#each data.portfolios as { id, name, tags, profit_rate } (id)}
      <li>
        <div>
          <a href={resolve('/portfolios/[id]', { id: String(id) })}>{name}</a>
          {#if tags.length > 0}
            <p class="tags note">{#each tags as tag (tag)}<span>{tag}</span>{/each}</p>
          {/if}
        </div>
        <p class="rate number">{profit_rate === null ? '담은 종목 없음' : change(profit_rate)}</p>
      </li>
    {/each}
  </ul>
{/if}

<form method="POST" {@attach send()}>
  {#if form}<p class="failure" role="alert">{form.message}</p>{/if}
  <label class="field">
    새 포트폴리오 이름
    <input name="name" defaultValue={form?.name ?? ''} required maxlength="100" />
  </label>
  <button>만들기</button>
</form>

<style>
  h1 {
    margin-bottom: 1.25rem;
  }

  li {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    gap: 1.5rem;
    padding-block: 1rem;
    border-bottom: 1px solid var(--rule);
  }

  li a {
    font-size: 1.15rem;
    font-weight: 700;
  }

  .tags {
    display: flex;
    flex-wrap: wrap;
    gap: 0 0.75rem;
    margin-top: 0.3rem;
  }

  .tags span::before {
    content: '#';
  }

  form {
    display: grid;
    justify-items: start;
    gap: 0.9rem;
    max-width: 26rem;
    margin-top: 3rem;
  }

  .field {
    width: 100%;
  }
</style>
