---
description: CSS usage rules for the two Blazor frontends — Bootstrap-utilities-first markup, scoped .razor.css only when justified, minimal global app.css, FluentUI theme tokens (snowcoreBlog.Frontend, snowcoreBlog.AdminFrontend)
globs: ["snowcoreBlog.Frontend/**/*.css", "snowcoreBlog.Frontend/**/*.razor", "snowcoreBlog.AdminFrontend/**/*.css", "snowcoreBlog.AdminFrontend/**/*.razor"]
alwaysApply: false
---

# Frontend CSS Rules

Use this rule when creating or editing any stylesheet (`app.css`,
`<Component>.razor.css`, `wwwroot/css/**`) in `snowcoreBlog.Frontend` or
`snowcoreBlog.AdminFrontend`, or writing any `class=`/`style=` attribute in
their `.razor` markup. The frontends already ship Bootstrap utilities and the
FluentUI 4.13 component library — custom CSS is the last resort, never the
default.

## Service Context

- **Styling stack**: Bootstrap utilities (already shipped in
  `wwwroot/lib/bootstrap/` of **both** frontends) + FluentUI 4.13 Blazor
  components and theme tokens (`--neutral-foreground-rest`,
  `--accent-fill-rest`, `--neutral-stroke-rest`, ...). There is no other CSS
  framework and none may be added.
- **Custom CSS surfaces, smallest-first**: FluentUI component parameters
  (`Class`/`Style`/`Appearance`/`Size`) → Bootstrap utility classes directly
  in markup → scoped `<Component>.razor.css` isolation → global
  `wwwroot/app.css`. Each surface is used only when the previous one cannot
  express the style.
- **Global anchors**: [`snowcoreBlog.Frontend/Host/wwwroot/app.css`](../../snowcoreBlog.Frontend/Host/wwwroot/app.css)
  (public frontend; WASM debug host mirrors it under
  `snowcoreBlog.Frontend.WasmForDebugging/wwwroot/css/app.css`) and
  [`snowcoreBlog.AdminFrontend/wwwroot/app.css`](../../snowcoreBlog.AdminFrontend/wwwroot/app.css)
  (admin portal). Both are deliberately minimal today.

## Behaviour-Preserving Rules

1. **Framework classes before CSS**: layout, spacing, sizing, flex/grid,
   alignment, borders, visibility and responsive behaviour are expressed as
   Bootstrap utility classes directly in the markup (`d-flex`, `gap-3`,
   `justify-content-between`, `col-md-6`, `mt-4`, `mx-auto`, `d-none d-md-block`),
   not as CSS rules.
   Why: the utilities already ship in the loaded bundle — every custom rule
   re-implementing them grows the payload and splits the spacing/layout
   vocabulary across two sources of truth.

2. **A CSS file exists only when justified**: a new `.razor.css` or addition
   to `app.css` is allowed only when FluentUI parameters + Bootstrap
   utilities cannot express the effect — Fluent theme-token colors, `::deep`
   selectors into child components or rendered Markdown, pseudo-elements
   (`::before` backdrop textures), keyframe animations, overrides of
   third-party-rendered elements, or multi-selector state machines
   (`.valid.modified`-style validation states).
   Why: unjustified CSS files are permanent payload in every page load and
   the single easiest way for the frontends to regress into an unstyled mess
   of competing rules.

3. **Justified CSS files say why**: every `.razor.css` starts with a short
   header comment stating what remains in the file and why (see the
   `ArticleDetailsPage.razor.css` precedent).
   Why: the justification is what a reviewer checks in a PR; without it a
   later editor cannot tell load-bearing rules from cruft and the file only
   ever grows.

4. **Component styles are scoped, not global**: styles for one component live
   in that component's `<Component>.razor.css` (Blazor CSS isolation);
   `app.css` never gains page- or component-specific selectors
   (`.article-page`, `.readers-grid`, ...).
   Why: isolation makes deletion atomic with the component and prevents
   selector collisions; global one-off selectors leak into every route and
   survive the component that motivated them.

5. **`app.css` holds only truly global styles**: font/body base, Blazor
   error boundary, validation states, and short named classes genuinely
   reused across many pages (`.admin-form-grid`, `.admin-markdown`,
   `.auth-panel`, the `.badge .badge-*` classes). Anything used by a single
   page belongs in that page's scoped CSS.
   Why: `app.css` is downloaded and parsed on every page including first
   paint; growing it taxes every route for the benefit of one.

