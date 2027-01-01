<script setup lang="ts">
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useTaraUnsavedChangesGuard } from '@/composables/useTaraUnsavedChangesGuard'
import { parseApiError } from '@/utils/parseApiError'

const props = defineProps<{ linkId?: string }>()
const emit = defineEmits<{ saved: [id: string] }>()

const router = useRouter()
const { t } = useI18n()
const { required, maxLength, validateForm } = useTaraFieldRules()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

interface DomainDto { id: string; host: string; verificationStatus: string; enabled: boolean; isDefault: boolean }
interface CategoryDto { id: string; name: string }
interface TagDto { id: string; name: string; color?: string | null }
interface LinkDto {
  id: string
  title: string
  description?: string | null
  domainId: string
  slug: string
  destinationUrl: string
  redirectType: number
  validFromUtc?: string | null
  validUntilUtc?: string | null
  categoryId?: string | null
  tags: TagDto[]
  queryPolicy: {
    mode: string
    allowedParams?: string[] | null
    fixedParams?: Record<string, string> | null
    utm?: { source?: string; medium?: string; campaign?: string; term?: string; content?: string; override?: boolean } | null
  }
  etag?: string | null
  isEnabled: boolean
}

const loading = ref(false)
const saving = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)
const domains = ref<DomainDto[]>([])
const categories = ref<CategoryDto[]>([])
const tags = ref<TagDto[]>([])
const etag = ref<string | null>(null)
const formRef = ref<{ validate: () => Promise<{ valid: boolean }> } | null>(null)
const dirty = ref(false)
let hydrating = false
const isEdit = computed(() => !!props.linkId)
useTaraUnsavedChangesGuard(dirty)

const titleRules = [required, maxLength(256)]
const destinationRules = [
  required,
  maxLength(2048),
  (value: unknown) => {
    const raw = String(value ?? '').trim()
    if (!raw)
      return true
    try {
      const url = new URL(raw)
      if (url.protocol !== 'http:' && url.protocol !== 'https:')
        return t('links.form.destinationProtocol')
      if (url.username || url.password)
        return t('links.form.destinationNoAuth')
      return true
    }
    catch {
      return t('links.form.destinationInvalid')
    }
  },
]
const domainRules = [required]

const form = reactive({
  title: '',
  description: '',
  domainId: '',
  slug: '',
  destinationUrl: '',
  redirectType: 302,
  validFromLocal: '',
  validUntilLocal: '',
  categoryId: '',
  tagIds: [] as string[],
  queryMode: 'None',
  allowedParams: '',
  fixedParams: '',
  utmSource: '',
  utmMedium: '',
  utmCampaign: '',
  utmOverride: false,
})

watch(form, () => {
  if (!hydrating)
    dirty.value = true
}, { deep: true })

const redirectOptions = [301, 302, 303, 307, 308]
const queryModes = ['None', 'AllowList', 'All']

function toLocalInput(value?: string | null) {
  if (!value)
    return ''
  const d = new Date(value)
  if (Number.isNaN(d.getTime()))
    return ''
  const local = new Date(d.getTime() - d.getTimezoneOffset() * 60000)
  return local.toISOString().slice(0, 16)
}

function toIso(value: string) {
  if (!value)
    return null
  const d = new Date(value)
  return Number.isNaN(d.getTime()) ? null : d.toISOString()
}

function parseFixedParams(text: string) {
  const result: Record<string, string> = {}
  for (const line of text.split(/\r?\n/)) {
    const idx = line.indexOf('=')
    if (idx <= 0)
      continue
    const key = line.slice(0, idx).trim()
    const value = line.slice(idx + 1).trim()
    if (key)
      result[key] = value
  }
  return result
}

function stringifyFixedParams(params?: Record<string, string> | null) {
  if (!params)
    return ''
  return Object.entries(params).map(([k, v]) => `${k}=${v}`).join('\n')
}

