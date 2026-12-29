# Accessibility

Status: implemented (#24). The app is checked against **WCAG 2.2 level A and AA**.

## What is guaranteed

| Area | Rule |
|---|---|
| Keyboard | Every control works with the keyboard; the focus ring (`:focus-visible`, design tokens) is always visible. |
| Skip link | The first Tab stop is "Skip to main content", which moves the focus to the page content. |
| Page title | Every page has its own title (`Our drones – DroneAid Barcelona`), translated, updated when the language changes. Set through `data.titleKey` in `app.routes.ts`. |
| Focus on navigation | After each navigation the focus moves to the page content (`<main tabindex="-1">`), as a normal page load would. |
| Labels | Every input has a visible `<label>`; icon-like controls have an `aria-label`. |
| Field errors | The error text has an id and the field points to it with `aria-describedby` (plus `aria-invalid`), so a screen reader reads the error with the field. The code field points to its hint when it has no error. |
| Form-level and server errors | `role="alert"`; confirmations `role="status"`. |
| Scanner dialog | `role="dialog"` with `aria-modal`; the focus starts on **Close**, Tab/Shift+Tab stay inside, Escape closes it, and the focus returns to the button that opened it. |
| Language | `<html lang>` follows the chosen language. |
| Contrast | Design tokens meet 4.5:1 for text (see [design system](../architecture/design-system.md)); axe checks it on every screen. |
| Motion | `prefers-reduced-motion` is respected (`_base.scss`). |

## How it is tested

`e2e/tests/accessibility.spec.ts` (runs in CI):

- **axe-core** (`@axe-core/playwright`, WCAG 2.2 A/AA tags) on the sign-in page (also with an error), drone list (also
  filtered with no result), drone detail (with an issue and a video), add-drone form (with components editor and with
  validation errors) and the scanner dialog, each at phone (375 px) and desktop (1366 px) widths, plus the list in
  Ukrainian, Spanish and Catalan. The page is scrolled to the top first, because axe reports a button that is
  partly scrolled under the sticky app bar as too small.
- Keyboard and screen-reader behavior: page titles in two languages, skip link, focus after navigation, field-error
  association, focus trap and focus return in the scanner dialog.

An automated check finds about a third of the possible problems. Before a release also tab through each screen once,
and try a screen reader (NVDA with Chrome on Windows, VoiceOver on iPhone) on sign-in and "Add drone".

## Rules for new UI

- New screen: add `data: { titleKey }` to its route and the `title.*` key in all four languages; add it to the axe test.
- New field: `<label for>`, `aria-invalid`, and an error element with an id referenced by `aria-describedby`.
- New dialog: copy the scanner's focus handling (initial focus, trap, Escape, restore).
- Do not rely on colour alone, and keep touch targets at least 44 px (see the design system).

## Open decisions

- Components still use `Eager` change detection ([#77](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/77));
  moving to OnPush must keep the focus and announcements working (the tests above cover them).
