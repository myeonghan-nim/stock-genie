import { enhance } from '$app/forms'

/**
 * Sends a form without reloading the page and holds its button until the answer is there,
 * so that a double click does not add something twice.
 * @param done for forms that change something already there: runs once the change is saved and shown.
 * Such a form keeps its fields, because emptying them would leave nothing to change the next time.
 */
export const send = (done?: () => void) =>
  enhance(({ submitter }) => {
    if (submitter instanceof HTMLButtonElement) submitter.disabled = true
    return async ({ result, update }) => {
      await update({ reset: !done })
      if (submitter instanceof HTMLButtonElement) submitter.disabled = false
      if (result.type === 'success') done?.()
    }
  })
