/** Unwrap Vuetify 3 data-table slot item when it is an internal wrapper. */
export function dataTableItem<T extends object>(item: T | { raw: T }): T {
  if (item && typeof item === 'object' && 'raw' in item && (item as { raw: T }).raw)
    return (item as { raw: T }).raw
  return item as T
}