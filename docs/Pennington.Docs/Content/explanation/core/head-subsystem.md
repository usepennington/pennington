---
title: "The head subsystem"
description: "How the title, canonical link, JSON-LD, OpenGraph tags, and your own head tags are combined into one document head — who wins when two writers set the same tag, and when to write a contributor instead of a HeadContent block."
uid: explanation.core.head-subsystem
order: 6
sectionLabel: "Core Architecture"
tags: [head, contributors, response-processing, spa]
---

A surprising number of things want to write into the document `<head>`: the title and description, the canonical link, schema.org JSON-LD, OpenGraph and Twitter card meta, RSS and llms.txt alternates, `hreflang` locale alternates, and whatever your own site adds — analytics, verification tags, preloads. Pennington composes all of them in one place. This page explains the rules of that composition, because they answer the practical questions: which tag wins when a page and a site default both set `og:image`, why a tag you added survives client-side navigation, and whether a new tag belongs in a `<HeadContent>` block or an `IHeadContributor`.

## The problem with independent writers

Without coordination, each concern emits its own markup wherever it happens to live — literal tags in `App.razor`, per-page `<HeadContent>` blocks, a rewriter here and there. Each is reasonable alone. Together they target the same small region of the document with nothing arbitrating between them: two writers setting `og:image` produce two tags, precedence between a page tag and a site default depends on markup order, and the client — which reconciles the head in JavaScript on every [SPA navigation](xref:explanation.spa.islands) instead of reloading — has no way to know which tags to carry across.

## How it works

Four parts fix that: a typed model that gives each tag an identity, the `IHeadContributor` extension point, a single step that finalizes the head, and a `data-head` attribute that ties the server and client halves together.

```beck
type: architecture
meta: { direction: TB }
nodes:
  - { id: pagec, title: Page-band contributors, subtitle: "Order 40 — per-page OpenGraph, title" }
  - { id: sitec, title: Site-band contributors, subtitle: "Order 60 — canonical, alternates, defaults" }
  - { id: authored, title: Page-authored markup, subtitle: "<HeadContent> · HeadOutlet" }
  - { id: builder, title: HeadBuilder, subtitle: "keyed dedup — first add wins", accent: primary }
  - { id: rewriter, title: HeadCompositionHtmlRewriter, subtitle: "in the shared AngleSharp pass" }
  - { id: head, title: Document head, subtitle: "every element stamped data-head", kind: db }
  - { id: client, title: SPA navigation script, kind: user }
edges:
  - { from: pagec, to: builder, label: runs first, note: "Lowest Order runs first — a page tag beats a site default at the same key" }
  - { from: sitec, to: builder }
  - { from: authored, to: rewriter, label: normalized, note: "Rendered page tags are pulled into the same model and win their keys" }
  - { from: builder, to: rewriter }
  - { from: rewriter, to: head, label: reconciled, note: "One finalization point, between the locale and base-URL rewriters" }
  - { from: head, to: client, label: "data-head", note: "On soft navigation the client removes and re-clones every [data-head] element — a rule, not a list" }
```

### The typed model

Everything that can land in the head is a typed `HeadTag` — a union of `TitleTag`, `MetaNameTag`, `MetaPropertyTag`, `LinkTag`, `ScriptTag`, and a `RawTag` case for markup the engine does not model. Each tag that should appear at most once carries a stable `HeadTagKey`: `title`, `meta:prop:og:image`, `link:rel:canonical`, and so on. Repeatable tags — `hreflang` alternates, JSON-LD blocks, preloads, the Standard Site links — carry no key and always append.

The key is what makes dedup work. A `HeadBuilder` keeps a keyed map where the first add at a key wins and later same-key adds are dropped, alongside a keyless list for repeatables.

```csharp:symbol,signatures
src/Pennington/Head/HeadBuilder.cs > HeadBuilder
```

### The contributor extension point

A contributor is a small class with an order and a gate: it decides per request whether it applies, then adds tags to the builder.

```csharp:symbol
src/Pennington/Head/IHeadContributor.cs > IHeadContributor
```

`Order` does double duty. Contributors run lowest-first, and on a key collision the lowest order wins — so a page-level tag beats a site-level default for the same key without either side knowing about the other. To keep those numbers from drifting back into ad-hoc collisions, `Order` is chosen from named bands rather than raw integers:

```csharp:symbol,bodyonly
src/Pennington/Head/HeadOrder.cs > HeadOrder
```

A page-OpenGraph contributor at `Page` (40) and a site-default contributor at `Site` (60) can both try to set `og:image`; the page wins because it ran first, and the site default steps aside through the same dedup that would have collapsed two identical tags.

### One place the head is finalized

A single HTML rewriter, `HeadCompositionHtmlRewriter`, finalizes the head as the response is written. It runs every registered contributor whose `ShouldContribute` returns true, lowest order first, into one `HeadBuilder`, then reconciles the result into the document. Tags whose keys the page already authored are left untouched — contributors fill gaps, they do not overwrite page intent.

Where it sits among the other rewriters has one consequence worth knowing: it runs before the base URL is applied. A contributor emits a root-relative `href` such as `/rss.xml` and never needs to know the deployment sub-path; the base-URL rewriter prefixes it exactly as it would literal markup. [The response-processing explanation](xref:explanation.core.response-processing) covers that ordering.

### The data-head attribute

Every finalized head element — whether a contributor emitted it or a page authored it — carries a `data-head` attribute. That one attribute drives both halves of the system. Server-side, it marks which elements the reconciler owns. Client-side, it reduces navigation to one generic sweep: on a soft navigation, remove every `[data-head]` element and clone every `[data-head]` element from the fetched document. A head tag you add survives navigation automatically, with no client-side list to update.

This is also why page authoring keeps working. A page that writes `<PageTitle>` or a `<HeadContent>` block still renders through Blazor's `HeadOutlet`; the rewriter pulls those rendered tags into the same model, stamps them, and dedups them against contributor output — with page authorship winning on a key collision. Markup the engine does not recognize passes through as a `RawTag`, untouched. So `<HeadContent>` does not compete with the contributors; it is one more input feeding the same model.

### What stays literal markup

Two things stay as literal markup on purpose: the theme-bootstrap inline `<script>` and the stylesheet link. Both are about avoiding a flash. The theme script must run before first paint to apply dark mode, so it cannot wait for a rewriter that runs after the document is built; the stylesheet stays put because the SPA's stylesheet sync deliberately never removes an existing sheet (removing and re-adding it flashes the unstyled page). If you replace the layout, keep both as literal markup in your own `App.razor` for the same reason.

## Contributor or `<HeadContent>`?

The price of all this is indirection: a tag that could be three lines of Razor becomes a small class registered in DI. For a one-off tag on a single page that price is not worth paying, which is why `<HeadContent>` still works and is still the right tool for page-local markup. For anything cross-cutting — a tag that should appear on many pages, needs to yield to a page-level override, or has to coexist with the built-in canonical, OpenGraph, and JSON-LD tags — a contributor is worth the indirection.

## Further reading

- How-to: [Add tags to the document head](xref:how-to.response-pipeline.head-contributor) — write and register an `IHeadContributor`.
- Related explanation: [The response-processing pipeline](xref:explanation.core.response-processing) — the rewriter chain the head is composed in.
- Related explanation: [SPA navigation through region swaps](xref:explanation.spa.islands) — why the head needs client-side reconciliation at all.
