import type { ComputedRef, Ref } from 'vue'

type DirtySource = Ref<boolean> | ComputedRef<boolean>

interface UnsavedState {
  visible: boolean
  resolve: ((value: boolean) => void) | null
}

const unsavedState = ref<UnsavedState>({ visible: false, resolve: null })
const dirtySources = new Set<DirtySource>()
let beforeUnloadAttached = false

function onBeforeUnload(event: BeforeUnloadEvent) {
  if ([...dirtySources].some(source => source.value)) {
    event.preventDefault()
    event.returnValue = ''
  }
}

function ensureBeforeUnload() {
  if (beforeUnloadAttached || typeof window === 'undefined')
    return
  beforeUnloadAttached = true
  window.addEventListener('beforeunload', onBeforeUnload)
}

export function requestUnsavedConfirmation(): Promise<boolean> {
  if (unsavedState.value.resolve)
    return Promise.resolve(false)
  return new Promise(resolve => {
    unsavedState.value = { visible: true, resolve }
  })
}

export function resolveUnsavedConfirmation(value: boolean) {
  const resolve = unsavedState.value.resolve
  unsavedState.value = { visible: false, resolve: null }
  resolve?.(value)
}

export function useTaraUnsavedChangesGuard(isDirty: DirtySource) {
  ensureBeforeUnload()
  dirtySources.add(isDirty)
  onBeforeRouteLeave(async () => {
    if (!isDirty.value)
      return true
    return requestUnsavedConfirmation()
  })
  onBeforeUnmount(() => {
    dirtySources.delete(isDirty)
  })
}

export function useTaraUnsavedState() {
  return unsavedState
}
