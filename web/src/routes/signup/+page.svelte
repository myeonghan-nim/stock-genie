<script lang="ts">
  import { resolve } from '$app/paths'
  import { page } from '$app/state'
  import AccountForm from '#lib/components/AccountForm.svelte'
  import type { PageProps } from './$types'

  let { form }: PageProps = $props()
  const search = $derived(page.url.search as `?${string}` | '')
</script>

<svelte:head><title>가입하기 | 스톡지니</title></svelte:head>

<h1>가입하기</h1>
<p>아이디와 비밀번호만 받습니다.</p>
<AccountForm button="가입하기" newAccount failure={form} />
<p>아이디가 있으면 <a href={resolve(`/login${search}`)}>로그인</a></p>
