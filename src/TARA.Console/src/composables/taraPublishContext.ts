import type { InjectionKey } from 'vue'
import { useTaraPublish } from '@/composables/useTaraPublish'

export type TaraPublishContext = ReturnType<typeof useTaraPublish>

export const taraPublishKey: InjectionKey<TaraPublishContext> = Symbol('taraPublish')

export function provideTaraPublish() {
  const publish = useTaraPublish()
  provide(taraPublishKey, publish)
  return publish
}

export function useTaraPublishContext(): TaraPublishContext {
  return inject(taraPublishKey, null) ?? useTaraPublish()
}