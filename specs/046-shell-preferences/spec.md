# Feature Specification: Shell Preferences, Account Menu and Landmarks

**Feature Branch:** `fix/shell-preferences`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** none; the web app shell and the `shared` frontend libraries
**Issues:** #264, #265, #270, parts of #271 (theme toggle, navigation labels) and #256 (language switcher)

## Problem

**Language.** Every reload goes back to German, whatever the user chose and whatever language the browser asks
for. If the German texts cannot be loaded, the page stays empty: German is its own fallback, so there is nothing
to fall back to.

**Theme.** The theme is applied when Angular has started. A user whose choice differs from the operating system
sees the wrong theme flash on every load. A change of the operating system theme is ignored until a reload, and
the browser's `theme-color` never follows the theme.

**Account menu.** The button announces a menu, but the popup is not one. Closing it drops the focus, and it
listens to every click and Escape in the document even while it is closed.

**Landmarks.** The theme button says "Switch to light theme, pressed", which contradicts itself. The main
navigation is called "Roomy", like the brand link next to it, and the two language buttons are a navigation
landmark. The skip link leaves the current page: with `<base href="/">`, `#main-content` means `/#main-content`.

## Acceptance Scenarios

### Language

1. **Given** the user chose a language, **When** the app loads again, **Then** it starts in that language.
2. **Given** no stored choice, **When** the app loads, **Then** it starts in the first language of the browser's
   list that Roomy supports, and in German if there is none.
3. **Given** the English texts cannot be loaded, **When** a page renders, **Then** the page and the document
   title are in German. No raw translation key is visible.
4. **Given** German is shown, **When** the user switches to English and the texts cannot be loaded, **Then** the
   app stays in German and the switcher shows German as active. Choosing English again tries again.
5. **Given** the active language changes, **Then** `<html lang>` and the switcher follow it.

### Theme

6. **Given** a stored theme, **When** the page loads, **Then** `<html>` carries it in `data-theme` before the
   app starts. Without a stored theme it carries the theme of the operating system.
7. **Given** no stored theme, **When** the operating system theme changes, **Then** the app follows without a
   reload.
8. **Given** the user chose a theme, **When** the operating system theme changes, **Then** the choice stays.
9. **Given** any of these, **Then** the `theme-color` of the page belongs to the active theme.

### Account menu

10. **Given** the menu is open, **When** the user presses Escape, **Then** it closes and the focus is on its button.
11. **Given** the menu is open, **When** the user clicks outside it, **Then** it closes and the focus is on its
    button, unless the click moved the focus to another control.
12. **Given** the menu is closed, **Then** it has no listener on the document.

### Landmarks and skip link

13. **Given** the theme button, **Then** its name states what it does, and it has no pressed state.
14. **Given** a signed-in user, **Then** the navigation is named "Main navigation" / "Hauptnavigation", and the
    language switcher is a named group, not a navigation.
15. **Given** any page, **When** the user activates the skip link, **Then** the main content gets the focus and
    the URL stays the same.

## Requirements

- **FR-001**: The German texts MUST be part of the application bundle, so that the fallback cannot fail to load.
- **FR-002**: A key that is missing in the English texts MUST show the German text.
- **FR-003**: Only an explicit choice of the user MUST be stored, never a language the app fell back to.
- **FR-004**: The inline theme script and `ThemeService` MUST resolve the same theme. A test MUST run the script
  that is in `index.html`.
- **FR-005**: Storage that cannot be used MUST NOT break the app; the choice is then not remembered.
- **FR-006**: Templates MUST NOT assemble translation keys for the languages; each language names its label key.

## Decisions

- The account menu is a disclosure, not an ARIA menu. It holds a name, a role and one button, so arrow keys and
  `menuitem` roles would add behaviour without a use.
- The German texts are bundled instead of falling back to English. If German fell back to English, both files
  could still fail together, and the page would be empty.
- Transloco already repeats a failed request twice. That stays as it is.
- The language service lives in the app and not in `shared/data-access`. Only the app shell and its start use it.
- The two `theme-color` values stand in `index.html`, on the meta element itself. The script and `ThemeService`
  both read them there.
- An inline script is possible because nothing sets a Content-Security-Policy. Whoever adds one has to allow this
  script by its hash.

## Out of Scope

- A control that returns from a chosen theme to the operating system theme. It needs a design decision.
- An anti-forgery token for the sign-out form; the gateway is not part of this change.