async function load() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  hydrating = true
  try {
    const [d, c, tg] = await Promise.all([
      $api<DomainDto[]>(`/environments/${environmentId.value}/link-domains`),
      $api<CategoryDto[]>(`/environments/${environmentId.value}/link-categories`),
      $api<TagDto[]>(`/environments/${environmentId.value}/link-tags`),
    ])
    domains.value = d ?? []
    categories.value = c ?? []
    tags.value = tg ?? []
    if (!form.domainId) {
      const preferred = domains.value.find(x => x.isDefault && x.enabled && x.verificationStatus === 'Verified')
        ?? domains.value.find(x => x.enabled && x.verificationStatus === 'Verified')
      form.domainId = preferred?.id ?? domains.value[0]?.id ?? ''
    }

    if (props.linkId) {
      const link = await $api<LinkDto>(`/environments/${environmentId.value}/links/${props.linkId}`)
      etag.value = link.etag ?? null
      form.title = link.title
      form.description = link.description ?? ''
      form.domainId = link.domainId
      form.slug = link.slug
      form.destinationUrl = link.destinationUrl
      form.redirectType = link.redirectType
      form.validFromLocal = toLocalInput(link.validFromUtc)
      form.validUntilLocal = toLocalInput(link.validUntilUtc)
      form.categoryId = link.categoryId ?? ''
      form.tagIds = (link.tags ?? []).map(tag => tag.id)
      form.queryMode = link.queryPolicy?.mode ?? 'None'
      form.allowedParams = (link.queryPolicy?.allowedParams ?? []).join(', ')
      form.fixedParams = stringifyFixedParams(link.queryPolicy?.fixedParams)
      form.utmSource = link.queryPolicy?.utm?.source ?? ''
      form.utmMedium = link.queryPolicy?.utm?.medium ?? ''
      form.utmCampaign = link.queryPolicy?.utm?.campaign ?? ''
      form.utmOverride = !!link.queryPolicy?.utm?.override
    }
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    loading.value = false
    hydrating = false
    await nextTick()
    dirty.value = false
  }
}

async function save() {
  if (!environmentId.value || saving.value)
    return
  error.value = null
  success.value = null
  if (!(await validateForm(formRef.value))) {
    error.value = t('links.form.requiredError')
    return
  }
  if (!form.title.trim() || !form.domainId || !form.destinationUrl.trim()) {
    error.value = t('links.form.requiredError')
    return
  }
  saving.value = true
  try {
    const queryPolicy = {
      mode: form.queryMode,
      allowedParams: form.allowedParams.split(',').map(x => x.trim()).filter(Boolean),
      fixedParams: parseFixedParams(form.fixedParams),
      utm: (form.utmSource || form.utmMedium || form.utmCampaign)
        ? {
            source: form.utmSource || null,
            medium: form.utmMedium || null,
            campaign: form.utmCampaign || null,
            override: form.utmOverride,
          }
        : null,
    }
    if (isEdit.value) {
      const body: Record<string, any> = {
        title: form.title.trim(),
        description: form.description.trim() || null,
        destinationUrl: form.destinationUrl.trim(),
        redirectType: Number(form.redirectType),
        validFromUtc: toIso(form.validFromLocal),
        clearValidFrom: !form.validFromLocal,
        validUntilUtc: toIso(form.validUntilLocal),
        clearValidUntil: !form.validUntilLocal,
        categoryId: form.categoryId || null,
        clearCategory: !form.categoryId,
        tagIds: form.tagIds,
        queryPolicy,
      }
      const updated = await $api<LinkDto>(`/environments/${environmentId.value}/links/${props.linkId}`, {
        method: 'PUT',
        headers: etag.value ? { 'If-Match': etag.value } : {},
        body,
      })
      etag.value = updated.etag ?? null
      success.value = t('links.form.saved')
      dirty.value = false
      emit('saved', updated.id)
      await router.push(`/links/${updated.id}`)
    }
    else {
      const created = await $api<LinkDto>(`/environments/${environmentId.value}/links`, {
        method: 'POST',
        headers: { 'Idempotency-Key': (globalThis.crypto as any)?.randomUUID?.() ?? `${Date.now()}` },
        body: {
          title: form.title.trim(),
          description: form.description.trim() || null,
          domainId: form.domainId,
          slug: form.slug.trim() || null,
          destinationUrl: form.destinationUrl.trim(),
          redirectType: Number(form.redirectType),
          validFromUtc: toIso(form.validFromLocal),
          validUntilUtc: toIso(form.validUntilLocal),
          categoryId: form.categoryId || null,
          tagIds: form.tagIds,
          queryPolicy,
          isEnabled: true,
        },
      })
      success.value = t('links.form.created')
      dirty.value = false
      emit('saved', created.id)
      await router.push(`/links/${created.id}`)
    }
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    saving.value = false
  }
}

whenReady(load)
watchEnvironment(load)
watch(() => props.linkId, () => { load() })
</script>

