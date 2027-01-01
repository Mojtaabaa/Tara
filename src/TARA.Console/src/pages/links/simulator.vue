<script setup lang="ts">
import type { LinkL3Destination } from '@/composables/useLinkL3'
import { useLinkL3Base } from '@/composables/useLinkL3'

interface ConditionEvaluation {
  path: string
  field?: string | null
  operator?: string | null
  matched: boolean
  reason?: string | null
  children?: ConditionEvaluation[] | null
}

interface RuleEvaluation {
  ruleId?: string | null
  ruleName?: string | null
  priority: number
  scheduleActive: boolean
  matched: boolean
  reason: string
  conditions: ConditionEvaluation[]
}

interface DestinationDecision {
  destinationId: string
  name: string
  eligible: boolean
  exclusionReason?: string | null
  priority: number
  weight: number
  healthStatus?: string | null
}

interface SimulationResponse {
  linkId: string
  selectedDestinationId?: string | null
  selectedDestinationName?: string | null
  selectedTargetUrl?: string | null
  appliedRuleId?: string | null
  appliedRuleName?: string | null
  experimentId?: string | null
  variantId?: string | null
  decisionReason: string
  fallbackReason?: string | null
  weightDecision?: string | null
  healthDecision: string
  policyVersion: string
  ruleEvaluations: RuleEvaluation[]
  destinationDecisions: DestinationDecision[]
}

interface FlatEvaluation extends ConditionEvaluation { depth: number }

const base = useLinkL3Base()
const { t, linkCaps, environmentId, whenReady, watchEnvironment, selectedLinkId, linkItems, error,
  canView, routingEnabled, loadLinks, handleError, envBase } = base

const destinations = ref<LinkL3Destination[]>([])
const result = ref<SimulationResponse | null>(null)
const busy = ref(false)
const loadingData = ref(false)
const overrides = ref<Array<{ destinationId: string; status: string }>>([])
const form = reactive({
  country: 'IR',
  region: '',
  language: 'fa-IR',
  device: '',
  browser: '',
  operatingSystem: '',
  userAgent: '',
  ipAddress: '',
  timeUtc: '',
  referrer: '',
  queryText: 'utm_source=newsletter',
  headerText: 'x-tara-segment=vip',
  overrideDestinationId: '',
  overrideStatus: 'Unhealthy',
})
const statuses = ['Healthy', 'Degraded', 'Unhealthy', 'Disabled', 'Unknown']
const destinationItems = computed(() => destinations.value.map(d => ({ title: d.name, value: d.id })))

async function loadData() {
  if (!environmentId.value) return
  loadingData.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled) return
    await loadLinks()
    if (!selectedLinkId.value) { destinations.value = []; return }
    destinations.value = await $api<LinkL3Destination[]>(`${base.linkBase()}/destinations`)
  }
  catch (e) { handleError(e) }
  finally { loadingData.value = false }
}

function parsePairs(text: string) {
  const result: Record<string, string> = {}
  for (const line of text.split(/[\n,]/).map(item => item.trim()).filter(Boolean)) {
    const index = line.indexOf('=')
    if (index > 0) result[line.slice(0, index).trim()] = line.slice(index + 1).trim()
  }
  return result
}

function addOverride() {
  if (!form.overrideDestinationId) return
  overrides.value.push({ destinationId: form.overrideDestinationId, status: form.overrideStatus })
}

function removeOverride(index: number) {
  overrides.value.splice(index, 1)
}

function flatten(nodes: ConditionEvaluation[] | null | undefined, depth = 0): FlatEvaluation[] {
  const rows: FlatEvaluation[] = []
  for (const node of nodes ?? []) {
    rows.push({ ...node, depth })
    if (node.children?.length) rows.push(...flatten(node.children, depth + 1))
  }
  return rows
}

function flattenRule(rule: RuleEvaluation) {
  return flatten(rule.conditions)
}

function overrideLabel(destinationId: string) {
  return destinations.value.find(d => d.id === destinationId)?.name ?? destinationId
}

