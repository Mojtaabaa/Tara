<script setup lang="ts">
import AvatarCropDialog from '@/components/AvatarCropDialog.vue'
import { useAuthStore } from '@/stores/auth'
import { parseApiError } from '@/utils/parseApiError'
import avatarFallback from '@images/avatars/avatar-1.png'
import { useTaraFieldRules } from '@/composables/useTaraFieldRules'
import type { VForm } from 'vuetify/components/VForm'

const { t } = useI18n()
const { required, maxLength, validateForm, TARA_LIMITS } = useTaraFieldRules()
const profileFormRef = ref<VForm | null>(null)
const displayNameRules = [required, maxLength(TARA_LIMITS.displayName)]
const auth = useAuthStore()

const displayName = ref('')
const loading = ref(false)
const saving = ref(false)
const message = ref<string | null>(null)
const error = ref<string | null>(null)
const avatarUrl = ref<string | null>(null)
const cropOpen = ref(false)
const cropSrc = ref('')

async function load() {
  loading.value = true
  error.value = null
  try {
    const profile = await $api<{ username: string; displayName: string; avatarUrl: string | null }>('/account/profile')
    displayName.value = profile.displayName || profile.username
    avatarUrl.value = profile.avatarUrl
  }
  catch (e: unknown) {
    error.value = parseApiError(e)
  }
  finally {
    loading.value = false
  }
}

async function save() {
  if (!(await validateForm(profileFormRef.value)))
    return
  saving.value = true
  message.value = null
  error.value = null
  try {
    const profile = await $api<{ displayName: string }>('/account/profile', {
      method: 'PUT',
      body: { displayName: displayName.value },
    })
    auth.userName = profile.displayName
    message.value = t('profile.saved')
  }
  catch (e: unknown) {
    error.value = parseApiError(e)
  }
  finally {
    saving.value = false
  }
}

function onAvatarSelected(event: Event) {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (!file)
    return
  cropSrc.value = URL.createObjectURL(file)
  cropOpen.value = true
}

async function uploadCropped(blob: Blob) {
  const form = new FormData()
  form.append('file', blob, 'avatar.jpg')
  saving.value = true
  error.value = null
  try {
    const profile = await $api<{ displayName: string; avatarUrl: string | null }>('/account/avatar', {
      method: 'POST',
      body: form,
    })
    avatarUrl.value = profile.avatarUrl ? `${profile.avatarUrl}&t=${Date.now()}` : null
    message.value = t('profile.avatarSaved')
  }
  catch (e: unknown) {
    error.value = parseApiError(e)
  }
  finally {
    saving.value = false
    URL.revokeObjectURL(cropSrc.value)
  }
}

const resolvedAvatar = computed(() => avatarUrl.value || avatarFallback)

onMounted(load)
</script>

<template>
  <TaraPageCard :title="t('profile.title')" :subtitle="t('profile.hint')" :loading="loading">
      <VAlert v-if="error" type="error" class="mb-4" closable @click:close="error = null">
        {{ error }}
      </VAlert>
      <VAlert v-if="message" type="success" class="mb-4" closable @click:close="message = null">
        {{ message }}
      </VAlert>
      <VRow v-if="!loading">
        <VCol cols="12" md="4" class="text-center">
          <VAvatar size="120">
            <VImg :src="resolvedAvatar" />
          </VAvatar>
          <div class="mt-4">
            <VBtn variant="tonal" tag="label" :disabled="saving">
              {{ t('profile.changeAvatar') }}
              <input type="file" accept="image/*" class="d-none" @change="onAvatarSelected">
            </VBtn>
          </div>
        </VCol>
        <VCol cols="12" md="8">
          <VForm
            ref="profileFormRef"
            @submit.prevent="save"
          >
            <VTextField
              v-model="displayName"
              class="mb-4"
              hide-details="auto"
              :rules="displayNameRules"
              :maxlength="TARA_LIMITS.displayName"
            >
            <template #label>
              <TaraFieldLabel
                :label="t('profile.displayName')"
                hint-key="profile.fieldHints.displayName"
              />
            </template>
          </VTextField>
            <VBtn color="primary" :loading="saving" @click="save">
              {{ t('profile.save') }}
            </VBtn>
          </VForm>
        </VCol>
      </VRow>
  </TaraPageCard>

  <AvatarCropDialog v-model="cropOpen" :src="cropSrc" @cropped="uploadCropped" />
</template>