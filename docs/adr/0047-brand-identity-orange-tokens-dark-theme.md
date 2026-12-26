# 0047. Brand identity: vivid-orange two-accent token system, sunset gradients, dark theme, sidebar shell, and monogram logo

- **Status:** Accepted
- **Date:** 2026-06-10
- **Deciders:** Heiko Weiß

## Context and problem statement

The web app (`apps/web`) had no product identity: a generic blue accent (`#1d4ed8`),
text-only branding in the header, the default Angular `favicon.ico`, and a thin token set
(one accent, one radius, no elevation/transition/dark scale). Several feature views had
colours hard-coded in component CSS (`#b00020`, `#ccc`, `#f4f4f4`) rather than reading
tokens, so a theme change could not reach them.

We want a modern, recognizable Roomy identity built around **vivid orange** as the primary
colour with **sunset (orange→amber→rose) gradients**, a custom logo/favicon, a **dark
theme**, and a richer app layout — a **left sidebar** shell, a **hero landing** for
signed-out visitors, and a **dashboard** of cards for signed-in users (product decisions
taken with this work). The question is how to express that identity as a maintainable,
accessible design system within our existing constraints — vanilla CSS (ADR-0019/0021), WCAG 2.2 AA
and Transloco DE+EN (ADR-0024), and the frontend library boundaries (ADR-0035).

## Decision drivers

- **Accessibility (ADR-0024).** WCAG 2.2 AA contrast is a hard gate. Vivid orange `#F97316`
  with white text is only ~2.9:1 — fine as a brand/decorative tone (logo, gradients, large
  hero text ≥3:1), but it fails AA for normal text. The system must not let a single
  "accent" token be used where it breaks contrast.
- **Single source of truth.** Recolouring or theming must happen in one place and reach
  every view, including the feature libs — no colour literals stranded in component CSS.
- **No new stack (ADR-0019/0021).** Stay on vanilla CSS custom properties; no Tailwind,
  no CSS-in-JS, no component library.
- **Boundaries (ADR-0035).** A `type:ui` lib may depend only on `ui`/`util`; anything that
  needs a service (the theme state) must live in `type:feature`.
- **Theme without a flash, SSR/zoneless-safe.** First paint should respect the OS
  preference; an explicit choice must persist and win.

## Considered options

- **A — Single `--accent` token recoloured to orange.** Simplest, but forces the one
  orange tone into both decorative and text-bearing roles, guaranteeing a contrast
  failure somewhere. Rejected on accessibility.
- **B — Adopt a CSS framework / design-token library (Tailwind, Material) for the palette
  and dark mode.** Off-the-shelf theming, but contradicts ADR-0019/0021 and is a large,
  cross-cutting dependency for a styling refresh. Rejected.
- **C — Two-accent token system in the existing vanilla-CSS variables, with a dark theme
  expressed as token overrides and a small theme service (chosen).** Fits the stack and
  boundaries, keeps one source of truth, and encodes the contrast rule in the tokens
  themselves.

## Decision

We chose **Option C**.

1. **Two-accent token model** in `apps/web/src/styles.css`. `--roomy-color-accent`
   (`#F97316`) is the **brand/decorative** tone (logo, borders, gradient, large/icon use);
   `--roomy-color-accent-strong` (`#C2410C`, ~5:1 on white) is the **text-bearing** tone
   for buttons/links and the focus ring. Supporting `*-hover/-subtle/-muted/-on-accent`
   tokens complete the ramp, alongside a refreshed cool-zinc neutral palette and new
   `radius`, `shadow`, `transition`, type-scale, **sunset `gradient-accent`, `shadow-glow`,
   and glass (translucent + blur)** tokens. Existing token *names* are preserved so
   already-merged component CSS keeps working. The UI font is **Manrope**, self-hosted as a
   variable woff2 in `apps/web/public/fonts` (offline-safe, no external CDN), with a
   `system-ui` fallback. The page background carries an ambient, self-fading **aurora image**
   (`apps/web/public/aurora.svg`, a blurred sunset mesh) over a faint dot texture; the
   dashboard tiles are **frosted glass** (translucent + strong blur) so the aurora reads
   through them.
