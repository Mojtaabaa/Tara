<script setup lang="ts">
defineOptions({ inheritAttrs: false })

const props = withDefaults(defineProps<{
  headers: unknown[]
  items: unknown[]
  loading?: boolean
  error?: string | null
  emptyTitle?: string
  emptyDescription?: string
  emptyIcon?: string
  emptyVariant?: 'empty' | 'no-results' | 'filtered'
  mobile?: boolean
  density?: 'default' | 'comfortable' | 'compact'
  itemValue?: string
  itemsPerPage?: number
  hideDefaultFooter?: boolean
  loadingText?: string
}>(), {
  loading: false,
  error: null,
  emptyTitle: undefined,
  emptyDescription: undefined,
  emptyIcon: undefined,
  emptyVariant: 'empty',
  mobile: undefined,
  density: 'comfortable',
  itemValue: undefined,
  itemsPerPage: undefined,
  hideDefaultFooter: undefined,
  loadingText: undefined,
})

const emit = defineEmits<{ retry: [] }>()
const { t } = useI18n()
const slots = useSlots()

const forwardedSlots = computed(() =>
  Object.keys(slots).filter(name => name !== 'toolbar' && name !== 'error'),
)
</script>

<template>
  <div class="tara-data-table tara-table-responsive">
    <slot name="toolbar" />
    <TaraErrorState
      v-if="props.error && !props.loading && !props.items.length"
      :message="props.error"
      @retry="emit('retry')"
    />
    <VDataTable
      v-else
      v-bind="$attrs"
      :headers="props.headers as any"
      :items="props.items as any"
      :loading="props.loading"
      :mobile="props.mobile"
      :density="props.density"
      :item-value="props.itemValue"
      :items-per-page="props.itemsPerPage"
      :hide-default-footer="props.hideDefaultFooter"
      :loading-text="props.loadingText ?? t('common.loading')"
    >
      <template
        v-for="slotName in forwardedSlots"
        :key="slotName"
        #[slotName]="slotProps"
      >
        <slot
          :name="slotName"
          v-bind="slotProps ?? {}"
        />
      </template>
      <template
        v-if="!slots['no-data']"
        #no-data
      >
        <TaraEmptyState
          :icon="props.emptyIcon"
          :title="props.emptyTitle"
          :description="props.emptyDescription"
          :variant="props.emptyVariant"
        >
          <template
            v-if="slots['empty-action']"
            #action
          >
            <slot name="empty-action" />
          </template>
        </TaraEmptyState>
      </template>
      <template
        v-if="slots['empty-action'] && slots['no-data']"
        #no-data
      >
        <slot name="no-data" />
        <div class="d-flex justify-center mt-3">
          <slot name="empty-action" />
        </div>
      </template>
    </VDataTable>
  </div>
</template>
