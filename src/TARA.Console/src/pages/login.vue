<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import type { LoginResponse } from '@/types/tara-api'
import TaraSiteTopBar from '@/components/TaraSiteTopBar.vue'
import TaraBrandLogo from '@/components/branding/TaraBrandLogo.vue'
import UserGuideLink from '@/components/UserGuideLink.vue'
import {
  USER_GUIDE_SCENARIO_CUSTOMER_URL,
  USER_GUIDE_VIEWER_URL,
} from '@/constants/userGuide'
import { useTaraInboxStore } from '@/stores/inbox'
import TechnicalGuideLink from '@/components/TechnicalGuideLink.vue'
import { useTheme } from 'vuetify'
import { useTaraFieldRules } from '@/composables/useTaraFieldRules'
import type { VForm } from 'vuetify/components/VForm'

definePage({
  meta: {
    layout: 'blank',
    public: true,
  },
})

const { t } = useI18n()
const { required, maxLength, validateForm, TARA_LIMITS } = useTaraFieldRules()
const loginFormRef = ref<VForm | null>(null)
const loginFieldRules = [required, maxLength(256)]
const router = useRouter()
const route = useRoute()
const auth = useAuthStore()
const inbox = useTaraInboxStore()
const theme = useTheme()

const form = ref({
  email: '',
  password: '',
  remember: false,
})

const isPasswordVisible = ref(false)
const loading = ref(false)
const loginError = ref<string | null>(null)
const oidcStatus = ref<{ enabled: boolean, providerLabel: string } | null>(null)

onMounted(async () => {
  try {
    oidcStatus.value = await $api<{ enabled: boolean, providerLabel: string }>('/auth/oidc/status')
  }
  catch {
    oidcStatus.value = null
  }
})

function startOidcLogin() {
  const returnUrl = `${window.location.origin}/login/oidc-callback`
  const base = import.meta.env.VITE_API_BASE_URL || '/api/v1'
  window.location.href = `${base}/auth/oidc/login?returnUrl=${encodeURIComponent(returnUrl)}`
}

const isDark = computed(() => theme.global.current.value.dark)

const illustrationSrc = computed(() =>
  isDark.value ? '/branding/login/illustration-dark.webp' : '/branding/login/illustration-light.webp',
)
const maskSrc = computed(() =>
  isDark.value ? '/branding/login/mask-dark.webp' : '/branding/login/mask-light.webp',
)

function resolveApiStatus(error: unknown): number | undefined {
  const candidate = error as { statusCode?: number; status?: number; response?: { status?: number } }
  return candidate?.statusCode ?? candidate?.status ?? candidate?.response?.status
}

function loginErrorMessage(error: unknown): string {
  const status = resolveApiStatus(error)
  if (status === 400 || status === 401)
    return t('login.errorInvalid')
  if (status === 429)
    return t('login.errorRateLimited')
  if (status && status >= 500)
    return t('login.errorServer')
  if (!status)
    return t('login.errorNetwork')
  return t('login.error')
}

async function onSubmit() {
  if (!(await validateForm(loginFormRef.value)))
    return
  loading.value = true
  loginError.value = null
  try {
    const response = await $api<LoginResponse>('/auth/login', {
      method: 'POST',
      body: {
        username: form.value.email.trim(),
        password: form.value.password,
      },
    })
    auth.setSession(response.accessToken, response.role, response.displayName, form.value.remember)
    inbox.hydrate()
    inbox.maybeEnqueueWelcome(t, response.displayName, response.role)
    const redirect = typeof route.query.redirect === 'string' && route.query.redirect.startsWith('/')
      ? route.query.redirect
      : '/'
    await router.push(redirect)
  }
  catch (error) {
    loginError.value = loginErrorMessage(error)
  }
  finally {
    loading.value = false
  }
}
</script>

