// Theme registry — a theme is data, applying it is setting CSS vars.
// Spec: Architecture.md (Theme section). Subtle by design: a theme touches
// accent + accent-soft only; fg/surface/semantic colors never change.

export interface Theme {
  /** Accent color — light-mode value; dark mode derives automatically */
  accent: string
  /** Soft background derivative — the tint for cards, focus rings, bars */
  accentSoft: string
  /** Dark-mode accent — slightly lifted so it reads on the dark surface */
  accentDark?: string
  /** Dark-mode soft derivative */
  accentSoftDark?: string
  /** Dark-mode page background — hue-tinted, the tablet3 dark doctrine */
  bgDark?: string
  /** Dark-mode card surface — same hue, one step lighter than bgDark */
  surfaceDark?: string
  /** Dark-mode border — the surface's hue, lifted for the outline */
  borderDark?: string
}

// `satisfies` forces every theme to carry the required tokens; a typo in a
// theme name is a compile error, a missing token is a compile error.
export const themes = {
  slate: {
    accent: '#3b4b63',
    accentSoft: '#e3e8f0',
    accentDark: '#8fa3bf',
    accentSoftDark: '#232a35',
    bgDark: '#10141a',
    surfaceDark: '#171c24',
    borderDark: '#262c37',
  },
  azure: {
    accent: '#1f6fd0',
    accentSoft: '#d9e8fa',
    accentDark: '#6aa5e8',
    accentSoftDark: '#16233a',
    bgDark: '#0e1218',
    surfaceDark: '#161b23',
    borderDark: '#232a35',
  },
  emerald: {
    accent: '#1e7f4f',
    accentSoft: '#d9f0e3',
    accentDark: '#4cbb87',
    accentSoftDark: '#12271d',
    bgDark: '#0e1512',
    surfaceDark: '#142019',
    borderDark: '#21302a',
  },
  violet: {
    accent: '#6b4bb5',
    accentSoft: '#e7defa',
    accentDark: '#a58cd9',
    accentSoftDark: '#231a35',
    bgDark: '#120e1c',
    surfaceDark: '#1a1526',
    borderDark: '#2a2440',
  },
  amber: {
    accent: '#a06a00',
    accentSoft: '#f8ecd4',
    accentDark: '#d9a441',
    accentSoftDark: '#2e2310',
    bgDark: '#14110b',
    surfaceDark: '#1e1a12',
    borderDark: '#302a1d',
  },
  rose: {
    accent: '#b0435c',
    accentSoft: '#fadde3',
    accentDark: '#d97c8f',
    accentSoftDark: '#331820',
    bgDark: '#150e11',
    surfaceDark: '#201619',
    borderDark: '#32232a',
  },
} satisfies Record<string, Theme>

export type ThemeName = keyof typeof themes

export const themeNames = Object.keys(themes) as ThemeName[]
export const defaultTheme: ThemeName = 'slate'

/** True when name is in the registry — used before trusting stored data */
export function isThemeName(name: string): name is ThemeName {
  // Object.hasOwn, not `in` — `in` walks the prototype chain and would
  // bless '__proto__' & friends with a theme that does not exist.
  return Object.hasOwn(themes, name)
}

/** Apply a theme: set the identity tokens on <html>. Everything else stays. */
export function applyTheme(name: ThemeName, doc: Document = document): void {
  const t = themes[name]
  const style = doc.documentElement.style
  style.setProperty('--accent', `light-dark(${t.accent}, ${t.accentDark ?? t.accent})`)
  style.setProperty('--accent-soft', `light-dark(${t.accentSoft}, ${t.accentSoftDark ?? t.accentSoft})`)
  // dark neutrals — the tablet3 doctrine: in the dark the page itself
  // carries the hue; light mode stays neutral
  style.setProperty('--bg', `light-dark(#f6f7f9, ${t.bgDark ?? '#14161a'})`)
  style.setProperty('--surface', `light-dark(#ffffff, ${t.surfaceDark ?? '#1c2027'})`)
  style.setProperty('--border', `light-dark(#d7dbe2, ${t.borderDark ?? '#2a2f36'})`)
}

/** Back to neutral — on disconnect the shell must not keep another account's tint */
export function clearTheme(doc: Document = document): void {
  const style = doc.documentElement.style
  style.removeProperty('--accent')
  style.removeProperty('--accent-soft')
  style.removeProperty('--bg')
  style.removeProperty('--surface')
  style.removeProperty('--border')
}

/** Accent value for a preview swatch (Connect cards, picker) — light-mode value */
export function accentOf(name: ThemeName): string {
  return themes[name].accent
}
