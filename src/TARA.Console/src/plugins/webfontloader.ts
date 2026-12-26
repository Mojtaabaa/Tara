/**
 * plugins/webfontloader.js
 *
 * webfontloader documentation: https://github.com/typekit/webfontloader
 */

export async function loadFonts() {
  // Vazirmatn is bundled via @fontsource in main.ts (no Google Fonts CDN — works offline / behind filters).
}

export default function () {
  loadFonts()
}
