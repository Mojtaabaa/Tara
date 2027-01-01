<script setup lang="ts">
const props = defineProps<{
  environmentId: string | null
  versions: number[]
}>()

const { t } = useI18n()

interface CompareResult {
  leftVersion: number
  rightVersion: number
  identicalSha256: boolean
  routesAdded: string[]
  routesRemoved: string[]
  clustersAdded: string[]
  clustersRemoved: string[]
  destinationCountChanges: Array<{
    clusterId: string
    leftDestinationCount: number
    rightDestinationCount: number
  }>
}

const left = ref<number | null>(null)
const right = ref<number | null>(null)
const loading = ref(false)
const error = ref<string | null>(null)
const result = ref<CompareResult | null>(null)

watch(
  () => props.versions,
  (list) => {
    if (list.length >= 2) {
      right.value = list[0]
      left.value = list[1]
    }
    else if (list.length === 1) {
      right.value = list[0]
      left.value = list[0]
    }
  },
  { immediate: true },
)

const hasChanges = computed(() => {
  const r = result.value
  if (!r)
    return false
  if (r.identicalSha256)
    return false
  return r.routesAdded.length > 0
    || r.routesRemoved.length > 0
    || r.clustersAdded.length > 0
    || r.clustersRemoved.length > 0
    || r.destinationCountChanges.length > 0
})

async function compare() {
  if (!props.environmentId || left.value == null || right.value == null)
    return
  loading.value = true
  error.value = null
  result.value = null
  try {
    result.value = await $api<CompareResult>(
      `/environments/${props.environmentId}/versions/compare`,
      { query: { left: left.value, right: right.value } },
    )
  }
  catch (e: unknown) {
    error.value = e instanceof Error ? e.message : String(e)
  }
  finally {
    loading.value = false
  }
}
</script>

<template>
  <div
    v-if="versions.length >= 2"
    class="mt-4"
  >
    <h3 class="text-subtitle-1 mb-2">
      {{ t('versions.compareTitle') }}
    </h3>
    <p class="text-body-2 text-medium-emphasis mb-3">
      {{ t('versions.compareHint') }}
    </p>
    <div class="d-flex flex-wrap gap-3 align-center mb-3">
      <VSelect
        v-model="left"
        :items="versions"
        density="compact"
        style="max-width: 10rem"
        hide-details
      >
        <template #label>
          <TaraFieldLabel
            :label="t('versions.compareLeft')"
            hint-key="versions.fieldHints.compareLeft"
          />
        </template>
      </VSelect>
      <span class="text-medium-emphasis">→</span>
      <VSelect
        v-model="right"
        :items="versions"
        density="compact"
        style="max-width: 10rem"
        hide-details
      >
        <template #label>
          <TaraFieldLabel
            :label="t('versions.compareRight')"
            hint-key="versions.fieldHints.compareRight"
          />
        </template>
      </VSelect>
      <VBtn
        size="small"
        color="primary"
        :loading="loading"
        @click="compare"
      >
        {{ t('versions.compareRun') }}
      </VBtn>
    </div>
    <VAlert
      v-if="error"
      type="error"
      density="compact"
      class="mb-3"
    >
      {{ error }}
    </VAlert>
    <VAlert
      v-else-if="result?.identicalSha256"
      type="success"
      variant="tonal"
      density="compact"
      class="mb-3"
    >
      {{ t('versions.compareIdentical') }}
    </VAlert>
    <template v-else-if="result && hasChanges">
      <VTable
        v-if="result.routesAdded.length || result.routesRemoved.length"
        density="compact"
        class="mb-3"
      >
        <thead>
          <tr>
            <th scope="col">{{ t('versions.compareRoutes') }}</th>
            <th scope="col" />
          </tr>
        </thead>
        <tbody>
          <tr
            v-for="id in result.routesAdded"
            :key="`+${id}`"
          >
            <td><VChip size="x-small" color="success">+</VChip> {{ id }}</td>
          </tr>
          <tr
            v-for="id in result.routesRemoved"
            :key="`-${id}`"
          >
            <td><VChip size="x-small" color="error">−</VChip> {{ id }}</td>
          </tr>
        </tbody>
      </VTable>
      <VTable
        v-if="result.clustersAdded.length || result.clustersRemoved.length"
        density="compact"
        class="mb-3"
      >
        <thead>
          <tr>
            <th scope="col">{{ t('versions.compareClusters') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr
            v-for="id in result.clustersAdded"
            :key="`c+${id}`"
          >
            <td><VChip size="x-small" color="success">+</VChip> {{ id }}</td>
          </tr>
          <tr
            v-for="id in result.clustersRemoved"
            :key="`c-${id}`"
          >
            <td><VChip size="x-small" color="error">−</VChip> {{ id }}</td>
          </tr>
        </tbody>
      </VTable>
      <VTable
        v-if="result.destinationCountChanges.length"
        density="compact"
      >
        <thead>
          <tr>
            <th scope="col">{{ t('versions.compareDestinations') }}</th>
            <th scope="col">{{ t('versions.compareLeft') }}</th>
            <th scope="col">{{ t('versions.compareRight') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr
            v-for="row in result.destinationCountChanges"
            :key="row.clusterId"
          >
            <td>{{ row.clusterId }}</td>
            <td>{{ row.leftDestinationCount }}</td>
            <td>{{ row.rightDestinationCount }}</td>
          </tr>
        </tbody>
      </VTable>
    </template>
    <p
      v-else-if="result"
      class="text-medium-emphasis mb-0"
    >
      {{ t('versions.compareNoStructuralDiff') }}
    </p>
  </div>
</template>