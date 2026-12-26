# Feature Specification: An Accessible Design System

**Feature Branch:** `fix/design-system-a11y`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** none; `@roomy/shared-ui`, used by every context
**Realizes:** issues #266, #268 and #269, and the parts of #271 and #276 that lie in `@roomy/shared-ui`. Refines
spec 012 (contrast) and extends ADR-0047.

## Problem

- White text on the brand gradients is hard to read: the sidebar navigation, the avatar initials and the hovered
  accent button start at 2.3:1. WCAG 2.2 AA asks for 4.5:1. Transitions run even if the user has asked the system
  for less motion (#266).
- `roomy-tile-group` is announced as unrelated toggle buttons, not as one choice of several. Its dropdown for small
  screens shows the first option as chosen while nothing is chosen (#268).
- In `roomy-combobox` the active option can leave the visible part of the list, the mouse highlights a different
  option than Enter picks, a running search is not shown, and the text cannot be set or cleared (#269).

## Acceptance Scenarios

### Contrast and motion (#266)

1. **Given** the light or the dark theme, **Then** the sidebar text, the avatar initials and the hovered accent
   button reach at least 4.5:1 at every point of their gradient. For the sidebar this includes the translucent
   text and the translucent highlights of the navigation links.
2. **Given** the user prefers reduced motion, **Then** no transition or animation runs, and hovering a button or
   card does not move it.

### Tile group (#268)

3. **Given** a tile group, **Then** it is a radio group named by its visible label, and each tile is a radio that is
   checked or not.
4. **Given** the focus is on a tile, **When** the user presses an arrow key, **Then** the focus moves to the next or
   previous tile, around the ends, and that tile is chosen.
5. **Given** a tile group, **Then** Tab enters it once: at the chosen tile, or at the first one if none is chosen.
6. **Given** nothing is chosen, **Then** the dropdown shows its placeholder, or an empty entry without one, and no
   option. This entry cannot be chosen, and it is gone once there is a choice.

### Combobox (#269)

7. **Given** an open list, **When** the user presses an arrow key, Home or End, **Then** the active option changes
   and is scrolled into view.
8. **Given** the pointer moves over an option, **Then** that option is the active one, and Enter picks it.
9. **Given** the options are swapped while one is active, **Then** the same option stays active if it is still
   there; otherwise none is.
10. **Given** a search is running and the field is open, **Then** the text given by the caller is shown and
    announced, also while previous results are still listed. It is there in German and English on the on-behalf page.
11. **Given** a caller binds the text of the field, **Then** it can preset it, read it and clear it.

### Cleanups (#271, #276)

12. **Given** a usage bar with more occupied places than its capacity, **Then** the bar is full, not wider than its
    track.
13. **Given** a mobile browser with a dynamic toolbar, **Then** the layout is as high as the visible area.

## Measured Contrast

Computed with the WCAG 2.2 formula from the design tokens; `design-system.spec.ts` keeps the 4.5:1 limit over the
whole gradient, not only at its stops. "Translucent text" is white at 85 %, "highlight" is white text on white at
22 % over the gradient: the weakest states of the navigation links.

| Text | Background, first to last stop | Before | Now, light | Now, dark |
|---|---|---|---|---|
| Sidebar, white | `#9a3412` to `#7c2d12` | 2.26 to 3.56 | 7.31 to 9.37 | same colours |
| Sidebar, translucent text | same | 2.01 to 2.96 | 5.72 to 7.22 | same colours |
| Sidebar, highlight | same | 1.90 to 2.74 | 4.53 to 5.33 | same colours |
| Avatar, hovered accent button | light: `#c2410c` to `#be123c`, white text; dark: `#fb923c` to `#f43f5e`, `#18181b` text | 2.26 to 3.67 (white) | 5.18 to 6.29 | 7.83 to 4.83 |

## Requirements

- **FR-001**: `--roomy-gradient-accent` MUST carry `--roomy-color-on-accent` in both themes. Text on it uses that
  token, never a fixed colour.
- **FR-002**: Reduced motion MUST be handled once in the global stylesheet and reach component styles too.
- **FR-003**: `roomy-tile-group` MUST emit `selected` only with the value of one of its options. It no longer emits
  the empty string for the placeholder; an option may still have the empty string as its own value.
- **FR-004**: Keyboard behaviour MUST come from the Angular CDK key managers (ADR-0024).
- **FR-005**: `roomy-combobox` MUST take the translated `searchingText`, offer a two-way `text`, and name its outputs
  `searched` and `selected`. Setting `text` does not start a search.
- **FR-006**: Every token MUST have both theme values in one place, through `light-dark()`. Unused tokens are removed.
- **FR-007**: `SelectOption` MUST have its own file. Only a tile has a second line, so `detail` belongs to
  `TileOption`.

## Decisions

- The dark accent gradient stays bright and gets dark text, like the accent button already does. A dark gradient in
  the dark theme would lose the brand colour.
- The light accent gradient is darker everywhere, also in the title and the button of the start page. The title was
  below the 3:1 for large text before.
- `light-dark()` takes colours only. The background image is the one value that keeps two theme rules.
- `light-dark()` needs Chrome 123, Firefox 120 or Safari 17.5 (all from May 2024 or earlier) and is not translated by
  the build. This is slightly above the oldest browsers in Angular's default list. It is accepted: these versions are
  more than two years old and update themselves.
- The combobox wraps around at the ends of the list, and ArrowUp opens it at the last option (WAI-ARIA pattern).
- The pointer counts only when it moves, so that a list scrolled by keyboard under a resting pointer keeps its active
  option.

## Out of Scope

- `frontend/apps/web`: the button of the start page has fixed white text, which is readable in the light theme only.
- The room tiles of the reserve page, which are still toggle buttons, and the other parts of #271, #276 and #256.
