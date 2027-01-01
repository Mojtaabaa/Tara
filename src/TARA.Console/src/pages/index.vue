<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { useTaraDashboard } from '@/composables/useTaraDashboard'
import { useDashboardSla } from '@/composables/useDashboardSla'
import { useConsoleSiteSettings, resolveDashboardSla } from '@/composables/useConsoleSiteSettings'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useSlaWebhookAlert } from '@/composables/useSlaWebhookAlert'
import { useTaraInboxStore } from '@/stores/inbox'
import {
  USER_GUIDE_SCENARIO_CUSTOMER_URL,
  USER_GUIDE_URL,
  USER_GUIDE_VIEWER_URL,
} from '@/constants/userGuide'

const { t } = useI18n()
const auth = useAuthStore()
const inbox = useTaraInboxStore()
const { snapshot, loading, refreshing, error, refresh } = useTaraDashboard()
const siteSettings = useConsoleSiteSettings()
const { environmentId } = useTaraEnvironmentScope()
const slaThresholds = computed(() =>
  resolveDashboardSla(siteSettings.settings.value, environmentId.value),
)
const sla = useDashboardSla(snapshot, slaThresholds)

useSlaWebhookAlert(snapshot, computed(() => siteSettings.settings.value), environmentId, computed(() => auth.isAdmin))

onMounted(async () => {
  inbox.hydrate()
  await siteSettings.load()
})

const welcomeNote = computed(() => inbox.welcomeUnread)

function openWelcomeGuide() {
  const item = inbox.welcomeUnread
  if (item?.href)
    window.open(item.href, '_blank', 'noopener,noreferrer')
  inbox.dismissWelcomeOnHome()
}

const roleLabel = computed(() => {
  if (auth.isAdmin)
    return t('role.admin')
  if (auth.isTenantOperator)
    return t('role.tenantOperator')
  return t('role.viewer')
})

const quickLinks = computed(() => {
  if (auth.isTenantOperator) {
    return [
      { title: t('gateway.title'), to: { name: 'gateway' }, icon: 'ri-shield-keyhole-line', guide: '#scenario-step-gateway' },
      { title: t('dashboard.linkNodes'), to: { name: 'nodes' }, icon: 'ri-radar-line', guide: '#scenario-viewer-daily' },
      { title: t('dashboard.linkAnalytics'), to: { name: 'analytics' }, icon: 'ri-bar-chart-line', guide: '#scenario-step-reports' },
      { title: t('dashboard.linkActivities'), to: { name: 'activities' }, icon: 'ri-history-line', guide: '#scenario-viewer-daily' },
      { title: t('dashboard.linkErrors'), to: { name: 'errors' }, icon: 'ri-error-warning-line', guide: '#scenario-viewer-triage' },
      { title: t('dashboard.linkHealth'), to: { name: 'health' }, icon: 'ri-heart-pulse-line', guide: '#scenario-viewer-triage' },
    ]
  }
  if (auth.isAdmin) {
    return [
      { title: t('dashboard.linkClusters'), to: { name: 'clusters' }, icon: 'ri-server-line', guide: '#scenario-step-clusters' },
      { title: t('dashboard.linkRoutes'), to: { name: 'routes' }, icon: 'ri-route-line', guide: '#scenario-step-routes' },
      { title: t('dashboard.linkConfiguration'), to: { name: 'configuration' }, icon: 'ri-git-commit-line', guide: '#scenario-step-publish' },
      { title: t('dashboard.linkNodes'), to: { name: 'nodes' }, icon: 'ri-radar-line', guide: '#scenario-step-nodes' },
      { title: t('dashboard.linkAnalytics'), to: { name: 'analytics' }, icon: 'ri-bar-chart-line', guide: '#scenario-step-reports' },
      { title: t('dashboard.linkActivities'), to: { name: 'activities' }, icon: 'ri-history-line', guide: '#scenario-step-reports' },
      { title: t('dashboard.linkHealth'), to: { name: 'health' }, icon: 'ri-heart-pulse-line', guide: '#scenario-viewer-triage' },
    ]
  }
  return [
    { title: t('dashboard.linkNodes'), to: { name: 'nodes' }, icon: 'ri-radar-line', guide: '#scenario-viewer-daily' },
    { title: t('dashboard.linkAnalytics'), to: { name: 'analytics' }, icon: 'ri-bar-chart-line', guide: '#scenario-step-reports' },
    { title: t('dashboard.linkActivities'), to: { name: 'activities' }, icon: 'ri-history-line', guide: '#scenario-viewer-daily' },
    { title: t('dashboard.linkErrors'), to: { name: 'errors' }, icon: 'ri-error-warning-line', guide: '#scenario-viewer-triage' },
    { title: t('dashboard.linkHealth'), to: { name: 'health' }, icon: 'ri-heart-pulse-line', guide: '#scenario-viewer-triage' },
    { title: t('dashboard.linkClustersView'), to: { name: 'clusters' }, icon: 'ri-server-line', guide: '#scenario-viewer-menu' },
    { title: t('dashboard.linkConfigurationView'), to: { name: 'configuration' }, icon: 'ri-git-commit-line', guide: '#scenario-viewer-menu' },
  ]
})
</script>

