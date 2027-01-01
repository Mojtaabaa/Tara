import type { ThemeDefinition } from 'vuetify'
import { darkColors, darkVariables, lightColors, lightVariables } from './tokens/colors'

export const themes: Record<string, ThemeDefinition> = {
  light: {
    dark: false,
    colors: lightColors,
    variables: lightVariables,
  },
  dark: {
    dark: true,
    colors: darkColors,
    variables: darkVariables,
  },
}

export default themes
