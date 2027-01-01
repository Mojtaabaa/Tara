<script setup lang="ts">
import { USER_GUIDE_SCENARIO_CUSTOMER_URL, USER_GUIDE_URL } from '@/constants/userGuide'

const { t } = useI18n()

const OPEN_KEY = 'tara-setup-wizard-open-v1'
const expanded = ref(localStorage.getItem(OPEN_KEY) !== '0')

watch(expanded, value => {
  localStorage.setItem(OPEN_KEY, value ? '1' : '0')
})

function toggleExpanded() {
  expanded.value = !expanded.value
}

const steps = computed(() => [
  {
    key: 'env',
    icon: 'ri-stack-line',
    title: t('wizard.stepEnv'),
    body: t('wizard.stepEnvBody'),
    to: { name: 'root' },
    guide: '#scenario-step-login',
  },
  {
    key: 'clusters',
    icon: 'ri-server-line',
    title: t('wizard.stepClusters'),
    body: t('wizard.stepClustersBody'),
    to: { name: 'clusters' },
    guide: '#scenario-step-clusters',
  },
  {
    key: 'routes',
    icon: 'ri-route-line',
    title: t('wizard.stepRoutes'),
    body: t('wizard.stepRoutesBody'),
    to: { name: 'routes' },
    guide: '#scenario-step-routes',
  },
  {
    key: 'publish',
    icon: 'ri-git-commit-line',
    title: t('wizard.stepPublish'),
    body: t('wizard.stepPublishBody'),
    to: { name: 'configuration' },
    guide: '#scenario-step-publish',
  },
  {
    key: 'nodes',
    icon: 'ri-radar-line',
    title: t('wizard.stepNodes'),
    body: t('wizard.stepNodesBody'),
    to: { name: 'nodes' },
    guide: '#scenario-step-nodes',
  },
])
</script>

<template>
  <VCard class="mb-4">
    <VCardTitle
      class="d-flex align-center justify-space-between cursor-pointer"
      role="button"
      tabindex="0"
      :aria-expanded="expanded"
      @click="toggleExpanded"
      @keydown.enter.prevent="toggleExpanded"
      @keydown.space.prevent="toggleExpanded"
    >
      <span>
        <VIcon
          icon="ri-compass-3-line"
          class="me-2"
          aria-hidden="true"
        />
        {{ t('wizard.title') }}
      </span>
      <VIcon
        :icon="expanded ? 'ri-arrow-up-s-line' : 'ri-arrow-down-s-line'"
        aria-hidden="true"
      />
    </VCardTitle>
    <VExpandTransition>
      <VCardText v-show="expanded">
        <p class="text-body-2 text-medium-emphasis mb-4">
          {{ t('wizard.subtitle') }}
        </p>
        <VRow>
          <VCol
            v-for="(step, index) in steps"
            :key="step.key"
            cols="12"
            md="6"
            lg="4"
          >
            <VCard variant="tonal">
              <VCardText>
                <div class="d-flex align-center gap-2 mb-2">
                  <VAvatar
                    size="28"
                    color="primary"
                    variant="flat"
                  >
                    <span class="text-caption">{{ index + 1 }}</span>
                  </VAvatar>
                  <VIcon :icon="step.icon" />
                  <span class="text-subtitle-2">{{ step.title }}</span>
                </div>
                <p class="text-body-2 mb-3">
                  {{ step.body }}
                </p>
                <div class="d-flex flex-wrap gap-2">
                  <VBtn
                    size="small"
                    color="primary"
                    :to="step.to"
                  >
                    {{ t('wizard.openPage') }}
                  </VBtn>
                  <VBtn
                    size="small"
                    variant="text"
                    :href="`${USER_GUIDE_URL}${step.guide}`"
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
        <div class="mt-3">
          <VBtn
            size="small"
            variant="outlined"
            :href="USER_GUIDE_SCENARIO_CUSTOMER_URL"
            target="_blank"
            rel="noopener"
          >
            {{ t('dashboard.scenarioGuide') }}
          </VBtn>
        </div>
      </VCardText>
    </VExpandTransition>
  </VCard>
</template>