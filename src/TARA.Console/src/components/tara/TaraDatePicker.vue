<script setup lang="ts">
import type { TaraCalendar, TaraDateInputType } from '@/utils/taraDate'
import {
  formatTaraDate,
  formatTaraLocalValue,
  getTaraCalendarCells,
  getTaraCalendarForLocale,
  getTaraMonthTitle,
  getTaraPartsForCalendar,
  getTaraWeekdayLabels,
  isPersianLocale,
  isSameTaraDay,
  parseTaraDate,
  parseTaraTypedInput,
  shiftTaraMonth,
  toLocaleDigits,
  toTaraLocalInput,
} from '@/utils/taraDate'

defineOptions({
  inheritAttrs: false,
})

interface Props {
  modelValue?: string | null
  type?: TaraDateInputType
  label?: string
  disabled?: boolean
  readonly?: boolean
  clearable?: boolean
}

const props = withDefaults(defineProps<Props>(), {
  modelValue: '',
  type: 'datetime-local',
  label: undefined,
  disabled: false,
  readonly: false,
  clearable: false,
})

const emit = defineEmits<{
  'update:modelValue': [value: string]
}>()

const { locale, t } = useI18n()
const open = ref(false)
const text = ref('')
const timeValue = ref('00:00')
const viewYear = ref(0)
const viewMonth = ref(1)

const isFa = computed(() => isPersianLocale(locale.value))
const calendar = computed<TaraCalendar>(() => getTaraCalendarForLocale(locale.value))
const hasTime = computed(() => props.type === 'datetime-local')
const cells = computed(() => getTaraCalendarCells(viewYear.value, viewMonth.value, locale.value))
const weekdays = computed(() => getTaraWeekdayLabels(locale.value))
const monthTitle = computed(() => getTaraMonthTitle(viewYear.value, viewMonth.value, locale.value, calendar.value))
const selectedDate = computed(() => parseTaraDate(props.modelValue))

function pad(value: number) {
  return String(value).padStart(2, '0')
}

function formatTimeValue(date: Date) {
  return `${pad(date.getHours())}:${pad(date.getMinutes())}`
}

function syncFromModel() {
  const value = props.modelValue ?? ''
  text.value = value ? formatTaraLocalValue(value, locale.value, props.type) : ''
  const date = parseTaraDate(value)
  if (props.type === 'datetime-local')
    timeValue.value = date ? formatTimeValue(date) : '00:00'
}

function initializeView() {
  const date = selectedDate.value ?? new Date()
  const parts = getTaraPartsForCalendar(date, calendar.value)
  viewYear.value = parts.year
  viewMonth.value = parts.month
}

function emitValue(value: string) {
  const previous = props.modelValue ?? ''
  if (value !== previous)
    emit('update:modelValue', value)
  text.value = value ? formatTaraLocalValue(value, locale.value, props.type) : ''
  const date = parseTaraDate(value)
  if (hasTime.value && date)
    timeValue.value = formatTimeValue(date)
}

function onTextInput(value: string | null) {
  const raw = String(value ?? '')
  text.value = raw
  if (!raw.trim()) {
    emitValue('')
    return
  }
  const parsed = parseTaraTypedInput(raw, locale.value, props.type)
  if (parsed && parsed.value !== (props.modelValue ?? ''))
    emit('update:modelValue', parsed.value)
}

function commitTyped() {
  const raw = text.value.trim()
  if (!raw) {
    emitValue('')
    return
  }
  const parsed = parseTaraTypedInput(raw, locale.value, props.type)
  if (!parsed) {
    syncFromModel()
    return
  }
  emitValue(parsed.value)
}

function onEnter() {
  const raw = text.value.trim()
  if (raw && !parseTaraTypedInput(raw, locale.value, props.type)) {
    syncFromModel()
  }
  else {
    commitTyped()
  }
  open.value = true
}

function shiftMonth(delta: number) {
  const shifted = shiftTaraMonth(viewYear.value, viewMonth.value, delta)
  viewYear.value = shifted.year
  viewMonth.value = shifted.month
}

function selectDay(cell: { date: Date }) {
  const selected = new Date(cell.date.getFullYear(), cell.date.getMonth(), cell.date.getDate())
  if (hasTime.value) {
    const [hours, minutes] = timeValue.value.split(':').map(Number)
    selected.setHours(Number.isFinite(hours) ? hours : 0, Number.isFinite(minutes) ? minutes : 0, 0, 0)
  }
  emitValue(toTaraLocalInput(selected, props.type))
  open.value = false
}

function selectToday() {
  const now = new Date()
  const selected = new Date(now.getFullYear(), now.getMonth(), now.getDate())
  if (hasTime.value)
    selected.setHours(now.getHours(), now.getMinutes(), 0, 0)
  emitValue(toTaraLocalInput(selected, props.type))
  open.value = false
}

function clearValue() {
  emitValue('')
  open.value = false
}

