<script setup lang="ts">
defineOptions({ inheritAttrs: false })

const props = withDefaults(defineProps<{
  modelValue: string
  label?: string
  placeholder?: string
  debounceMs?: number
  loading?: boolean
  disabled?: boolean
}>(), {
  label: undefined,
  placeholder: undefined,
  debounceMs: 250,
  loading: false,
  disabled: false,
})

const emit = defineEmits<{ 'update:modelValue': [value: string] }>()
const { t } = useI18n()
const inner = ref(props.modelValue)

watch(() => props.modelValue, value => {
  if (value !== inner.value)
    inner.value = value
})

let timer: ReturnType<typeof setTimeout> | undefined
watch(inner, value => {
  if (timer)
    clearTimeout(timer)
  if (props.debounceMs <= 0) {
    emit('update:modelValue', value)
    return
  }
  timer = setTimeout(() => emit('update:modelValue', value), props.debounceMs)
})

onBeforeUnmount(() => {
  if (timer)
    clearTimeout(timer)
})
</script>

<template>
  <VTextField
    v-bind="$attrs"
    v-model="inner"
    :label="props.label ?? t('actions.search')"
    :placeholder="props.placeholder"
    :disabled="props.disabled"
    prepend-inner-icon="ri-search-line"
    clearable
    density="compact"
    hide-details
    :loading="props.loading || undefined"
    role="searchbox"
  />
</template>
