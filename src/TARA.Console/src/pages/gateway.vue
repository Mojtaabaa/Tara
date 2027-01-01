<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { provideTaraPublish } from '@/composables/taraPublishContext'
import { parseApiError } from '@/utils/parseApiError'
import { RESOURCE_ID_PATTERN, useTaraFieldRules } from '@/composables/useTaraFieldRules'

provideTaraPublish()

const { t } = useI18n()
const {
  resourceId,
  resourceIdOptional,
  maxLength,
  integerBetween,
  required,
  TARA_LIMITS,
} = useTaraFieldRules()
const rpmRules = integerBetween(1, 1_000_000)
const auth = useAuthStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

interface TenantDto { id: string; externalKey: string; enabled: boolean }
interface SecurityPolicy { id: string; routeId: string | null; security: SecuritySpec }
interface TrafficPolicy { id: string; routeId: string | null; tenantId: string | null; traffic: TrafficSpec }
interface ApiKeyDto { id: string; prefix: string; tenantId: string | null; revokedUtc: string | null }
interface ApiKeyCreated { id: string; key: string; prefix: string; tenantId: string | null }
interface JwtRevocation { id: string; jwtId: string; tenantExternalKey: string | null; revokedUtc: string }

interface SecuritySpec {
  requireAuthentication: boolean
  allowApiKey: boolean
  allowJwt: boolean
  allowedIpCidrs: string[]
  deniedIpCidrs: string[]
}

interface TrafficSpec {
  requestsPerMinute: number
  maxConcurrent: number
}

const tab = ref('tenants')
const loading = ref(false)
const error = ref<string | null>(null)

const tenants = ref<TenantDto[]>([])
const securityPolicies = ref<SecurityPolicy[]>([])
const trafficPolicies = ref<TrafficPolicy[]>([])
const apiKeys = ref<ApiKeyDto[]>([])
const revokedJwts = ref<JwtRevocation[]>([])

const newTenantKey = ref('')
const createdApiKey = ref<string | null>(null)

const secRouteId = ref('')
const secForm = ref<SecuritySpec>({
  requireAuthentication: true,
  allowApiKey: true,
  allowJwt: true,
  allowedIpCidrs: ['127.0.0.0/8'],
  deniedIpCidrs: [],
})

const trafficRouteId = ref('')
const trafficTenantId = ref<string | null>(null)
const trafficForm = ref<TrafficSpec>({ requestsPerMinute: 120, maxConcurrent: 0 })

const revokeJwtId = ref('')

async function loadAll() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    const [t, s, tr, k, j] = await Promise.all([
      $api<TenantDto[]>(`/environments/${environmentId.value}/gateway/tenants`),
      $api<SecurityPolicy[]>(`/environments/${environmentId.value}/gateway/security-policies`),
      $api<TrafficPolicy[]>(`/environments/${environmentId.value}/gateway/traffic-policies`),
      auth.canManageGateway ? $api<ApiKeyDto[]>(`/environments/${environmentId.value}/gateway/api-keys`) : Promise.resolve([]),
      auth.canManageGateway ? $api<JwtRevocation[]>(`/environments/${environmentId.value}/gateway/revoked-jwts`) : Promise.resolve([]),
    ])
    tenants.value = t
    securityPolicies.value = s
    trafficPolicies.value = tr
    apiKeys.value = k
    revokedJwts.value = j
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    loading.value = false
  }
}

async function createTenant() {
  if (!auth.canManageGateway)
    return
  const key = newTenantKey.value.trim()
  if (!RESOURCE_ID_PATTERN.test(key)) {
    error.value = t('validation.resourceId')
    return
  }
  await $api(`/environments/${environmentId.value}/gateway/tenants`, {
    method: 'POST',
    body: { externalKey: newTenantKey.value.trim() },
  })
  newTenantKey.value = ''
  await loadAll()
}

async function saveSecurity() {
  if (!auth.canManageGateway)
    return
  await $api(`/environments/${environmentId.value}/gateway/security-policies`, {
    method: 'PUT',
    body: { routeId: secRouteId.value || null, security: secForm.value },
  })
  await loadAll()
}

async function saveTraffic() {
  if (!auth.canManageGateway)
    return
  await $api(`/environments/${environmentId.value}/gateway/traffic-policies`, {
    method: 'PUT',
    body: {
      routeId: trafficRouteId.value || null,
      tenantId: trafficTenantId.value,
      traffic: trafficForm.value,
    },
  })
  await loadAll()
}

async function createApiKey() {
  if (!auth.canManageGateway)
    return
  const created = await $api<ApiKeyCreated>(`/environments/${environmentId.value}/gateway/api-keys`, {
    method: 'POST',
    body: { tenantId: trafficTenantId.value, label: 'console' },
  })
  createdApiKey.value = created.key
  await loadAll()
}

