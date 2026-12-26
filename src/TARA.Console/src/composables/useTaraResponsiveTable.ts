/** VDataTable card layout below the `sm` breakpoint (no Vuetify useDisplay — safe in lazy routes). */
export function useTaraResponsiveTable() {
  const mobile = useMediaQuery('(max-width: 599.98px)')
  return { mobile }
}