<script setup lang="ts">
import { PerfectScrollbar } from 'vue3-perfect-scrollbar'
import { useAuthStore } from '@/stores/auth'
import avatarFallback from '@images/avatars/avatar-1.png'

const auth = useAuthStore()
const { t } = useI18n()

const avatarUrl = ref<string | null>(null)

async function loadAvatar() {
  try {
    const profile = await $api<{ avatarUrl: string | null; displayName: string }>('/account/profile')
    avatarUrl.value = profile.avatarUrl
    if (profile.displayName)
      auth.userName = profile.displayName
  }
  catch {
    avatarUrl.value = null
  }
}

const resolvedAvatar = computed(() => avatarUrl.value || avatarFallback)

const roleCaption = computed(() => {
  if (auth.isAdmin)
    return t('role.admin')
  if (auth.isTenantOperator)
    return t('role.tenantOperator')
  return t('role.viewer')
})

function logout() {
  auth.clearSession()
}

onMounted(loadAvatar)
</script>

<template>
  <VBadge
    dot
    bordered
    location="bottom right"
    offset-x="2"
    offset-y="2"
    color="success"
    class="user-profile-badge"
  >
    <IconBtn
      :aria-label="t('profile.menuAria')"
      :title="t('profile.menuAria')"
      class="user-profile-trigger"
    >
      <VAvatar size="38">
        <VImg :src="resolvedAvatar" :alt="t('profile.avatarAlt')" />
      </VAvatar>

      <VMenu
        activator="parent"
        width="240"
        location="bottom end"
        offset="15px"
      >
        <VList>
          <VListItem class="px-4">
            <div class="d-flex gap-x-2 align-center">
              <VAvatar>
                <VImg :src="resolvedAvatar" :alt="t('profile.avatarAlt')" />
              </VAvatar>

              <div>
                <div class="text-body-2 font-weight-medium text-high-emphasis">
                  {{ auth.userName || '—' }}
                </div>
                <div class="text-caption text-medium-emphasis">
                  {{ roleCaption }}
                </div>
              </div>
            </div>
          </VListItem>

          <VDivider class="my-1" />

          <PerfectScrollbar :options="{ wheelPropagation: false }">
            <VListItem
              class="px-4"
              :to="{ name: 'profile' }"
            >
              <template #prepend>
                <VIcon icon="ri-user-line" size="22" />
              </template>
              <VListItemTitle>{{ t('profile.menu') }}</VListItemTitle>
            </VListItem>

            <VListItem
              v-if="auth.isAdmin"
              class="px-4"
              :to="{ name: 'settings' }"
            >
              <template #prepend>
                <VIcon icon="ri-settings-4-line" size="22" />
              </template>
              <VListItemTitle>{{ t('settings.menu') }}</VListItemTitle>
            </VListItem>

            <VListItem class="px-4">
              <VBtn
                block
                color="error"
                variant="tonal"
                size="small"
                append-icon="ri-logout-box-r-line"
                :to="{ name: 'login' }"
                @click="logout"
              >
                {{ t('auth.logout') }}
              </VBtn>
            </VListItem>
          </PerfectScrollbar>
        </VList>
      </VMenu>
    </IconBtn>
  </VBadge>
</template>

<style lang="scss">
.user-profile-badge {
  &.v-badge--bordered.v-badge--dot .v-badge__badge::after {
    color: rgb(var(--v-theme-background));
  }

  .user-profile-trigger {
    block-size: 42px;
    inline-size: 42px;
    min-inline-size: 42px;
  }
}
</style>
