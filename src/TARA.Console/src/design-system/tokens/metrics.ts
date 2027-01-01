export const spacing = {
  none: '0',
  xs: '0.25rem',
  sm: '0.5rem',
  md: '0.75rem',
  lg: '1rem',
  xl: '1.25rem',
  '2xl': '1.5rem',
  '3xl': '2rem',
  '4xl': '2.5rem',
  '5xl': '3rem',
} as const

export const sizing = {
  control: {
    small: 32,
    default: 40,
    large: 48,
    touch: 44,
  },
  input: {
    compact: 40,
    comfortable: 48,
  },
  icon: {
    xs: 16,
    sm: 18,
    md: 20,
    lg: 24,
    xl: 32,
    empty: 48,
  },
} as const

export const radius = {
  xs: 2,
  sm: 4,
  md: 6,
  lg: 8,
  xl: 10,
  pill: 999,
} as const

export const elevation = {
  flat: 0,
  card: 2,
  menu: 6,
  dialog: 8,
  notification: 12,
} as const

export const motion = {
  fast: 150,
  normal: 200,
  slow: 300,
  easing: 'cubic-bezier(0.4, 0, 0.2, 1)',
} as const

export const zIndex = {
  base: 0,
  sticky: 10,
  navbar: 100,
  navOverlay: 1002,
  nav: 1003,
  dialog: 2400,
  skipLink: 3000,
  notification: 3100,
} as const

export const breakpoints = {
  xs: 0,
  sm: 600,
  md: 960,
  lg: 1280,
  xl: 1920,
} as const

export const touchTarget = {
  mobileMin: 44,
} as const
