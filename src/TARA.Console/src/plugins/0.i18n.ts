import type { App } from 'vue'
import { createI18n } from 'vue-i18n'
import en from '@/locales/en.json'
import fa from '@/locales/fa.json'

const i18n = createI18n({
  legacy: false,
  locale: 'fa',
  fallbackLocale: 'en',
  messages: { fa, en },
})

export default function (app: App) {
  app.use(i18n)
}