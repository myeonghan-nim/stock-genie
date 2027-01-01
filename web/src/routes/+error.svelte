<script lang="ts">
  import { resolve } from '$app/paths'
  import { page } from '$app/state'
  import type { ErrorProps } from './$types'

  let { error }: ErrorProps = $props()
  // Only the message about the API is ours for certain; the framework writes its own in English.
  const message = $derived(
    page.status === 503
      ? error.message
      : page.status === 404
        ? '주소가 바뀌었거나 없는 화면입니다.'
        : page.status >= 500
          ? '화면을 만드는 중에 문제가 생겼습니다.'
          : '주소가 잘못됐거나 받을 수 없는 요청입니다.',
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
