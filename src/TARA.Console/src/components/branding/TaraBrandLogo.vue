<script setup lang="ts">
import { useLayoutConfigStore } from '@layouts/stores/config'
import { useTheme } from 'vuetify'
import { themeConfig } from '@themeConfig'
import { useI18n } from 'vue-i18n'

const props = withDefaults(defineProps<{
  variant?: 'horizontal' | 'symbol' | 'vertical'
  locale?: string
}>(), {
  variant: 'horizontal',
})

const layoutStore = useLayoutConfigStore()
const vuetifyTheme = useTheme()
const { locale: i18nLocale } = useI18n({ useScope: 'global' })

const resolvedLocale = computed(() => {
  const raw = props.locale ?? i18nLocale.value ?? themeConfig.app.i18n.defaultLocale ?? 'fa'
  return raw.startsWith('fa') ? 'fa' : 'en'
})

const isDark = computed(() => vuetifyTheme.global.current.value.dark)

const useCollapsedSymbol = computed(() =>
  props.variant === 'horizontal'
  && layoutStore.isVerticalNavCollapsed,
)

const src = computed(() => {
  const theme = isDark.value ? 'dark' : 'light'
  const lang = resolvedLocale.value

  if (props.variant === 'symbol' || useCollapsedSymbol.value)
    return `/branding/icons/tara-symbol-${theme}.svg`

  if (props.variant === 'vertical')
    return `/branding/logos/${lang}/tara-${lang}-vertical-${theme}.svg`

  return `/branding/logos/${lang}/tara-${lang}-horizontal-${theme}.svg`
})

const alt = computed(() => (resolvedLocale.value === 'fa' ? 'تارا' : 'TARA'))
</script>

<template>
  <img
    :src="src"
    :alt="alt"
    class="tara-brand-logo"
    :class="{
      'tara-brand-logo--symbol': props.variant === 'symbol' || useCollapsedSymbol,
      'tara-brand-logo--vertical': props.variant === 'vertical',
    }"
  >
</template>

<style scoped>
.tara-brand-logo {
  display: block;
  height: 36px;
  width: auto;
  max-width: min(220px, 100%);
  object-fit: contain;
}

.tara-brand-logo--symbol {
  height: 28px;
  max-width: 40px;
}

.tara-brand-logo--vertical {
  height: 120px;
  max-width: 200px;
}
</style>