async function revokeApiKey(id: string) {
  if (!auth.canManageGateway)
    return
  await $api(`/environments/${environmentId.value}/gateway/api-keys/${id}`, { method: 'DELETE' })
  await loadAll()
}

async function revokeJwt() {
  if (!auth.canManageGateway || !revokeJwtId.value.trim())
    return
  await $api(`/environments/${environmentId.value}/gateway/revoked-jwts`, {
    method: 'POST',
    body: { jwtId: revokeJwtId.value.trim(), tenantExternalKey: null },
  })
  revokeJwtId.value = ''
  await loadAll()
}

whenReady(loadAll)
watchEnvironment(loadAll)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraConsoleHelp
    guide-anchor="#scenario-step-gateway"
    text-key="consoleHelp.gateway"
  />
  <TaraGatewayAdminHint v-if="auth.isAdmin && auth.canManageGateway" />
  <VCard class="tara-gateway-tables">
    <VCardTitle class="d-flex align-center justify-space-between flex-wrap gap-3">
      <div>
        <div>{{ t('gateway.title') }}</div>
        <div class="text-body-2 text-medium-emphasis">
          {{ t('gateway.subtitle') }}
        </div>
      </div>
      <div class="d-flex gap-2">
        <VBtn
          variant="tonal"
          :loading="loading"
          @click="loadAll"
        >
          {{ t('gateway.refresh') }}
        </VBtn>
      </div>
    </VCardTitle>

    <VCardText>
      <VAlert
        v-if="error"
        type="error"
        class="mb-4"
        variant="tonal"
      >
        {{ error }}
      </VAlert>

      <VTabs
        v-model="tab"
        class="mb-4"
      >
        <VTab value="tenants">
          {{ t('gateway.tabs.tenants') }}
        </VTab>
        <VTab value="security">
          {{ t('gateway.tabs.security') }}
        </VTab>
        <VTab value="traffic">
          {{ t('gateway.tabs.traffic') }}
        </VTab>
        <VTab
          v-if="auth.canManageGateway"
          value="keys"
        >
          {{ t('gateway.tabs.apiKeys') }}
        </VTab>
        <VTab
          v-if="auth.canManageGateway"
          value="jwt"
        >
          {{ t('gateway.tabs.jwt') }}
        </VTab>
      </VTabs>

      <VWindow v-model="tab">
        <VWindowItem value="tenants">
          <div
            v-if="auth.canManageGateway"
            class="d-flex gap-2 mb-4"
          >
            <VTextField
              v-model="newTenantKey"
              density="compact"
              hide-details="auto"
              :rules="resourceId"
              :maxlength="TARA_LIMITS.resourceId"
            >
              <template #label>
                <TaraFieldLabel
                  :label="t('gateway.tenantKey')"
                  hint-key="gateway.fieldHints.tenantKey"
                />
              </template>
            </VTextField>
            <VBtn @click="createTenant">
              {{ t('gateway.addTenant') }}
            </VBtn>
          </div>
          <VTable density="compact">
            <thead>
              <tr>
                <th scope="col">{{ t('gateway.tenantKey') }}</th>
                <th scope="col">{{ t('gateway.enabled') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr
                v-for="row in tenants"
                :key="row.id"
              >
                <td>{{ row.externalKey }}</td>
                <td>{{ row.enabled ? '✓' : '—' }}</td>
              </tr>
            </tbody>
          </VTable>
        </VWindowItem>

        <VWindowItem value="security">
          <VRow
            v-if="auth.canManageGateway"
            class="mb-4"
          >
            <VCol cols="12" md="4">
              <VTextField
                v-model="secRouteId"
                hint="path-service-b or empty for *"
                persistent-hint
                hide-details="auto"
                :rules="resourceIdOptional"
                :maxlength="TARA_LIMITS.resourceId"
              >
                <template #label>
                  <TaraFieldLabel
                    :label="t('gateway.routeId')"
                    hint-key="gateway.fieldHints.routeId"
                  />
                </template>
              </VTextField>
            </VCol>
            <VCol cols="12" md="8" class="d-flex align-center gap-4 flex-wrap">
              <VSwitch
                v-model="secForm.requireAuthentication"
                hide-details
              >
                <template #label>
                  <TaraFieldLabel
                    :label="t('gateway.requireAuth')"
                    hint-key="gateway.fieldHints.requireAuth"
                  />
                </template>
              </VSwitch>
              <VSwitch
                v-model="secForm.allowApiKey"
                hide-details
              >
                <template #label>
                  <TaraFieldLabel
                    :label="t('gateway.allowApiKey')"
                    hint-key="gateway.fieldHints.allowApiKey"
                  />
                </template>
              </VSwitch>
              <VSwitch
                v-model="secForm.allowJwt"
                hide-details
              >
                <template #label>
                  <TaraFieldLabel
                    :label="t('gateway.allowJwt')"
                    hint-key="gateway.fieldHints.allowJwt"
                  />
                </template>
              </VSwitch>
              <VBtn
                color="primary"
                @click="saveSecurity"
              >
                {{ t('gateway.savePolicy') }}
              </VBtn>
            </VCol>
          </VRow>
          <VTable density="compact">
            <thead>
              <tr>
                <th scope="col">{{ t('gateway.routeId') }}</th>
                <th scope="col">{{ t('gateway.requireAuth') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr
                v-for="p in securityPolicies"
                :key="p.id"
              >
                <td>{{ p.routeId ?? '*' }}</td>
                <td>{{ p.security.requireAuthentication }}</td>
              </tr>
            </tbody>
          </VTable>
        </VWindowItem>

        <VWindowItem value="traffic">
          <VRow
            v-if="auth.canManageGateway"
            class="mb-4"
          >
            <VCol cols="12" md="3">
              <VTextField
                v-model="trafficRouteId"
                hide-details="auto"
                :rules="resourceIdOptional"
                :maxlength="TARA_LIMITS.resourceId"
              >
                <template #label>
                  <TaraFieldLabel
                    :label="t('gateway.routeId')"
                    hint-key="gateway.fieldHints.routeId"
                  />
                </template>
              </VTextField>
            </VCol>
            <VCol cols="12" md="3">
              <VTextField
                v-model.number="trafficForm.requestsPerMinute"
                type="number"
                hide-details="auto"
                :rules="rpmRules"
              >
                <template #label>
                  <TaraFieldLabel
                    :label="t('gateway.rpm')"
                    hint-key="gateway.fieldHints.rpm"
                  />
                </template>
              </VTextField>
            </VCol>
            <VCol cols="12" md="3" class="d-flex align-end">
              <VBtn
                color="primary"
                @click="saveTraffic"
              >
                {{ t('gateway.savePolicy') }}
              </VBtn>
            </VCol>
          </VRow>
          <VTable density="compact">
            <thead>
              <tr>
                <th scope="col">{{ t('gateway.routeId') }}</th>
                <th scope="col">{{ t('gateway.rpm') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr
                v-for="p in trafficPolicies"
                :key="p.id"
              >
                <td>{{ p.routeId ?? '*' }}</td>
                <td>{{ p.traffic.requestsPerMinute }}</td>
              </tr>
            </tbody>
          </VTable>
        </VWindowItem>

        <VWindowItem value="keys">
          <VAlert
            v-if="createdApiKey"
            type="warning"
            class="mb-4"
            variant="tonal"
          >
            {{ t('gateway.apiKeyOnce') }}: <code>{{ createdApiKey }}</code>
          </VAlert>
          <VBtn
            class="mb-4"
            @click="createApiKey"
          >
            {{ t('gateway.createApiKey') }}
          </VBtn>
          <VTable density="compact">
            <thead>
              <tr>
                <th scope="col">Prefix</th>
                <th scope="col">{{ t('gateway.revoked') }}</th>
                <th scope="col" />
              </tr>
            </thead>
            <tbody>
              <tr
                v-for="k in apiKeys"
                :key="k.id"
              >
                <td>{{ k.prefix }}</td>
                <td>{{ k.revokedUtc ?? '—' }}</td>
                <td>
                  <VBtn
                    v-if="!k.revokedUtc"
                    size="small"
                    variant="text"
                    @click="revokeApiKey(k.id)"
                  >
                    {{ t('gateway.revoke') }}
                  </VBtn>
                </td>
              </tr>
            </tbody>
          </VTable>
        </VWindowItem>

        <VWindowItem value="jwt">
          <div class="d-flex gap-2 mb-4">
            <VTextField
              v-model="revokeJwtId"
              density="compact"
              hide-details="auto"
              :rules="[required, maxLength(TARA_LIMITS.jwtId)]"
              :maxlength="TARA_LIMITS.jwtId"
            >
              <template #label>
                <TaraFieldLabel
                  :label="t('gateway.jwtId')"
                  hint-key="gateway.fieldHints.jwtId"
                />
              </template>
            </VTextField>
            <VBtn @click="revokeJwt">
              {{ t('gateway.revokeJwt') }}
            </VBtn>
          </div>
          <VTable density="compact">
            <thead>
              <tr>
                <th scope="col">{{ t('gateway.jwtId') }}</th>
                <th scope="col">{{ t('gateway.revoked') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr
                v-for="j in revokedJwts"
                :key="j.id"
              >
                <td><code>{{ j.jwtId }}</code></td>
                <td>{{ j.revokedUtc }}</td>
              </tr>
            </tbody>
          </VTable>
        </VWindowItem>
      </VWindow>
    </VCardText>
  </VCard>

  <TaraPublishPanel
    compact
    @published="loadAll"
  />
</template>