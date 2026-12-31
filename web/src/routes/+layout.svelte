<script lang="ts">
  import { page } from '$app/state'
  import { resolve } from '$app/paths'
  import type { LayoutProps } from './$types'
  import '../app.css'

  let { data, children }: LayoutProps = $props()

  const links = [
    { path: resolve('/stocks'), label: '종목' },
    { path: resolve('/news'), label: '뉴스' },
    { path: resolve('/portfolios'), label: '포트폴리오' },
  ]
</script>

<a class="skip" href="#content">본문으로 건너뛰기</a>
<header>
  <a class="name" href={resolve('/')}>스톡지니</a>
  <nav aria-label="주 메뉴">
    {#each links as { path, label } (path)}
      <a href={path} aria-current={page.url.pathname.startsWith(path) ? 'true' : undefined}>{label}</a>
    {/each}
  </nav>
  {#if data.username}
    <form class="account" method="POST" action={resolve('/logout')}>
      <span>{data.username}</span>
      <button class="plain">로그아웃</button>
    </form>
  {:else}
    <a class="account" href={resolve('/login')}>로그인</a>
  {/if}
</header>

<main id="content" tabindex="-1">{@render children()}</main>

<footer class="note">
  <p>기본으로 들어 있는 종목, 시세, 환율, 뉴스는 모두 지어낸 것이고 실제 회사와 관계가 없습니다.</p>
  <p>예측은 공부용이며 투자를 권하지 않습니다.</p>
  <p>
    그래프는 <a href="https://www.tradingview.com/" rel="external">TradingView</a>의 Lightweight Charts™로 그립니다. Copyright (c) 2025
    TradingView, Inc.
  </p>
</footer>

<style>
  header,
  main,
  footer {
    width: min(100% - 2.5rem, 64rem);
    margin-inline: auto;
  }

  header {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    gap: 0.5rem 2rem;
    padding-block: 1.25rem;
    border-bottom: 3px solid var(--print);
  }

  .name {
    font-size: 1.35rem;
    font-weight: 700;
    letter-spacing: -0.04em;
    text-decoration: none;
  }

  nav {
    display: flex;
    gap: 1.25rem;
  }

  nav a {
    text-decoration: none;
  }

  nav a:hover,
  nav a[aria-current] {
    font-weight: 700;
    text-decoration: underline;
    text-decoration-thickness: 3px;
    text-underline-offset: 0.35em;
  }

  .account {
    margin-left: auto;
  }

  main {
    padding-block: 2.5rem 5rem;
    outline: none;
  }

  footer {
    padding-block: 1.25rem 3rem;
    border-top: 1px solid var(--rule);
  }

  .skip {
    position: absolute;
    left: 1rem;
    z-index: 1;
    padding: 0.5rem 1rem;
    background: var(--print);
    color: #fff;
    translate: 0 -200%;
  }

  .skip:focus {
    translate: 0;
  }
</style>
