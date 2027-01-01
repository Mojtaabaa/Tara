import { storeToRefs } from 'pinia'
import { useTheme } from 'vuetify'
import { cookieRef, useLayoutConfigStore } from '@layouts/stores/config'
import { themeConfig } from '@themeConfig'

export type ResolvedTheme = 'light' | 'dark'

/** Resolve the persisted theme preference (`system`, `light`, `dark`) to an actual theme. */
export function resolveAppTheme(theme: string, preferredColorScheme: string): ResolvedTheme {
  if (theme === 'system')
    return preferredColorScheme === 'dark' ? 'dark' : 'light'
  return theme === 'dark' ? 'dark' : 'light'
}

/** Keep document-level theme signals in sync so native controls, scrollbars and initial paint match Vuetify. */
export function syncDocumentTheme(theme: ResolvedTheme) {
  if (typeof document === 'undefined')
    return
  document.documentElement.dataset.theme = theme
  document.documentElement.style.colorScheme = theme
  const meta = document.querySelector('meta[name="theme-color"]')
  if (meta)
    meta.setAttribute('content', theme === 'dark' ? '#0B1B2B' : '#F1F5F9')
}

// SECTION Store
export const useConfigStore = defineStore('config', () => {
  // Theme
  const userPreferredColorScheme = usePreferredColorScheme()
  const cookieColorScheme = cookieRef<'light' | 'dark'>('color-scheme', 'light')

  watch(
    userPreferredColorScheme,
    val => {
      if (val !== 'no-preference')
        cookieColorScheme.value = val
    },
    { immediate: true },
  )

  const theme = cookieRef('theme', themeConfig.app.theme)

  // isVerticalNavSemiDark
  const isVerticalNavSemiDark = cookieRef('isVerticalNavSemiDark', themeConfig.verticalNav.isVerticalNavSemiDark)

  // isVerticalNavSemiDark
  const skin = cookieRef('skin', themeConfig.app.skin)

  // We need to use `storeToRefs` to forward the state
  const {
    isLessThanOverlayNavBreakpoint,
    appContentWidth,
    navbarType,
    isNavbarBlurEnabled,
    appContentLayoutNav,
    isVerticalNavCollapsed,
    footerType,
    isAppRTL,
  } = storeToRefs(useLayoutConfigStore())

  return {
    theme,
    isVerticalNavSemiDark,
    skin,

    // @layouts exports
    isLessThanOverlayNavBreakpoint,
    appContentWidth,
    navbarType,
    isNavbarBlurEnabled,
    appContentLayoutNav,
    isVerticalNavCollapsed,
    footerType,
    isAppRTL,
  }
})
// !SECTION

// SECTION Init
export const initConfigStore = () => {
  const userPreferredColorScheme = usePreferredColorScheme()
  const vuetifyTheme = useTheme()
  const configStore = useConfigStore()

  watch(
    [() => configStore.theme, userPreferredColorScheme],
    () => {
      const resolvedTheme = resolveAppTheme(
        configStore.theme,
        userPreferredColorScheme.value === 'dark' ? 'dark' : 'light',
      )
      if (vuetifyTheme.global.name.value !== resolvedTheme)
        vuetifyTheme.change(resolvedTheme)
      syncDocumentTheme(resolvedTheme)
    },
    { immediate: true },
  )
}
// !SECTION
