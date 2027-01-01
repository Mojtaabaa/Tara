import type { ValidationRule } from 'vuetify'

/** Align with Control Plane (ClusterValidation, RouteValidation, etc.). */
export const TARA_LIMITS = {
  resourceId: 64,
  matchPath: 512,
  pathRemovePrefix: 512,
  destinationAddress: 2048,
  displayName: 128,
  environmentName: 128,
  nodeName: 64,
  maintenanceReason: 256,
  searchQuery: 256,
  webhookUrl: 2048,
  webhookSecret: 256,
  jwtId: 256,
  tenantKey: 64,
  thumbprintHex: 40,
  routeOrderMin: 0,
  routeOrderMax: 10000,
  weightMin: 1,
  weightMax: 100,
  maintenanceHoursMin: 1,
  maintenanceHoursMax: 48,
  slaPercentMin: 0,
  slaPercentMax: 100,
} as const

export const RESOURCE_ID_PATTERN = /^[A-Za-z0-9._-]{1,64}$/
const THUMBPRINT_PATTERN = /^[A-Fa-f0-9]{40}$/

export function useTaraFieldRules() {
  const { t } = useI18n()

  const required: ValidationRule = (value: unknown) => {
    if (value === null || value === undefined)
      return t('validation.required')
    if (typeof value === 'string' && !value.trim())
      return t('validation.required')
    return true
  }

  const maxLength = (max: number): ValidationRule => (value: unknown) => {
    if (value === null || value === undefined || value === '')
      return true
    return String(value).length <= max || t('validation.maxLength', { max })
  }

  const resourceId: ValidationRule[] = [
    required,
    v => RESOURCE_ID_PATTERN.test(String(v ?? '').trim()) || t('validation.resourceId'),
  ]

  const resourceIdOptional: ValidationRule[] = [
    v => {
      const s = String(v ?? '').trim()
      if (!s)
        return true
      return RESOURCE_ID_PATTERN.test(s) || t('validation.resourceId')
    },
    maxLength(TARA_LIMITS.resourceId),
  ]

  const absoluteHttpUrl: ValidationRule[] = [
    required,
    maxLength(TARA_LIMITS.destinationAddress),
    (value: unknown) => {
      const raw = String(value ?? '').trim()
      if (!raw)
        return t('validation.required')
      let uri: URL
      try {
        uri = new URL(raw)
      }
      catch {
        return t('validation.urlAbsolute')
      }
      if (uri.protocol !== 'http:' && uri.protocol !== 'https:')
        return t('validation.urlScheme')
      if (uri.username || uri.password)
        return t('validation.urlNoUserinfo')
      if (uri.search || uri.hash)
        return t('validation.urlNoQuery')
      if (uri.port && (Number(uri.port) < 1 || Number(uri.port) > 65535))
        return t('validation.urlPort')
      return true
    },
  ]

  const destinationWeight: ValidationRule[] = [
    required,
    (value: unknown) => {
      const n = Number(value)
      if (!Number.isFinite(n))
        return t('validation.integer')
      if (n < TARA_LIMITS.weightMin || n > TARA_LIMITS.weightMax)
        return t('validation.weightRange', { min: TARA_LIMITS.weightMin, max: TARA_LIMITS.weightMax })
      return true
    },
  ]

  const integerBetween = (min: number, max: number): ValidationRule[] => [
    required,
    (value: unknown) => {
      const n = Number(value)
      if (!Number.isFinite(n) || !Number.isInteger(n))
        return t('validation.integer')
      if (n < min || n > max)
        return t('validation.between', { min, max })
      return true
    },
  ]

  const decimalBetween = (min: number, max: number): ValidationRule[] => [
    required,
    (value: unknown) => {
      const n = Number(value)
      if (!Number.isFinite(n))
        return t('validation.number')
      if (n < min || n > max)
        return t('validation.between', { min, max })
      return true
    },
  ]

  const thumbprintOptional: ValidationRule[] = [
    v => {
      const s = String(v ?? '').trim()
      if (!s)
        return true
      return THUMBPRINT_PATTERN.test(s) || t('validation.thumbprint')
    },
  ]

  const httpsUrlOptional: ValidationRule[] = [
    v => {
      const s = String(v ?? '').trim()
      if (!s)
        return true
      try {
        const uri = new URL(s)
        if (uri.protocol !== 'https:')
          return t('validation.httpsOnly')
      }
      catch {
        return t('validation.urlAbsolute')
      }
      return s.length <= TARA_LIMITS.webhookUrl || t('validation.maxLength', { max: TARA_LIMITS.webhookUrl })
    },
  ]

  async function validateForm(form: { validate: () => Promise<{ valid: boolean }> } | null | undefined) {
    if (!form)
      return false
    const { valid } = await form.validate()
    return valid
  }

  return {
    TARA_LIMITS,
    required,
    maxLength,
    resourceId,
    resourceIdOptional,
    absoluteHttpUrl,
    destinationWeight,
    integerBetween,
    decimalBetween,
    thumbprintOptional,
    httpsUrlOptional,
    validateForm,
  }
}