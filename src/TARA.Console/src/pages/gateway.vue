<script setup lang="ts">
import { TARA_DEV_ENVIRONMENT_ID } from '@/constants/tara'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const auth = useAuthStore()
const environmentId = TARA_DEV_ENVIRONMENT_ID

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

const secRouteId = ref('path-service-b')
const secForm = ref<SecuritySpec>({
  requireAuthentication: true,
  allowApiKey: true,
  allowJwt: true,
  allowedIpCidrs: ['127.0.0.0/8'],
  deniedIpCidrs: [],
})

const trafficRouteId = ref('path-service-b')
const trafficTenantId = ref<string | null>(null)
const trafficForm = ref<TrafficSpec>({ requestsPerMinute: 120, maxConcurrent: 0 })

const revokeJwtId = ref('')

async function loadAll() {
  loading.value = true
  error.value = null
  try {
    const [t, s, tr, k, j] = await Promise.all([
      $api<TenantDto[]>(`/environments/${environmentId}/gateway/tenants`),
      $api<SecurityPolicy[]>(`/environments/${environmentId}/gateway/security-policies`),
      $api<TrafficPolicy[]>(`/environments/${environmentId}/gateway/traffic-policies`),
      auth.isAdmin ? $api<ApiKeyDto[]>(`/environments/${environmentId}/gateway/api-keys`) : Promise.resolve([]),
      auth.isAdmin ? $api<JwtRevocation[]>(`/environments/${environmentId}/gateway/revoked-jwts`) : Promise.resolve([]),
    ])
    tenants.value = t
    securityPolicies.value = s
    trafficPolicies.value = tr
    apiKeys.value = k
    revokedJwts.value = j
  }
  catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  }
  finally {
    loading.value = false
  }
}

async function createTenant() {
  if (!auth.isAdmin || !newTenantKey.value.trim())
    return
  await $api(`/environments/${environmentId}/gateway/tenants`, {
    method: 'POST',
    body: { externalKey: newTenantKey.value.trim() },
  })
  newTenantKey.value = ''
  await loadAll()
}

async function saveSecurity() {
  if (!auth.isAdmin)
    return
  await $api(`/environments/${environmentId}/gateway/security-policies`, {
    method: 'PUT',
    body: { routeId: secRouteId.value || null, security: secForm.value },
  })
  await loadAll()
}

async function saveTraffic() {
  if (!auth.isAdmin)
    return
  await $api(`/environments/${environmentId}/gateway/traffic-policies`, {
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
  if (!auth.isAdmin)
    return
  const created = await $api<ApiKeyCreated>(`/environments/${environmentId}/gateway/api-keys`, {
    method: 'POST',
    body: { tenantId: trafficTenantId.value, label: 'console' },
  })
  createdApiKey.value = created.key
  await loadAll()
}

async function revokeApiKey(id: string) {
  if (!auth.isAdmin)
    return
  await $api(`/environments/${environmentId}/gateway/api-keys/${id}`, { method: 'DELETE' })
  await loadAll()
}

async function revokeJwt() {
  if (!auth.isAdmin || !revokeJwtId.value.trim())
    return
  await $api(`/environments/${environmentId}/gateway/revoked-jwts`, {
    method: 'POST',
    body: { jwtId: revokeJwtId.value.trim(), tenantExternalKey: null },
  })
  revokeJwtId.value = ''
  await loadAll()
}

async function publishGateway() {
  if (!auth.isAdmin)
    return
  loading.value = true
  try {
    await $api(`/environments/${environmentId}/publish/snapshot`, { method: 'POST' })
  }
  finally {
    loading.value = false
  }
}

onMounted(loadAll)
</script>

<template>
  <VCard>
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
        <VBtn
          v-if="auth.isAdmin"
          color="primary"
          :loading="loading"
          @click="publishGateway"
        >
          {{ t('gateway.publish') }}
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
          v-if="auth.isAdmin"
          value="keys"
        >
          {{ t('gateway.tabs.apiKeys') }}
        </VTab>
        <VTab
          v-if="auth.isAdmin"
          value="jwt"
        >
          {{ t('gateway.tabs.jwt') }}
        </VTab>
      </VTabs>

      <VWindow v-model="tab">
        <VWindowItem value="tenants">
          <div
            v-if="auth.isAdmin"
            class="d-flex gap-2 mb-4"
          >
            <VTextField
              v-model="newTenantKey"
              :label="t('gateway.tenantKey')"
              density="compact"
              hide-details
            />
            <VBtn @click="createTenant">
              {{ t('gateway.addTenant') }}
            </VBtn>
          </div>
          <VTable density="compact">
            <thead>
              <tr>
                <th>{{ t('gateway.tenantKey') }}</th>
                <th>{{ t('gateway.enabled') }}</th>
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
            v-if="auth.isAdmin"
            class="mb-4"
          >
            <VCol cols="12" md="4">
              <VTextField
                v-model="secRouteId"
                :label="t('gateway.routeId')"
                hint="path-service-b or empty for *"
                persistent-hint
              />
            </VCol>
            <VCol cols="12" md="8" class="d-flex align-center gap-4 flex-wrap">
              <VSwitch
                v-model="secForm.requireAuthentication"
                :label="t('gateway.requireAuth')"
                hide-details
              />
              <VSwitch
                v-model="secForm.allowApiKey"
                :label="t('gateway.allowApiKey')"
                hide-details
              />
              <VSwitch
                v-model="secForm.allowJwt"
                :label="t('gateway.allowJwt')"
                hide-details
              />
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
                <th>{{ t('gateway.routeId') }}</th>
                <th>{{ t('gateway.requireAuth') }}</th>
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
            v-if="auth.isAdmin"
            class="mb-4"
          >
            <VCol cols="12" md="3">
              <VTextField
                v-model="trafficRouteId"
                :label="t('gateway.routeId')"
              />
            </VCol>
            <VCol cols="12" md="3">
              <VTextField
                v-model.number="trafficForm.requestsPerMinute"
                type="number"
                :label="t('gateway.rpm')"
              />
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
                <th>{{ t('gateway.routeId') }}</th>
                <th>{{ t('gateway.rpm') }}</th>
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
                <th>Prefix</th>
                <th>{{ t('gateway.revoked') }}</th>
                <th />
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
              :label="t('gateway.jwtId')"
              density="compact"
              hide-details
            />
            <VBtn @click="revokeJwt">
              {{ t('gateway.revokeJwt') }}
            </VBtn>
          </div>
          <VTable density="compact">
            <thead>
              <tr>
                <th>{{ t('gateway.jwtId') }}</th>
                <th>{{ t('gateway.revoked') }}</th>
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
</template>