async function simulate() {
  if (!selectedLinkId.value || busy.value) return
  busy.value = true
  error.value = null
  result.value = null
  try {
    const healthOverrides: Record<string, string> = {}
    for (const item of overrides.value) healthOverrides[item.destinationId] = item.status
    const body: Record<string, unknown> = {
      linkId: selectedLinkId.value,
      country: form.country.trim() || null,
      region: form.region.trim() || null,
      language: form.language.trim() || null,
      device: form.device.trim() || null,
      browser: form.browser.trim() || null,
      operatingSystem: form.operatingSystem.trim() || null,
      userAgent: form.userAgent.trim() || null,
      ipAddress: form.ipAddress.trim() || null,
      timeUtc: form.timeUtc ? new Date(form.timeUtc).toISOString() : null,
      referrer: form.referrer.trim() || null,
      queryParameters: parsePairs(form.queryText),
      headers: parsePairs(form.headerText),
      destinationHealthOverrides: Object.keys(healthOverrides).length ? healthOverrides : null,
    }
    result.value = await $api<SimulationResponse>(`${envBase()}/link-routing/simulate`, { method: 'POST', body })
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

watch(environmentId, loadData)
watch(selectedLinkId, () => { result.value = null; if (!loadingData.value) loadData() })
whenReady(loadData)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l3.simulator.title')" :subtitle="t('links.l3.simulator.subtitle')" :loading="loadingData">
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="simulator-error">{{ error }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !routingEnabled" type="info" variant="tonal" class="mb-3" data-testid="routing-disabled">{{ t('links.l3.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && routingEnabled && !canView" type="warning" variant="tonal" class="mb-3">{{ t('links.l3.common.forbidden') }}</VAlert>
    <VAlert v-if="canView && routingEnabled" type="info" variant="tonal" density="compact" class="mb-3" data-testid="simulator-zero-side-effect">{{ t('links.l3.simulator.zeroSideEffect') }}</VAlert>

    <template v-if="canView && routingEnabled">
      <VRow>
        <VCol cols="12" md="6">
          <VSelect v-model="selectedLinkId" :items="linkItems" :label="t('links.l3.common.selectLink')" data-testid="simulator-link-select" />
        </VCol>
        <VCol cols="6" md="3"><VTextField v-model="form.country" :label="t('links.l3.simulator.country')" dir="ltr" data-testid="sim-country" /></VCol>
        <VCol cols="6" md="3"><VTextField v-model="form.language" :label="t('links.l3.simulator.language')" dir="ltr" data-testid="sim-language" /></VCol>
        <VCol cols="6" md="3"><VTextField v-model="form.region" label="Region" dir="ltr" /></VCol>
        <VCol cols="6" md="3"><VTextField v-model="form.device" :label="t('links.l3.simulator.device')" dir="ltr" data-testid="sim-device" /></VCol>
        <VCol cols="6" md="3"><VTextField v-model="form.browser" label="Browser" dir="ltr" /></VCol>
        <VCol cols="6" md="3"><VTextField v-model="form.operatingSystem" label="OS" dir="ltr" /></VCol>
        <VCol cols="12" md="6"><VTextField v-model="form.userAgent" label="User-Agent" dir="ltr" data-testid="sim-user-agent" /></VCol>
        <VCol cols="6" md="3"><VTextField v-model="form.ipAddress" label="IP" dir="ltr" /></VCol>
        <VCol cols="6" md="3"><TaraDatePicker v-model="form.timeUtc" type="datetime-local" :label="t('links.l3.simulator.timeUtc')" data-testid="sim-time" /></VCol>
        <VCol cols="12" md="6"><VTextField v-model="form.referrer" label="Referrer" dir="ltr" /></VCol>
        <VCol cols="12" md="6"><VTextField v-model="form.queryText" :label="t('links.l3.simulator.queryParams')" :hint="t('links.l3.simulator.pairsHint')" persistent-hint dir="ltr" data-testid="sim-query" /></VCol>
        <VCol cols="12" md="6"><VTextField v-model="form.headerText" :label="t('links.l3.simulator.headers')" :hint="t('links.l3.simulator.headersHint')" persistent-hint dir="ltr" data-testid="sim-headers" /></VCol>
        <VCol cols="12" md="6">
          <div class="d-flex ga-2 align-center">
            <VSelect v-model="form.overrideDestinationId" :items="destinationItems" :label="t('links.l3.simulator.overrideDestination')" density="compact" hide-details />
            <VSelect v-model="form.overrideStatus" :items="statuses" :label="t('links.l3.simulator.overrideStatus')" density="compact" hide-details style="max-width: 150px" />
            <VBtn variant="tonal" prepend-icon="ri-add-line" @click="addOverride">{{ t('links.l3.simulator.addOverride') }}</VBtn>
          </div>
          <div class="mt-2 d-flex flex-wrap ga-2">
            <VChip v-for="(item, index) in overrides" :key="`${item.destinationId}-${index}`" closable variant="tonal" @click:close="removeOverride(index)">
              {{ overrideLabel(item.destinationId) }}: {{ item.status }}
            </VChip>
          </div>
        </VCol>
      </VRow>
      <div class="d-flex ga-2 mt-2">
        <VBtn color="primary" :loading="busy" :disabled="!selectedLinkId" prepend-icon="ri-play-line" data-testid="simulate-submit" @click="simulate">
          {{ t('links.l3.simulator.run') }}
        </VBtn>
      </div>

      <template v-if="result">
        <VDivider class="my-4" />
        <div data-testid="simulator-result">
          <div class="d-flex flex-wrap align-center ga-2 mb-3">
            <h3 class="text-subtitle-1 font-weight-medium">{{ t('links.l3.simulator.result') }}</h3>
            <VChip color="primary" variant="tonal" data-testid="simulator-selected-destination">{{ result.selectedDestinationName ?? t('links.l3.simulator.noDestination') }}</VChip>
            <VChip color="info" variant="tonal" data-testid="simulator-reason">{{ result.decisionReason }}</VChip>
            <VChip variant="tonal">{{ result.policyVersion }}</VChip>
          </div>
          <VRow>
            <VCol cols="12" md="6">
              <VTable density="compact">
                <tbody>
                  <tr><th scope="col">{{ t('links.l3.simulator.target') }}</th><td dir="ltr">{{ result.selectedTargetUrl ?? '—' }}</td></tr>
                  <tr><th scope="col">{{ t('links.l3.simulator.rule') }}</th><td>{{ result.appliedRuleName ?? '—' }}</td></tr>
                  <tr><th scope="col">{{ t('links.l3.simulator.experiment') }}</th><td>{{ result.experimentId ?? '—' }}</td></tr>
                  <tr><th scope="col">{{ t('links.l3.simulator.variant') }}</th><td>{{ result.variantId ?? '—' }}</td></tr>
                  <tr><th scope="col">{{ t('links.l3.simulator.fallbackReason') }}</th><td>{{ result.fallbackReason ?? '—' }}</td></tr>
                  <tr><th scope="col">{{ t('links.l3.simulator.weightDecision') }}</th><td>{{ result.weightDecision ?? '—' }}</td></tr>
                  <tr><th scope="col">{{ t('links.l3.simulator.healthDecision') }}</th><td>{{ result.healthDecision }}</td></tr>
                </tbody>
              </VTable>
            </VCol>
            <VCol cols="12" md="6">
              <div class="text-subtitle-2 mb-2">{{ t('links.l3.simulator.destinationDecisions') }}</div>
              <VTable density="compact">
                <thead><tr><th scope="col">{{ t('links.l3.destinations.name') }}</th><th scope="col">{{ t('links.l3.common.status') }}</th><th scope="col">{{ t('links.l3.rules.priority') }}</th><th scope="col">{{ t('links.l3.destinations.weight') }}</th><th scope="col">{{ t('links.l3.simulator.health') }}</th></tr></thead>
                <tbody>
                  <tr v-for="decision in result.destinationDecisions" :key="decision.destinationId">
                    <td>{{ decision.name }}</td>
                    <td><VChip size="small" :color="decision.eligible ? 'success' : 'error'" variant="tonal">{{ decision.eligible ? t('links.l3.simulator.eligible') : decision.exclusionReason }}</VChip></td>
                    <td>{{ decision.priority }}</td>
                    <td>{{ decision.weight }}</td>
                    <td>{{ decision.healthStatus }}</td>
                  </tr>
                </tbody>
              </VTable>
            </VCol>
          </VRow>

          <div class="text-subtitle-2 mt-4 mb-2">{{ t('links.l3.simulator.ruleEvaluations') }}</div>
          <div v-for="rule in result.ruleEvaluations" :key="rule.ruleId ?? rule.ruleName ?? 'rule'" class="mb-3" data-testid="sim-rule-eval">
            <div class="d-flex flex-wrap align-center ga-2 mb-1">
              <strong>{{ rule.ruleName }}</strong>
              <VChip size="small" :color="rule.matched ? 'success' : 'default'" variant="tonal">{{ rule.matched ? t('links.l3.simulator.matched') : rule.reason }}</VChip>
              <span class="text-caption text-medium-emphasis">priority {{ rule.priority }} · {{ rule.scheduleActive ? t('links.l3.simulator.scheduleActive') : t('links.l3.simulator.scheduleInactive') }}</span>
            </div>
            <VTable v-if="rule.conditions.length" density="compact">
              <tbody>
                <tr v-for="(trace, index) in flattenRule(rule)" :key="`${rule.ruleId}-${index}`">
                  <td :style="{ paddingInlineStart: `${(trace.depth + 1) * 16}px` }" dir="ltr" class="text-caption">{{ trace.path }} {{ trace.field ? `· ${trace.field} ${trace.operator}` : '' }}</td>
                  <td><VChip size="x-small" :color="trace.matched ? 'success' : 'default'" variant="tonal">{{ trace.matched ? t('links.l3.simulator.matched') : trace.reason }}</VChip></td>
                </tr>
              </tbody>
            </VTable>
          </div>
          <div v-if="!result.ruleEvaluations.length" class="text-medium-emphasis">{{ t('links.l3.simulator.noRulesEvaluated') }}</div>
        </div>
      </template>
    </template>
  </TaraPageCard>
</template>
