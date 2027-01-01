export const fontFamily = {
  base: 'Vazirmatn, Tahoma, "Segoe UI", sans-serif',
  mono: 'Consolas, "Cascadia Mono", monospace',
} as const

export const typography = {
  fontFamily: fontFamily.base,
  fontFamilyMono: fontFamily.mono,
  scale: {
    h1: { size: '2.875rem', weight: 500, lineHeight: '4.25rem' },
    h2: { size: '2.375rem', weight: 500, lineHeight: '3.5rem' },
    h3: { size: '1.75rem', weight: 500, lineHeight: '2.625rem' },
    h4: { size: '1.5rem', weight: 500, lineHeight: '2.375rem' },
    h5: { size: '1.125rem', weight: 500, lineHeight: '1.75rem' },
    h6: { size: '0.9375rem', weight: 500, lineHeight: '1.375rem' },
    'subtitle-1': { size: '0.9375rem', weight: 400, lineHeight: '1.375rem' },
    'subtitle-2': { size: '0.8125rem', weight: 500, lineHeight: '1.25rem' },
    'body-1': { size: '0.9375rem', weight: 400, lineHeight: '1.375rem' },
    'body-2': { size: '0.8125rem', weight: 400, lineHeight: '1.25rem' },
    caption: { size: '0.8125rem', weight: 400, lineHeight: '1.125rem' },
  },
} as const
