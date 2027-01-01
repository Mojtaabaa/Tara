<script setup lang="ts">
import type { I18nLanguage } from '@layouts/types'

interface Props {
  languages: I18nLanguage[]
  location?: any
}

const props = withDefaults(defineProps<Props>(), {
  location: 'bottom end',
})

const { locale, t } = useI18n({ useScope: 'global' })
</script>

<template>
  <IconBtn :aria-label="t('language.select')" :title="t('language.select')">
    <VIcon icon="ri-translate-2" />

    <VMenu
      activator="parent"
      :location="props.location"
      offset="15px"
      width="170"
    >
      <VList
        :selected="[locale]"
        color="primary"
        mandatory
        :aria-label="t('language.select')"
      >
        <VListItem
          v-for="lang in props.languages"
          :key="lang.i18nLang"
          class="px-4"
          :value="lang.i18nLang"
          role="menuitemradio"
          :aria-checked="locale === lang.i18nLang"
          :append-icon="locale === lang.i18nLang ? 'ri-check-line' : undefined"
          @click="locale = lang.i18nLang"
        >
          <VListItemTitle>
            {{ lang.label }}
          </VListItemTitle>
        </VListItem>
      </VList>
    </VMenu>
  </IconBtn>
</template>
