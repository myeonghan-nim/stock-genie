<script lang="ts">
  import { resolve } from '$app/paths'
  import { page } from '$app/state'
  import AccountForm from '#lib/components/AccountForm.svelte'
  import type { PageProps } from './$types'

  let { form }: PageProps = $props()
  const search = $derived(page.url.search as `?${string}` | '')
</script>

<svelte:head><title>로그인 | 스톡지니</title></svelte:head>

<h1>로그인</h1>
{#if page.url.searchParams.has('next')}<p>로그인하면 보던 화면으로 돌아갑니다.</p>{/if}
<AccountForm button="로그인" failure={form} />
<p>아직 아이디가 없으면 <a href={resolve(`/signup${search}`)}>가입하기</a></p>
