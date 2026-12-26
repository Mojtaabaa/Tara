import { useTaraEnvironmentStore } from '@/stores/tara-environment'
import { parseApiError } from '@/utils/parseApiError'

export interface PublishPlanResult {
  nextVersion: number
  sha256Preview: string
  validationErrors: string[]
}

export interface PublishApproval {
  approvalId: string
  environmentId: string
  createdUtc: string
  consumedUtc?: string | null
}

export type PublishBusyAction =
  | 'validate'
  | 'plan'
  | 'publish'
  | 'approval'
  | 'rollback'
  | null

export function useTaraPublish() {
  const envStore = useTaraEnvironmentStore()

  const busyAction = ref<PublishBusyAction>(null)
  const lastError = ref<string | null>(null)
  const lastSuccess = ref<string | null>(null)
  const plan = ref<PublishPlanResult | null>(null)
  const approvals = ref<PublishApproval[]>([])
  const selectedApprovalId = ref<string | null>(null)

  const busy = computed(() => busyAction.value !== null)

  const isProduction = computed(() => {
    const id = envStore.environmentId
    if (!id)
      return false
    return envStore.environments.find(e => e.id === id)?.isProduction ?? false
  })

  const pendingApprovals = computed(() =>
    approvals.value.filter(a => !a.consumedUtc),
  )

  function clearMessages() {
    lastError.value = null
    lastSuccess.value = null
  }

  function resetBusy() {
    busyAction.value = null
  }

  function isActionBusy(action: Exclude<PublishBusyAction, null>) {
    return busyAction.value === action
  }

  async function validate(environmentId: string) {
    busyAction.value = 'validate'
    clearMessages()
    plan.value = null
    try {
      await $api(`/environments/${environmentId}/publish/validate`, { method: 'POST' })
      lastSuccess.value = 'valid'
    }
    catch (e) {
      lastError.value = parseApiError(e)
    }
    finally {
      busyAction.value = null
    }
  }

  async function loadPlan(environmentId: string) {
    busyAction.value = 'plan'
    clearMessages()
    try {
      const result = await $api<PublishPlanResult>(
        `/environments/${environmentId}/publish/plan`,
        { method: 'POST' },
      )
      plan.value = result
      if (result.validationErrors?.length)
        lastError.value = result.validationErrors.join('; ')
      else
        lastSuccess.value = 'plan'
    }
    catch (e) {
      if (e && typeof e === 'object' && 'data' in e) {
        const data = (e as { data?: PublishPlanResult }).data
        if (data?.validationErrors) {
          plan.value = data
          lastError.value = data.validationErrors.join('; ')
          return
        }
      }
      lastError.value = parseApiError(e)
      plan.value = null
    }
    finally {
      busyAction.value = null
    }
  }

  async function refreshApprovals(environmentId: string) {
    if (!environmentId)
      return
    try {
      approvals.value = await $api<PublishApproval[]>(
        `/environments/${environmentId}/publish/approvals`,
      )
      const pending = approvals.value.filter(a => !a.consumedUtc)
      if (pending.length > 0 && !selectedApprovalId.value)
        selectedApprovalId.value = pending[0].approvalId
    }
    catch {
      approvals.value = []
    }
  }

  async function createApproval(environmentId: string) {
    busyAction.value = 'approval'
    clearMessages()
    try {
      const created = await $api<PublishApproval>(
        `/environments/${environmentId}/publish/approvals`,
        { method: 'POST' },
      )
      selectedApprovalId.value = created.approvalId
      await refreshApprovals(environmentId)
      lastSuccess.value = 'approval'
    }
    catch (e) {
      lastError.value = parseApiError(e)
    }
    finally {
      busyAction.value = null
    }
  }

  async function publishSnapshot(environmentId: string) {
    busyAction.value = 'publish'
    clearMessages()
    const headers: Record<string, string> = {}
    if (isProduction.value) {
      const id = selectedApprovalId.value
      if (!id) {
        lastError.value = 'approval-required'
        busyAction.value = null
        return null
      }
      headers['X-Tara-Approval-Id'] = id
    }
    try {
      const result = await $api<{ versionNumber?: number }>(
        `/environments/${environmentId}/publish/snapshot`,
        { method: 'POST', headers },
      )
      lastSuccess.value = 'published'
      await refreshApprovals(environmentId)
      return result
    }
    catch (e) {
      lastError.value = parseApiError(e)
      return null
    }
    finally {
      busyAction.value = null
    }
  }

  async function rollbackToVersion(environmentId: string, version: number) {
    busyAction.value = 'rollback'
    clearMessages()
    const headers: Record<string, string> = {}
    if (isProduction.value) {
      const id = selectedApprovalId.value
      if (!id) {
        lastError.value = 'approval-required'
        busyAction.value = null
        return false
      }
      headers['X-Tara-Approval-Id'] = id
    }
    try {
      await $api(`/environments/${environmentId}/publish/rollback/${version}`, {
        method: 'POST',
        headers,
      })
      lastSuccess.value = 'rollback'
      await refreshApprovals(environmentId)
      return true
    }
    catch (e) {
      lastError.value = parseApiError(e)
      return false
    }
    finally {
      busyAction.value = null
    }
  }

  async function exportGitOps(environmentId: string) {
    const data = await $api(`/environments/${environmentId}/publish/active/gitops`)
    const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' })
    const url = URL.createObjectURL(blob)
    const anchor = document.createElement('a')
    anchor.href = url
    anchor.download = `tara-gitops-${environmentId}.json`
    anchor.click()
    URL.revokeObjectURL(url)
  }

  return {
    busy,
    busyAction,
    isActionBusy,
    resetBusy,
    lastError,
    lastSuccess,
    plan,
    approvals,
    pendingApprovals,
    selectedApprovalId,
    isProduction,
    validate,
    loadPlan,
    refreshApprovals,
    createApproval,
    publishSnapshot,
    rollbackToVersion,
    exportGitOps,
    clearMessages,
  }
}