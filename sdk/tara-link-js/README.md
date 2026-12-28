# tara-link-js

Lightweight TypeScript SDK for TARA Link Management API. **Server-side only**: never bundle `apiKeyProvider` secrets into browser code; use a BFF to call TARA Link with API consumer credentials.

```ts
const client = new TaraLinkClient({
  baseUrl: 'https://tara.example',
  apiKeyProvider: async () => process.env.TARA_LINK_API_KEY!,
})
const page = await client.getLinks(environmentId)
const conversion = await client.recordConversion(environmentId, request, idempotencyKey)
```

Local build only (not published to any registry): `tsc -p tsconfig.json` then `node --test test/client.test.mjs`.