<template>
  <VCard class="mb-4" :loading="loading">
    <VCardText>
      <VAlert v-if="error" type="error" variant="tonal" class="mb-4" density="compact" role="alert" aria-live="assertive">{{ error }}</VAlert>
      <VAlert v-if="success" type="success" variant="tonal" class="mb-4" density="compact" role="status" aria-live="polite">{{ success }}</VAlert>
      <VForm ref="formRef" @submit.prevent="save">
        <VRow>
          <VCol cols="12" md="6">
            <VTextField
              v-model="form.title"
              :label="t('links.form.title')"
              :rules="titleRules"
              maxlength="256"
              counter
              hide-details="auto"
              data-testid="link-title"
            />
          </VCol>
          <VCol cols="12" md="6">
            <VSelect
              v-model="form.domainId"
              :items="domains.map(d => ({ title: `${d.host}${d.verificationStatus === 'Verified' ? '' : ` (${d.verificationStatus})`}`, value: d.id }))"
              :label="t('links.form.domain')"
              :rules="domainRules"
              :disabled="isEdit"
              hide-details="auto"
              data-testid="link-domain"
            />
          </VCol>
          <VCol cols="12" md="6">
            <VTextField
              v-model="form.destinationUrl"
              :label="t('links.form.destination')"
              :rules="destinationRules"
              dir="ltr"
              :hint="t('links.form.destinationHint')"
              persistent-hint
              data-testid="link-destination"
            />
          </VCol>
          <VCol cols="12" md="3">
            <VTextField
              v-model="form.slug"
              :label="t('links.form.slug')"
              dir="ltr"
              maxlength="64"
              :disabled="isEdit"
              :hint="t('links.form.slugHint')"
              persistent-hint
              data-testid="link-slug"
            />
          </VCol>
          <VCol cols="12" md="3">
            <VSelect
              v-model="form.redirectType"
              :items="redirectOptions"
              :label="t('links.form.redirectType')"
            />
          </VCol>
          <VCol cols="12" md="6">
            <VTextField v-model="form.description" :label="t('links.form.description')" maxlength="2000" />
          </VCol>
          <VCol cols="12" md="3">
            <VSelect
              v-model="form.categoryId"
              :items="[{ title: t('links.common.none'), value: '' }, ...categories.map(c => ({ title: c.name, value: c.id }))]"
              :label="t('links.form.category')"
            />
          </VCol>
          <VCol cols="12" md="3">
            <VSelect
              v-model="form.tagIds"
              :items="tags.map(tg => ({ title: tg.name, value: tg.id }))"
              :label="t('links.form.tags')"
              multiple
              chips
              closable-chips
            />
          </VCol>
          <VCol cols="12" md="3">
            <TaraDatePicker v-model="form.validFromLocal" type="datetime-local" :label="t('links.form.validFrom')" />
          </VCol>
          <VCol cols="12" md="3">
            <TaraDatePicker v-model="form.validUntilLocal" type="datetime-local" :label="t('links.form.validUntil')" data-testid="link-valid-until" />
          </VCol>
        </VRow>

        <VExpansionPanels variant="accordion" class="mt-2">
          <VExpansionPanel>
            <VExpansionPanelTitle>{{ t('links.form.advanced') }}</VExpansionPanelTitle>
            <VExpansionPanelText>
              <VRow>
                <VCol cols="12" md="4">
                  <VSelect v-model="form.queryMode" :items="queryModes" :label="t('links.form.queryMode')" />
                </VCol>
                <VCol cols="12" md="8">
                  <VTextField
                    v-model="form.allowedParams"
                    :label="t('links.form.allowedParams')"
                    :hint="t('links.form.allowedParamsHint')"
                    persistent-hint
                    dir="ltr"
                  />
                </VCol>
                <VCol cols="12" md="6">
                  <VTextarea
                    v-model="form.fixedParams"
                    :label="t('links.form.fixedParams')"
                    :hint="t('links.form.fixedParamsHint')"
                    persistent-hint
                    rows="3"
                    dir="ltr"
                  />
                </VCol>
                <VCol cols="12" md="6">
                  <VRow>
                    <VCol cols="12" md="4"><VTextField v-model="form.utmSource" label="utm_source" dir="ltr" /></VCol>
                    <VCol cols="12" md="4"><VTextField v-model="form.utmMedium" label="utm_medium" dir="ltr" /></VCol>
                    <VCol cols="12" md="4"><VTextField v-model="form.utmCampaign" label="utm_campaign" dir="ltr" /></VCol>
                    <VCol cols="12">
                      <VSwitch v-model="form.utmOverride" :label="t('links.form.utmOverride')" />
                    </VCol>
                  </VRow>
                </VCol>
              </VRow>
            </VExpansionPanelText>
          </VExpansionPanel>
        </VExpansionPanels>

        <TaraFormActions class="mt-4">
          <TaraActionButton
            action="save"
            type="submit"
            :loading="saving"
            :disabled="saving"
            data-testid="link-save"
          >
            {{ t('links.common.save') }}
          </TaraActionButton>
          <TaraActionButton
            action="cancel"
            variant="tonal"
            no-icon
            @click="router.push('/links/list')"
          >
            {{ t('links.common.cancel') }}
          </TaraActionButton>
        </TaraFormActions>
      </VForm>
    </VCardText>
  </VCard>
</template>
