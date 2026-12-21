<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const auth = useAuthStore()
</script>

<template>
  <VCard>
    <VCardTitle>{{ t('Home') }}</VCardTitle>
    <VCardText>
      <p class="mb-4">
        {{ auth.userName }} —
        <VChip
          size="small"
          color="primary"
          variant="tonal"
        >
          {{ auth.userRole === 'Admin' ? t('role.admin') : t('role.viewer') }}
        </VChip>
      </p>
      <p class="text-body-2 text-medium-emphasis">
        TARA Management Console — مسیریابی، کلاستر و انتشار پیکربندی
      </p>
    </VCardText>
  </VCard>
</template>