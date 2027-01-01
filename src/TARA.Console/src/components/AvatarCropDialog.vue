<script setup lang="ts">
import Cropper from 'cropperjs'
import 'cropperjs/dist/cropper.css'

const props = defineProps<{
  modelValue: boolean
  src: string
}>()

const emit = defineEmits<{
  'update:modelValue': [value: boolean]
  cropped: [blob: Blob]
}>()

const { t } = useI18n()
const imgRef = ref<HTMLImageElement | null>(null)
let cropper: Cropper | null = null

function destroy() {
  cropper?.destroy()
  cropper = null
}

watch(() => props.modelValue, async open => {
  if (!open) {
    destroy()
    return
  }
  await nextTick()
  if (!imgRef.value)
    return
  destroy()
  cropper = new Cropper(imgRef.value, {
    aspectRatio: 1,
    viewMode: 1,
    dragMode: 'move',
    autoCropArea: 1,
    responsive: true,
  })
})

function close() {
  emit('update:modelValue', false)
}

function apply() {
  if (!cropper)
    return
  const canvas = cropper.getCroppedCanvas({ width: 512, height: 512, imageSmoothingQuality: 'high' })
  canvas.toBlob(blob => {
    if (blob)
      emit('cropped', blob)
    close()
  }, 'image/jpeg', 0.92)
}

onBeforeUnmount(destroy)
</script>

<template>
  <TaraDialog
    :model-value="modelValue"
    :max-width="560"
    @update:model-value="emit('update:modelValue', $event)"
  >
    <VCard :title="t('profile.cropTitle')">
      <VCardText>
        <div class="crop-host">
          <img ref="imgRef" :src="src" alt="">
        </div>
        <p class="text-caption text-medium-emphasis mt-2">
          {{ t('profile.cropHint') }}
        </p>
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel @click="close">
          {{ t('clusters.cancel') }}
        </TaraBtnCancel>
        <TaraBtnSave @click="apply">
          {{ t('profile.cropApply') }}
        </TaraBtnSave>
      </TaraDialogActions>
    </VCard>
  </TaraDialog>
</template>

<style scoped>
.crop-host {
  max-height: 400px;
  overflow: hidden;
  background: var(--tara-color-image-crop-backdrop);
}
.crop-host img {
  display: block;
  max-width: 100%;
}
</style>