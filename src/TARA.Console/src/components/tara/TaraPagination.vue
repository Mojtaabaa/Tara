<script setup lang="ts">
import { mergeProps } from 'vue'
import { VPagination as VuetifyVPagination } from 'vuetify/components/VPagination'

const props = withDefaults(defineProps<{
  length: number
  density?: 'default' | 'comfortable' | 'compact'
  showFirstLastPage?: boolean
}>(), {
  density: 'compact',
  showFirstLastPage: true,
})

const page = defineModel<number>({ required: true })
const { t } = useI18n()
</script>

<template>
  <VuetifyVPagination
    v-model="page"
    :length="props.length"
    :density="props.density"
    :show-first-last-page="props.showFirstLastPage"
    class="tara-pagination"
    :aria-label="t('pagination.label')"
  >
    <template
      v-if="showFirstLastPage"
      #first="slot"
    >
      <VTooltip
        :text="t('pagination.first')"
        location="top"
      >
        <template #activator="{ props: tipProps }">
          <VBtn
            v-bind="mergeProps(slot, tipProps)"
            :icon="slot.icon"
            :disabled="slot.disabled"
            :aria-label="t('pagination.first')"
            variant="tonal"
            @click="slot.onClick"
          />
        </template>
      </VTooltip>
    </template>
    <template #prev="slot">
      <VTooltip
        :text="t('pagination.prev')"
        location="top"
      >
        <template #activator="{ props: tipProps }">
          <VBtn
            v-bind="mergeProps(slot, tipProps)"
            :icon="slot.icon"
            :disabled="slot.disabled"
            :aria-label="t('pagination.prev')"
            variant="tonal"
            @click="slot.onClick"
          />
        </template>
      </VTooltip>
    </template>
    <template #item="item">
      <VTooltip
        v-if="item.page !== '...'"
        :text="t('pagination.page', { page: item.page })"
        location="top"
      >
        <template #activator="{ props: tipProps }">
          <VBtn
            v-bind="mergeProps(item.props, tipProps)"
            :color="item.isActive ? 'primary' : undefined"
            :aria-label="t('pagination.page', { page: item.page })"
            :aria-current="item.isActive ? 'page' : undefined"
            variant="tonal"
          >
            {{ item.page }}
          </VBtn>
        </template>
      </VTooltip>
      <VBtn
        v-else
        v-bind="item.props"
        variant="tonal"
        disabled
      >
        {{ item.page }}
      </VBtn>
    </template>
    <template #next="slot">
      <VTooltip
        :text="t('pagination.next')"
        location="top"
      >
        <template #activator="{ props: tipProps }">
          <VBtn
            v-bind="mergeProps(slot, tipProps)"
            :icon="slot.icon"
            :disabled="slot.disabled"
            :aria-label="t('pagination.next')"
            variant="tonal"
            @click="slot.onClick"
          />
        </template>
      </VTooltip>
    </template>
    <template
      v-if="showFirstLastPage"
      #last="slot"
    >
      <VTooltip
        :text="t('pagination.last')"
        location="top"
      >
        <template #activator="{ props: tipProps }">
          <VBtn
            v-bind="mergeProps(slot, tipProps)"
            :icon="slot.icon"
            :disabled="slot.disabled"
            :aria-label="t('pagination.last')"
            variant="tonal"
            @click="slot.onClick"
          />
        </template>
      </VTooltip>
    </template>
  </VuetifyVPagination>
</template>

<style scoped>
:deep(.v-pagination__list) {
  flex-wrap: wrap;
  justify-content: center;
  gap: 2px;
}

html[dir='rtl'] .tara-pagination :deep(.v-pagination__list) {
  flex-direction: row-reverse;
}
</style>