<template>
  <TaraEnvironmentBar />
  <div>
    <TaraErrorState
      v-if="error"
      :message="error"
      class="mb-4"
      @retry="refresh"
    />

    <VAlert
      v-if="welcomeNote"
      type="info"
      variant="tonal"
      class="mb-4"
      closable
      @click:close="inbox.dismissWelcomeOnHome()"
    >
      <div class="d-flex flex-wrap align-center gap-2">
        <span>{{ welcomeNote.subtitle }}</span>
        <VBtn
          size="small"
          variant="outlined"
          @click="openWelcomeGuide"
        >
          {{ t('inbox.openGuide') }}
        </VBtn>
      </div>
    </VAlert>

    <VAlert
      v-if="sla.hasAlert && snapshot"
      type="warning"
      variant="tonal"
      class="mb-4"
    >
      {{ t('dashboard.slaAlert') }}
    </VAlert>

    <TaraAdminSetupWizard v-if="auth.isAdmin" />
    <TaraAdminGoLiveChecklist
      v-if="auth.isAdmin"
      :snapshot="snapshot"
    />
    <TaraAnalyticsSetupBanner
      v-if="auth.isAdmin && snapshot?.analyticsUnavailable"
    />
    <TaraViewerDailyChecklist v-if="!auth.isAdmin" />

    <VCard class="mb-4">
      <VCardTitle class="d-flex flex-wrap gap-2 justify-space-between align-center">
        <span>{{ t('Home') }}</span>
        <div class="d-flex flex-wrap gap-2">
          <VBtn
            v-if="auth.isAdmin"
            size="small"
            variant="tonal"
            :href="USER_GUIDE_SCENARIO_CUSTOMER_URL"
            target="_blank"
            rel="noopener"
          >
            <VIcon
              icon="ri-map-pin-line"
              start
            />
            {{ t('dashboard.scenarioGuide') }}
          </VBtn>
          <VBtn
            v-else
            size="small"
            variant="tonal"
            color="secondary"
            :href="USER_GUIDE_VIEWER_URL"
            target="_blank"
            rel="noopener"
          >
            <VIcon
              icon="ri-eye-line"
              start
            />
            {{ t('dashboard.viewerGuide') }}
          </VBtn>
          <VBtn
            size="small"
            variant="text"
            :href="USER_GUIDE_URL"
            target="_blank"
            rel="noopener"
          >
            {{ t('dashboard.fullGuide') }}
          </VBtn>
        </div>
      </VCardTitle>
      <VCardText>
        <p class="mb-2">
          {{ auth.userName }}
          <VChip
            size="small"
            color="primary"
            variant="tonal"
            class="ms-1"
          >
            {{ roleLabel }}
          </VChip>
        </p>
        <p class="text-body-2 text-medium-emphasis">
          {{ t('dashboard.subtitle') }}
        </p>
        <p class="text-body-2 mt-3 mb-0">
          {{
            auth.isAdmin
              ? t('dashboard.operatorHint')
              : auth.isTenantOperator
                ? t('dashboard.tenantHint')
                : t('dashboard.viewerHint')
          }}
        </p>
      </VCardText>
    </VCard>

    <VRow class="mb-4">
      <VCol
        cols="12"
        md="3"
      >
        <VCard
          :loading="loading"
          :color="sla.levelColor(sla.nodesLevel.value)"
          variant="tonal"
        >
          <VCardText>
            <div class="text-caption text-medium-emphasis">
              {{ t('dashboard.nodesOnline') }}
            </div>
            <div class="text-h5">
              {{ snapshot ? `${snapshot.nodesOnline} / ${snapshot.nodeCount}` : '—' }}
            </div>
          </VCardText>
        </VCard>
      </VCol>
      <VCol
        cols="12"
        md="3"
      >
        <VCard
          :loading="loading"
          :color="sla.levelColor(sla.destinationsLevel.value)"
          variant="tonal"
        >
          <VCardText>
            <div class="text-caption text-medium-emphasis">
              {{ t('dashboard.destinationsHealthy') }}
            </div>
            <div class="text-h5">
              {{ snapshot ? `${snapshot.destinationsHealthy} / ${snapshot.destinationsTotal}` : '—' }}
            </div>
            <VChip
              v-if="snapshot?.runtimeStale"
              size="x-small"
              color="warning"
              class="mt-1"
            >
              {{ t('dashboard.healthStale') }}
            </VChip>
          </VCardText>
        </VCard>
      </VCol>
      <VCol
        cols="12"
        md="3"
      >
        <VCard
          :loading="loading"
          :color="sla.levelColor(sla.maintenanceLevel.value)"
          variant="tonal"
        >
          <VCardText>
            <div class="text-caption text-medium-emphasis">
              {{ t('dashboard.maintenance') }}
            </div>
            <div class="text-h6">
              {{ snapshot?.inMaintenance ? t('dashboard.maintenanceYes') : t('dashboard.maintenanceNo') }}
            </div>
          </VCardText>
        </VCard>
      </VCol>
      <VCol
        cols="12"
        md="3"
      >
        <VCard
          :loading="loading"
          :color="sla.levelColor(
            sla.availabilityLevel.value === 'crit' || sla.latencyLevel.value === 'crit'
              ? 'crit'
              : sla.availabilityLevel.value === 'warn' || sla.latencyLevel.value === 'warn'
                ? 'warn'
                : 'ok',
          )"
          variant="tonal"
        >
          <VCardText>
            <div class="text-caption text-medium-emphasis">
              {{ t('dashboard.trafficLive') }}
            </div>
            <template v-if="snapshot && !snapshot.analyticsUnavailable">
              <div class="text-body-2">
                {{ t('analytics.requests') }}: {{ snapshot.requestCount }}
              </div>
              <div class="text-body-2">
                SLA: {{ snapshot.availabilityPercent }}% · P95: {{ snapshot.latencyP95Ms }} ms
              </div>
            </template>
            <div
              v-else
              class="text-body-2 text-medium-emphasis"
            >
              {{ t('dashboard.analyticsSetupHint') }}
            </div>
          </VCardText>
        </VCard>
      </VCol>
    </VRow>

    <VCard
      v-if="auth.isAdmin && snapshot?.outboxPending != null"
      class="mb-4"
      variant="tonal"
    >
      <VCardText class="d-flex flex-wrap gap-2 align-center">
        <span>{{ t('dashboard.integrationsLine', { mode: snapshot.publishMode, pending: snapshot.outboxPending }) }}</span>
        <VBtn
          size="small"
          variant="outlined"
          :to="{ name: 'configuration' }"
        >
          {{ t('dashboard.linkConfiguration') }}
        </VBtn>
      </VCardText>
    </VCard>

    <h2 class="text-h6 mb-3">
      {{ t('dashboard.quickTasks') }}
    </h2>
    <VRow class="mb-4">
      <VCol
        v-for="link in quickLinks"
        :key="link.title"
        cols="12"
        sm="6"
        md="4"
      >
        <VCard>
          <VCardText>
            <VIcon
              :icon="link.icon"
              class="mb-2"
            />
            <div class="text-subtitle-1 mb-2">
              {{ link.title }}
            </div>
            <div class="d-flex flex-wrap gap-2">
              <VBtn
                size="small"
                color="primary"
                :to="link.to"
              >
                {{ t('dashboard.openPage') }}
              </VBtn>
              <VBtn
                size="small"
                variant="text"
                :href="`${USER_GUIDE_URL}${link.guide}`"
                target="_blank"
                rel="noopener"
              >
                {{ t('dashboard.readStep') }}
              </VBtn>
            </div>
          </VCardText>
        </VCard>
      </VCol>
    </VRow>

    <div class="d-flex gap-2">
      <VBtn
        :loading="loading || refreshing"
        @click="refresh"
      >
        {{ t('dashboard.refresh') }}
      </VBtn>
    </div>
  </div>
</template>