<template>
  <div class="login-shell">
    <TaraSiteTopBar show-health />

    <div class="auth-logo-wrap">
      <div class="app-logo auth-logo">
        <TaraBrandLogo variant="vertical" />
      </div>
    </div>

    <VRow no-gutters class="auth-wrapper flex-grow-1">
      <VCol
        md="8"
        class="d-none d-md-flex align-center justify-center position-relative login-art-col"
      >
        <div
          class="login-art-bg"
          :style="{ backgroundImage: `url(${illustrationSrc})` }"
        />
        <img
          :src="illustrationSrc"
          class="auth-illustration w-100"
          alt=""
          loading="eager"
        >
        <img
          :src="maskSrc"
          class="d-none d-md-flex auth-footer-mask"
          alt=""
          loading="lazy"
        >
      </VCol>
      <VCol
        cols="12"
        md="4"
        class="auth-card-v2 d-flex align-center justify-center"
        style="background-color: rgb(var(--v-theme-surface));"
      >
        <VCard flat :max-width="500" class="mt-12 mt-sm-0 pa-5 pa-lg-7">
          <VCardText>
            <h4 class="text-h4 mb-1">
              {{ t('login.title') }}
            </h4>
            <p class="mb-0">
              {{ t('login.subtitle') }}
            </p>
          </VCardText>
          <VCardText>
            <VForm
              ref="loginFormRef"
              @submit.prevent="onSubmit"
            >
              <VRow>
                <VCol v-if="loginError" cols="12">
                  <VAlert
                    type="error"
                    variant="tonal"
                    density="compact"
                    role="alert"
                    aria-live="assertive"
                  >
                    {{ loginError }}
                  </VAlert>
                </VCol>
                <VCol cols="12">
                  <VTextField
                    v-model="form.email"
                    autofocus
                    type="text"
                    name="username"
                    autocomplete="username"
                    autocapitalize="none"
                    spellcheck="false"
                    placeholder="admin@tara.local"
                    hide-details="auto"
                    :rules="loginFieldRules"
                    :maxlength="256"
                  >
                    <template #label>
                      <TaraFieldLabel
                        :label="t('login.email')"
                        hint-key="login.fieldHints.email"
                      />
                    </template>
                  </VTextField>
                </VCol>
                <VCol cols="12">
                  <VTextField
                    v-model="form.password"
                    name="password"
                    placeholder="••••••••••••"
                    :type="isPasswordVisible ? 'text' : 'password'"
                    autocomplete="current-password"
                    hide-details="auto"
                    :rules="loginFieldRules"
                    :maxlength="256"
                  >
                    <template #label>
                      <TaraFieldLabel
                        :label="t('login.password')"
                        hint-key="login.fieldHints.password"
                      />
                    </template>
                    <template #append-inner>
                      <IconBtn
                        size="small"
                        class="me-n2"
                        :aria-label="isPasswordVisible ? t('login.hidePassword') : t('login.showPassword')"
                        :title="isPasswordVisible ? t('login.hidePassword') : t('login.showPassword')"
                        :aria-pressed="isPasswordVisible"
                        @mousedown.prevent
                        @click="isPasswordVisible = !isPasswordVisible"
                      >
                        <VIcon :icon="isPasswordVisible ? 'ri-eye-off-line' : 'ri-eye-line'" />
                      </IconBtn>
                    </template>
                  </VTextField>
                  <VCheckbox
                    v-model="form.remember"
                    class="mt-2"
                  >
                    <template #label>
                      <TaraFieldLabel
                        :label="t('login.remember')"
                        hint-key="login.fieldHints.remember"
                      />
                    </template>
                  </VCheckbox>
                  <VBtn
                    block
                    type="submit"
                    class="mt-4"
                    :loading="loading"
                    :aria-busy="loading"
                  >
                    {{ loading ? t('login.submitting') : t('login.submit') }}
                  </VBtn>
                  <template v-if="oidcStatus?.enabled">
                    <div class="d-flex align-center gap-3 my-4">
                      <VDivider />
                      <span class="text-caption text-medium-emphasis">{{ t('login.or') }}</span>
                      <VDivider />
                    </div>
                    <VBtn
                      block
                      variant="outlined"
                      color="primary"
                      @click="startOidcLogin"
                    >
                      {{ t('login.oidcButton', { provider: oidcStatus.providerLabel }) }}
                    </VBtn>
                  </template>
                  <div class="d-flex flex-column align-center gap-2 mt-4">
                    <UserGuideLink variant="tonal" size="default" />
                    <VBtn
                      variant="tonal"
                      size="default"
                      color="primary"
                      :href="USER_GUIDE_SCENARIO_CUSTOMER_URL"
                      target="_blank"
                      rel="noopener"
                    >
                      <VIcon
                        icon="ri-map-pin-line"
                        start
                      />
                      {{ t('dashboard.scenarioGuide') }}
                    </VBtn>
                    <VBtn
                      variant="outlined"
                      size="default"
                      :href="USER_GUIDE_VIEWER_URL"
                      target="_blank"
                      rel="noopener"
                    >
                      <VIcon
                        icon="ri-eye-line"
                        start
                      />
                      {{ t('dashboard.viewerGuide') }}
                    </VBtn>
                    <TechnicalGuideLink variant="outlined" size="default" />
                  </div>
                </VCol>
              </VRow>
            </VForm>
          </VCardText>
        </VCard>
      </VCol>
    </VRow>
  </div>
</template>

<style lang="scss">
@use "@core/scss/template/pages/page-auth";

.login-shell {
  min-height: 100dvh;
  display: flex;
  flex-direction: column;
}

.auth-logo-wrap .auth-logo {
  position: absolute;
  z-index: 2;
  inset-block-start: 4.5rem;
  inset-inline-start: 1.5rem;
}

.login-art-col {
  min-height: 420px;
}

.login-art-bg {
  position: absolute;
  inset: 10%;
  background-size: contain;
  background-position: center;
  background-repeat: no-repeat;
  opacity: 0.35;
  pointer-events: none;
}
</style>