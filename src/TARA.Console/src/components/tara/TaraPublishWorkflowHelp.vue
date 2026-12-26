<script setup lang="ts">
import { USER_GUIDE_URL } from '@/constants/userGuide'

const props = defineProps<{
  /** i18n prefix, e.g. `clusters.publishWorkflow` */
  i18nPrefix: string
  guideAnchor?: string
}>()

const { t, tm } = useI18n()

const guideHref = computed(() =>
  props.guideAnchor ? `${USER_GUIDE_URL}${props.guideAnchor}` : USER_GUIDE_URL,
)

const stepKeys = ['validate', 'plan', 'publish', 'approval'] as const

function stepTitle(key: typeof stepKeys[number]) {
  return t(`${props.i18nPrefix}.steps.${key}.title`)
}

function stepBody(key: typeof stepKeys[number]) {
  return t(`${props.i18nPrefix}.steps.${key}.body`)
}

const bullets = computed(() => {
  const raw = tm(`${props.i18nPrefix}.bullets`)
  if (Array.isArray(raw))
    return raw as string[]
  return []
})

/** Open by default so operators see the workflow on Clusters. */
const panel = ref(0)
</script>

<template>
  <VExpansionPanels
    v-model="panel"
    variant="accordion"
    class="mb-4"
  >
    <VExpansionPanel>
      <VExpansionPanelTitle class="text-body-1 py-3">
        <VIcon
          icon="ri-git-commit-line"
          size="20"
          class="me-2 text-medium-emphasis"
        />
        {{ t(`${i18nPrefix}.title`) }}
      </VExpansionPanelTitle>
      <VExpansionPanelText>
        <p class="text-body-2 mb-3">
          {{ t(`${i18nPrefix}.philosophy`) }}
        </p>
        <p class="text-body-2 text-medium-emphasis mb-4">
          {{ t(`${i18nPrefix}.draftVsLive`) }}
        </p>

        <VRow dense>
          <VCol
            v-for="key in stepKeys"
            :key="key"
            cols="12"
            md="6"
          >
            <VCard
              variant="outlined"
              class="h-100"
            >
              <VCardTitle class="text-subtitle-2 pb-1">
                {{ stepTitle(key) }}
              </VCardTitle>
              <VCardText class="text-body-2 pt-0">
                {{ stepBody(key) }}
              </VCardText>
            </VCard>
          </VCol>
        </VRow>

        <p class="text-subtitle-2 mt-4 mb-2">
          {{ t(`${i18nPrefix}.orderTitle`) }}
        </p>
        <ol class="text-body-2 mb-3 ps-4">
          <li
            v-for="(line, i) in bullets"
            :key="i"
            class="mb-1"
          >
            {{ line }}
          </li>
        </ol>

        <VBtn
          v-if="guideAnchor"
          size="small"
          variant="outlined"
          :href="guideHref"
          target="_blank"
          rel="noopener"
        >
          {{ t(`${i18nPrefix}.guideLink`) }}
        </VBtn>
      </VExpansionPanelText>
    </VExpansionPanel>
  </VExpansionPanels>
</template>