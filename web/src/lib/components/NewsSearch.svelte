<script lang="ts">
  import { resolve } from '$app/paths'

  let { query = '' }: { query?: string } = $props()
</script>

<form action={resolve('/news')} role="search">
  <label>
    <span class="hidden-label">뉴스에서 찾을 말</span>
    <!-- A new search needs a new box: a box keeps what was typed in it. -->
    {#key query}
      <input type="search" name="query" defaultValue={query} placeholder="종목이나 낱말" required maxlength="50" />
    {/key}
  </label>
  <button>뉴스 찾기</button>
</form>

<style>
  form {
    display: flex;
    max-width: 32rem;
  }

  label {
    flex: 1;
    min-width: 0;
  }

  input {
    width: 100%;
    border-right: 0;
  }

  button {
    white-space: nowrap;
  }
</style>
