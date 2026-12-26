<script setup lang="ts">
/** Legacy Vuexy demo route — redirect to dashboard. */
definePage({
  meta: {
    layout: 'blank',
    public: true,
  },
})

const router = useRouter()

onMounted(() => {
  void router.replace({ name: 'index' })
})
</script>

<template>
  <div class="d-flex align-center justify-center pa-8 text-medium-emphasis">
    …
  </div>
</template>