6. **Colors come from FluentUI theme tokens, not hex literals**: use
   `var(--neutral-foreground-hint)`, `var(--accent-fill-rest, #0078d4)`;
   a hex literal is acceptable only as the fallback argument of a `var()`.
   Why: both apps theme light/dark through Fluent tokens; hard-coded hex
   breaks dark mode silently and drifts from the design system.

7. **No inline `style=` for class-expressible values**: inline styles are
   only for genuinely dynamic runtime values (a width computed from data, a
   forwarded `Style` parameter).
   Why: inline styles cannot be overridden by themes, bypass the shared
   utility vocabulary, and make markup diffs unreadable.

8. **FluentUI parameters before custom CSS**: `Appearance`, `Size`,
   `Typography`, `Width`, `Class` etc. are tried before writing any CSS that
   touches a FluentUI component; overriding Fluent internals in CSS is a
   last resort and gets a why-comment. The custom badge classes
   (`.badge .badge-success` etc.) are a documented exception — FluentUI 4.13
   has no `BadgeAppearance`.
   Why: parameters stay theme-aware and compile-checked; CSS overrides of
   Fluent internals break silently on FluentUI version bumps (4.x API already
   shifts between minor versions).

9. **No second CSS framework**: no Tailwind, no CSS-in-JS, no additional
   utility library — Bootstrap utilities are the utility vocabulary of both
   frontends.
   Why: Bootstrap already ships in `wwwroot/lib/bootstrap/` of both
   frontends; a second framework doubles the CSS payload and splits class
   vocabulary between pages.

10. **Redundant rules die with the change**: when a change makes an existing
    CSS rule redundant (e.g. the markup now uses utilities), delete the rule
    in the same changeset; when the last rule of a `.razor.css` goes, delete
    the file.
    Why: CSS has no compiler to flag dead rules — leftovers accumulate until
    the "minimal file" this rule set protects no longer exists.

## Red Flags

- A new or edited `.razor.css` whose rules restate Bootstrap utilities
  (`display: flex`, `gap:`, `justify-content:`, `margin-*`/`padding-*`
  values that `d-flex`/`gap-*`/`mt-*`/`p-*` already express).
- Inline literals like `style="margin-top: 8px"` or `style="display:flex"`
  in `.razor` markup.
- Hex colors in CSS or markup outside a `var(--token, #hex)` fallback.
- Page-specific selectors (`.article-page`, `.readers-grid`) appearing in
  `wwwroot/app.css`.
- A new CSS file without a why-header comment (violates rule 3).
- A new `<link>`/stylesheet reference beyond Bootstrap + Source Sans 3 +
  `app.css` in `App.razor`/host HTML (violates rule 9).

## Evidence

- Minimal global CSS, public frontend:
  [`snowcoreBlog.Frontend/Host/wwwroot/app.css`](../../snowcoreBlog.Frontend/Host/wwwroot/app.css)
  — font/body base, Bootstrap brand overrides, validation states, Blazor
  error boundary; nothing else.
- Minimal global CSS, admin portal:
  [`snowcoreBlog.AdminFrontend/wwwroot/app.css`](../../snowcoreBlog.AdminFrontend/wwwroot/app.css)
  — header comment stating the convention + named shared classes only
  (`admin-form-grid`, `admin-markdown`, `auth-panel`).
- Justified scoped stylesheet with why-header:
  [`snowcoreBlog.Frontend/Modules/Articles/Pages/ArticleDetailsPage.razor.css`](../../snowcoreBlog.Frontend/Modules/Articles/Pages/ArticleDetailsPage.razor.css)
  — width cap, cover crop, Fluent tokens, Markdown body via `::deep`.
- Minimal scoped stylesheet:
  [`snowcoreBlog.AdminFrontend/Components/PageHeader.razor.css`](../../snowcoreBlog.AdminFrontend/Components/PageHeader.razor.css)
  — a single rule.
- Bootstrap already shipped (use it, don't re-add):
  [`snowcoreBlog.Frontend/Host/wwwroot/lib/bootstrap/`](../../snowcoreBlog.Frontend/Host/wwwroot/lib/bootstrap)
  and
  [`snowcoreBlog.AdminFrontend/wwwroot/lib/bootstrap/`](../../snowcoreBlog.AdminFrontend/wwwroot/lib/bootstrap)
- Tests: [`snowcoreBlog.Frontend/Tests/`](../../snowcoreBlog.Frontend/Tests)
  — bUnit component tests assert on framework classes, not custom CSS
  selectors.
