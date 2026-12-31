import { applyAction, enhance } from '$app/forms'
import { page } from '$app/state'

/**
 * Sends a form without reloading the page and holds its button until the answer is there,
 * so that a double click does not add something twice.
 * @param settled runs when the page shows the result, with the message if the change was refused
 */
export const send = (settled?: (message: string | null, form: HTMLFormElement) => void) =>
  enhance(({ submitter, formElement }) => {
    if (submitter instanceof HTMLButtonElement) submitter.disabled = true
    return async ({ result, update }) => {
      let message: string | null = null
      if (result.type === 'error') {
        // The usual error page would throw away what was typed.
        message =
          result.error.status === 403
            ? `이 주소에서는 보낼 수 없습니다. ${page.data.address}에서 다시 열어 주세요.`
            : '보내지 못했습니다. 연결을 확인하고 다시 보내 주세요.'
        await applyAction({ type: 'failure', status: result.error.status, location: page.url.pathname + page.url.search, data: { message } })
      } else {
        if (result.type === 'failure') message = String(result.data?.message)
        await update()
      }
      if (submitter instanceof HTMLButtonElement) submitter.disabled = false
      if (result.type !== 'redirect') settled?.(message, formElement)
    }
  })
