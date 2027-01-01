<script setup lang="ts">
import { useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, canView, enterprise, envBase, init, handleError } = useLinkL4Base()
const info = ref<any>(null)

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => { if (enterprise.value) info.value = await $api(`${envBase.value}/link-enterprise/info`) })
  }
  catch (e) { handleError(e) }
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.docs.title')" :subtitle="t('links.l4.docs.subtitle')" :loading="loading">
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !enterprise" type="info" variant="tonal" class="mb-3" data-testid="l4-docs-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canView" type="warning" variant="tonal" class="mb-3">{{ t('links.l4.common.forbidden') }}</VAlert>

    <template v-if="canView && enterprise">
      <VAlert type="info" variant="tonal" class="mb-3">{{ t('links.l4.docs.securityNote') }}</VAlert>
      <VRow>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l4.docs.quickStart')">
            <pre class="text-caption" dir="ltr" style="white-space: pre-wrap">curl -X POST {base}/api/v1/environments/{env}/links \
  -H "X-Tara-Api-Key: $TARA_LINK_API_KEY" \
  -H "Idempotency-Key: create-slug-1" \
  -H "Content-Type: application/json" \
  -d '{"title":"Campaign","domainId":"...","slug":"spring","destinationUrl":"https://dest.example.test"}'</pre>
            <div class="text-caption mt-2">{{ t('links.l4.docs.versioning') }}</div>
          </TaraPageCard>
        </VCol>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l4.docs.auth')">
            <ul class="text-body-2">
              <li>{{ t('links.l4.docs.authApiKey') }}</li>
              <li>{{ t('links.l4.docs.authJwt') }}</li>
              <li>{{ t('links.l4.docs.authScopes') }}</li>
              <li>{{ t('links.l4.docs.authRotation') }}</li>
            </ul>
          </TaraPageCard>
        </VCol>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l4.docs.webhookVerify')">
            <pre class="text-caption" dir="ltr" style="white-space: pre-wrap">headers: X-Tara-Timestamp, X-Tara-Event-Id, X-Tara-Signature
canonical = timestamp + "." + eventId + "." + rawBody
expected = "sha256=" + hex(HMAC_SHA256(webhookSecret, canonical))
reject if |now - timestamp| > 300s or eventId already processed
verify with constant-time comparison</pre>
            <div v-if="info" class="text-caption mt-2">{{ t('links.l4.docs.headers') }}: {{ info.webhookHeaders.join(', ') }}</div>
          </TaraPageCard>
        </VCol>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l4.docs.sdk')">
            <div class="text-body-2">{{ t('links.l4.docs.sdkText') }}</div>
            <pre class="text-caption mt-2" dir="ltr" style="white-space: pre-wrap">services.AddTaraLinkClient(o => {
  o.BaseAddress = new Uri("https://tara.example");
  o.ApiKeyProvider = _ => ValueTask.FromResult(secret);
});
var dto = await client.CreateLinkAsync(envId, request, idempotencyKey);</pre>
            <div class="text-caption mt-2">{{ t('links.l4.docs.idempotency') }}</div>
          </TaraPageCard>
        </VCol>
        <VCol cols="12">
          <TaraPageCard :title="t('links.l4.docs.eventCatalog')">
            <div class="d-flex flex-wrap ga-2" data-testid="l4-docs-events">
              <VChip v-for="ev in info?.eventTypes ?? []" :key="ev" size="small" variant="tonal" dir="ltr">{{ ev }}</VChip>
            </div>
            <div class="text-caption mt-2">{{ t('links.l4.docs.rateLimit') }}</div>
          </TaraPageCard>
        </VCol>
      </VRow>
    </template>
  </TaraPageCard>
</template>
