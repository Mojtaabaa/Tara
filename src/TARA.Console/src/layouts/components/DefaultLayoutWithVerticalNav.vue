<script lang="ts" setup>
import { useTaraNavItems } from '@/composables/useTaraNavItems'
import { useConfigStore } from '@core/stores/config'
import { themeConfig } from '@themeConfig'

// Components
import Footer from '@/layouts/components/Footer.vue'
import NavbarThemeSwitcher from '@/layouts/components/NavbarThemeSwitcher.vue'
import UserProfile from '@/layouts/components/UserProfile.vue'
import UserGuideLink from '@/components/UserGuideLink.vue'
import TechnicalGuideLink from '@/components/TechnicalGuideLink.vue'
import NavBarI18n from '@core/components/I18n.vue'
import TaraBrandLogo from '@/components/branding/TaraBrandLogo.vue'
import TaraPageHeader from '@/components/TaraPageHeader.vue'

// @layouts plugin
import { VerticalNavLayout } from '@layouts'

const configStore = useConfigStore()
const { verticalNavItems: navItems } = useTaraNavItems()

// ℹ️ Provide animation name for vertical nav collapse icon.
const verticalNavHeaderActionAnimationName = ref<'rotate-180' | 'rotate-back-180' | null>(null)

watch([
  () => configStore.isVerticalNavCollapsed,
  () => configStore.isAppRTL,
], val => {
  if (configStore.isAppRTL)
    verticalNavHeaderActionAnimationName.value = val[0] ? 'rotate-back-180' : 'rotate-180'
  else
    verticalNavHeaderActionAnimationName.value = val[0] ? 'rotate-180' : 'rotate-back-180'
}, { immediate: true })
</script>

<template>
  <VerticalNavLayout :nav-items="navItems">
    <template #vertical-nav-header>
      <RouterLink
        to="/"
        class="app-logo app-title-wrapper d-flex align-center gap-2 text-high-emphasis text-decoration-none w-100"
      >
        <TaraBrandLogo
          variant="horizontal"
          locale="fa"
          class="flex-grow-0"
        />
      </RouterLink>
    </template>
    <!-- 👉 navbar -->
    <template #navbar="{ toggleVerticalOverlayNavActive }">
      <div class="d-flex h-100 align-center">
        <IconBtn
          id="vertical-nav-toggle-btn"
          class="ms-n2"
          @click="toggleVerticalOverlayNavActive(true)"
        >
          <VIcon icon="ri-menu-line" />
        </IconBtn>

        <RouterLink to="/" class="d-flex align-center me-2 text-high-emphasis">
          <TaraBrandLogo variant="horizontal" locale="fa" class="d-none d-sm-flex" />
        </RouterLink>

        <NavbarThemeSwitcher />

        <UserGuideLink class="ms-2" />
        <TechnicalGuideLink class="ms-1" />

        <VSpacer />

        <NavBarI18n
          v-if="themeConfig.app.i18n.enable && themeConfig.app.i18n.langConfig?.length"
          :languages="themeConfig.app.i18n.langConfig"
        />
        <UserProfile />
      </div>
    </template>

    <!-- 👉 Pages -->
    <slot />

    <!-- 👉 Footer -->
    <template #footer>
      <Footer />
    </template>

    <!-- 👉 Customizer -->
    <!-- <TheCustomizer /> -->
  </VerticalNavLayout>
</template>

<style lang="scss">
@keyframes rotate-180 {
  from { transform: rotate(0deg); }
  to { transform: rotate(180deg); }
}

@keyframes rotate-back-180 {
  from { transform: rotate(180deg); }
  to { transform: rotate(0deg); }
}

.layout-vertical-nav {
  .nav-header {
    .header-action {
      animation-duration: 0.35s;
      animation-fill-mode: forwards;
      animation-name: v-bind(verticalNavHeaderActionAnimationName);
      transform: rotate(0deg);
    }
  }
}
</style>