function onTimeInput(value: string | null) {
  const next = String(value ?? '')
  timeValue.value = next
  if (!next)
    return
  const date = selectedDate.value ?? new Date()
  const selected = new Date(date.getFullYear(), date.getMonth(), date.getDate())
  const [hours, minutes] = next.split(':').map(Number)
  selected.setHours(Number.isFinite(hours) ? hours : 0, Number.isFinite(minutes) ? minutes : 0, 0, 0)
  emitValue(toTaraLocalInput(selected, 'datetime-local'))
}

function isSelected(cell: { date: Date }) {
  return isSameTaraDay(cell.date, selectedDate.value)
}

watch([() => props.modelValue, () => props.type, () => locale.value], () => {
  syncFromModel()
}, { immediate: true })

watch(() => locale.value, () => {
  initializeView()
  open.value = false
})

watch(open, value => {
  if (value)
    initializeView()
})

onMounted(initializeView)
</script>

<template>
  <div class="tara-date-picker">
    <VTextField
      v-bind="$attrs"
      :model-value="text"
      :label="label"
      :clearable="clearable"
      :disabled="disabled"
      :readonly="readonly"
      autocomplete="off"
      append-inner-icon="ri-calendar-2-line"
      @update:model-value="onTextInput"
      @blur="commitTyped"
      @keydown.enter.prevent="onEnter"
      @click:clear="clearValue"
    />

    <VMenu
      v-model="open"
      activator="parent"
      :close-on-content-click="false"
      location="bottom start"
      offset="4"
      :disabled="disabled || readonly"
    >
      <VCard class="tara-date-picker__menu" min-width="296">
        <VCardText class="pa-3">
          <div class="d-flex align-center justify-space-between mb-2">
            <VBtn
              size="small"
              variant="text"
              :aria-label="t('datePicker.previousMonth')"
              @click="shiftMonth(-1)"
            >
              <VIcon :icon="isFa ? 'ri-arrow-right-s-line' : 'ri-arrow-left-s-line'" />
            </VBtn>
            <div class="text-subtitle-2 font-weight-medium" aria-live="polite">
              {{ monthTitle }}
            </div>
            <VBtn
              size="small"
              variant="text"
              :aria-label="t('datePicker.nextMonth')"
              @click="shiftMonth(1)"
            >
              <VIcon :icon="isFa ? 'ri-arrow-left-s-line' : 'ri-arrow-right-s-line'" />
            </VBtn>
          </div>

          <div class="tara-date-picker__grid" role="grid" :aria-label="monthTitle">
            <div
              v-for="weekday in weekdays"
              :key="weekday"
              class="tara-date-picker__weekday"
              role="columnheader"
            >
              {{ weekday }}
            </div>
            <button
              v-for="cell in cells"
              :key="cell.key"
              type="button"
              class="tara-date-picker__day"
              :class="{
                'is-outside': !cell.inCurrentMonth,
                'is-today': cell.isToday,
                'is-selected': isSelected(cell),
              }"
              :aria-label="formatTaraDate(cell.date, locale, { long: true })"
              :aria-pressed="isSelected(cell)"
              @click="selectDay(cell)"
            >
              {{ toLocaleDigits(cell.day, locale) }}
            </button>
          </div>

          <div v-if="hasTime" class="mt-3">
            <VTextField
              :model-value="timeValue"
              type="time"
              :label="t('datePicker.time')"
              density="compact"
              hide-details
              variant="outlined"
              dir="ltr"
              @update:model-value="onTimeInput"
            />
          </div>

          <div class="d-flex justify-space-between align-center mt-3">
            <VBtn size="small" variant="text" @click="selectToday">
              {{ t('datePicker.today') }}
            </VBtn>
            <VBtn size="small" variant="text" @click="clearValue">
              {{ t('datePicker.clear') }}
            </VBtn>
          </div>
        </VCardText>
      </VCard>
    </VMenu>
  </div>
</template>

<style scoped>
.tara-date-picker {
  position: relative;
}

.tara-date-picker__grid {
  display: grid;
  grid-template-columns: repeat(7, minmax(0, 1fr));
  gap: 2px;
}

.tara-date-picker__weekday {
  padding: 4px 0;
  text-align: center;
  font-size: 0.75rem;
  opacity: 0.68;
}

.tara-date-picker__day {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 32px;
  height: 32px;
  margin: auto;
  padding: 0;
  border: 0;
  border-radius: 50%;
  background: transparent;
  color: rgb(var(--v-theme-on-surface));
  font-size: 0.8rem;
  line-height: 1;
  cursor: pointer;
}

.tara-date-picker__day:hover,
.tara-date-picker__day:focus-visible {
  background: rgba(var(--v-theme-primary), 0.14);
  outline: none;
}

.tara-date-picker__day.is-outside {
  opacity: 0.42;
}

.tara-date-picker__day.is-today {
  box-shadow: inset 0 0 0 1px rgb(var(--v-theme-primary));
}

.tara-date-picker__day.is-selected {
  background: rgb(var(--v-theme-primary));
  color: rgb(var(--v-theme-on-primary));
  opacity: 1;
}
</style>
