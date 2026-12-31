<script lang="ts">
  import { resolve } from '$app/paths'
  import { page } from '$app/state'
  import type { ErrorProps } from './$types'

  let { error }: ErrorProps = $props()
  const message = $derived(
    page.status === 404 ? '주소가 바뀌었거나 없는 화면입니다.' : page.status === 500 ? '화면을 만드는 중에 문제가 생겼습니다.' : error.message,
  )
</script>

<svelte:head><title>{page.status} 스톡지니</title></svelte:head>

<h1>{page.status === 404 ? '찾는 화면이 없습니다' : '화면을 보여 드릴 수 없습니다'}</h1>
<p>{message}</p>
<p><a href={resolve('/')}>첫 화면으로 가기</a></p>

<style>
  p {
    margin-top: 1rem;
  }
</style>
