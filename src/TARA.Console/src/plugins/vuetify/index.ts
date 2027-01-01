import { deepMerge } from '@antfu/utils'
import type { App } from 'vue'
import { createVuetify } from 'vuetify'
import { en as vuetifyEn, fa as vuetifyFa } from 'vuetify/locale'
import { VBtn } from 'vuetify/components/VBtn'
import { VVideo } from 'vuetify/labs/VVideo'
import defaults from './defaults'
import { icons } from './icons'
import { themes } from './theme'
import { themeConfig } from '@themeConfig'
import TaraPagination from '@/components/tara/TaraPagination.vue'

// Styles
import { cookieRef } from '@/@layouts/stores/config'
import '@core/scss/template/libs/vuetify/index.scss'
import 'vuetify/styles'

export default function (app: App) {
  // Only override theme primary colors when the user explicitly customized them.
  // Using a static default here would overwrite the distinct accessible light/dark palettes in theme.ts.
  const lightPrimary = cookieRef<string | null>('lightThemePrimaryColor', null).value
  const lightPrimaryDarken = cookieRef<string | null>('lightThemePrimaryDarkenColor', null).value
  const darkPrimary = cookieRef<string | null>('darkThemePrimaryColor', null).value
  const darkPrimaryDarken = cookieRef<string | null>('darkThemePrimaryDarkenColor', null).value

  const lightOverrides: { colors?: Record<string, string> } = {}
  if (lightPrimary || lightPrimaryDarken) {
    lightOverrides.colors = {}
    if (lightPrimary)
      lightOverrides.colors.primary = lightPrimary
    if (lightPrimaryDarken)
      lightOverrides.colors['primary-darken-1'] = lightPrimaryDarken
  }

  const darkOverrides: { colors?: Record<string, string> } = {}
  if (darkPrimary || darkPrimaryDarken) {
    darkOverrides.colors = {}
    if (darkPrimary)
      darkOverrides.colors.primary = darkPrimary
    if (darkPrimaryDarken)
      darkOverrides.colors['primary-darken-1'] = darkPrimaryDarken
  }

  const optionTheme = deepMerge({
    defaultTheme: resolveVuetifyTheme(themeConfig.app.theme),
    themes,
  }, {
    themes: {
      light: lightOverrides,
      dark: darkOverrides,
    },
  })

  const vuetify = createVuetify({
    aliases: {
      IconBtn: VBtn,
      VPagination: TaraPagination,
    },
    components: {
      VVideo,
    },
    defaults,
    icons,
    theme: optionTheme,
    locale: {
      locale: 'fa',
      fallback: 'en',
      messages: { fa: vuetifyFa, en: vuetifyEn },
    },
  })

  app.use(vuetify)
}