2. **Dark theme as token overrides** under both `@media (prefers-color-scheme: dark)`
   (scoped to `:root:not([data-theme="light"])`) and `:root[data-theme="dark"]` (explicit
   choice wins). `html { color-scheme: light dark }` so native controls follow the theme.
   A signal-based `ThemeService` (`@roomy/shared-data-access`) resolves the initial theme
   from `localStorage` then OS preference, reflects it onto a `data-theme` attribute on
   `<html>`, and persists explicit toggles; `localStorage`/`matchMedia` access is guarded
   for zoneless/SSR. The `ThemeToggle` control lives in `@roomy/shared-feature` (it depends
   on the service — a `feature`, not a `ui`, per ADR-0035) and is localized + accessible.
3. **Brand mark.** A hand-authored geometric "R" monogram on a gradient burnt-orange
   rounded tile, shipped as `icon.svg`/`logo.svg` plus generated `favicon.ico` (16/32/48)
   and `apple-touch-icon.png`. A theme-aware `RoomyLogo` (`@roomy/shared-ui`, pure
   presentational) renders the inline mark + a `currentColor` wordmark.
4. **Tokenize stranded literals.** The hard-coded colours in attendance feature CSS are
   replaced with `--roomy-color-danger` / `-border` / `-background-muted` so dark theme is
   correct everywhere.
5. **Richer layout.** The shell branches on the session. Signed-in users get an **inverted
   (orange-gradient) left sidebar** — the brand and icon navigation in white over the accent
   — beside a content area whose **glass top app bar** (right-aligned) holds the current
   user, theme toggle, language switcher, and sign-out. Signed-out visitors get a **glass top
   bar** and a **gradient hero landing**. The signed-in home is a **dashboard** of glass
   navigation cards over a faintly tinted background. The authenticated shell's structure is a
   reusable **`AppLayout` slot component** in `@roomy/shared-ui` (brand / nav / top / footer /
   default-main projection slots); the app projects the brand, navigation, top-bar controls
   (theme toggle, language switcher, and an **account avatar menu** that shows the signed-in
   user's name and **role** — Administrator vs Employee), footer, and routed content into it.
   These live in the `context:web` app shell + `home` component (the one frontend composition
   root, ADR-0035) and reuse the shared tokens.

## Consequences

**Positive**
- One source of truth for colour and theme; recolouring or adjusting the dark palette is a
  token edit. The contrast rule is encoded in the tokens (decorative vs text-bearing), not
  left to each author to remember.
- Dark mode and a recognizable logo/favicon with no new runtime dependency; stays within
  ADR-0019/0021 and the ADR-0035 boundaries.

**Negative / trade-offs**
- Two accent tokens are a small ongoing discipline: authors must pick `accent` vs
  `accent-strong` correctly. Documented by the token comments and this ADR.
- jsdom has no `matchMedia`; the guard makes the unnecessary-looking optional-chaining
  deliberate (kept because the project's ESLint does not enable `no-unnecessary-condition`).

**Follow-ups**
- Responsive breakpoints / mobile nav and any further component polish are out of scope and
  can follow as separate slices.
- No taxonomy change to `CLAUDE.md`: `ThemeService` (`data-access`), `ThemeToggle`
  (`feature`), and `RoomyLogo` (`ui`) all sit inside existing `context:shared` rules.

## Amendment (2026-12-26): both theme values in one token, and text on the gradients

A token that differs between the themes now holds both values, `light-dark(<light>, <dark>)`. The two selectors of
decision 2 only choose the `color-scheme`; the background image is the one token that still has a rule per theme,
because `light-dark()` takes colours only. The tokens with a dark value are therefore written once, not twice.

The brand gradients carry text (sidebar, avatar initials, accent button), so they follow the contrast rule of the
text-bearing tone: the sidebar gradient is dark enough for white text in both themes, and `gradient-accent` pairs with
`on-accent` in each theme. A test measures the contrast along the whole gradient (spec 047).
