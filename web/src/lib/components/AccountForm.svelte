<script lang="ts">
  import { send } from '#lib/send.js'

  type Props = { button: string; newAccount?: boolean; failure: { username?: string; message: string } | null }
  let { button, newAccount = false, failure }: Props = $props()
</script>

<form method="POST" {@attach send()}>
  {#if failure}<p class="failure" role="alert">{failure.message}</p>{/if}
  <label class="field">
    아이디
    <input
      name="username"
      defaultValue={failure?.username ?? ''}
      autocomplete="username"
      autocapitalize="none"
      spellcheck="false"
      required
      minlength={newAccount ? 4 : undefined}
      maxlength="20"
    />
    {#if newAccount}<span class="note">영문 소문자, 숫자, 밑줄로 4자에서 20자</span>{/if}
  </label>
  <label class="field">
    비밀번호
    <input
      name="password"
      type="password"
      autocomplete={newAccount ? 'new-password' : 'current-password'}
      required
      minlength={newAccount ? 8 : undefined}
      maxlength="128"
    />
    {#if newAccount}<span class="note">8자에서 128자. 잊으면 되찾을 수 없습니다.</span>{/if}
  </label>
  <button>{button}</button>
</form>

<style>
  form {
    display: grid;
    gap: 1.25rem;
    max-width: 24rem;
    margin-block: 1.75rem;
  }
</style>
