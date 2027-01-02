---
title: "Cross-reference resolution"
description: "Why Pennington links pages by symbolic uid rather than by URL, how the two link forms differ, and what happens when a uid does not resolve."
uid: explanation.routing.cross-references
order: 3
sectionLabel: "Routing and Navigation"
tags: [cross-references, xref, routing, rewriters]
---

Pennington lets you link to a page by a `uid` you choose instead of by its URL. This page explains what that indirection buys, how the two ways of writing an xref differ, and what you see when one breaks.

## Why link by uid

The location of a markdown file is an unstable coordinate. Renames, reorganizations, and section moves all change the URL, and every hand-written link across the site then has to be found and updated. Relative links shrink the problem — they break only when the source or the target moves — but they do not remove it, and they fold poorly across locales, where the same logical target has a different URL per language.

A `uid:` declared in front matter is a coordinate the author controls. Moving the file does not move the uid, and translated copies of a page can share one uid across locales. The cost is indirection: a reader of the markdown source sees `xref:how-to.deployment.base-url` rather than a path they can follow by eye, and the engine has to look the uid up at render time. In exchange, a link cannot silently rot — it either resolves to wherever the page lives now, or it is reported.

## Two ways to write one

The two forms differ in who supplies the link text.

- `<xref:some.uid>` — the engine supplies both the URL and the text. The link renders with the target page's title, so a retitled page updates every link that points at it.
- `[your text](xref:some.uid)` — you supply the text; the engine supplies only the URL.

Use the tag form when the page title is the natural link text, and the markdown form when the sentence needs its own wording.

Both are resolved as the response is written, after markdown rendering, by one of the HTML rewriters in [the response-processing pipeline](xref:explanation.core.response-processing). Two consequences follow from resolving that late. First, xrefs work anywhere HTML is produced — in a Razor page or a component's output, not only in markdown. Second, the resolver emits a plain root-relative path and runs before the locale and base-URL rewriters, so a resolved link picks up the active locale prefix and the deployment sub-path exactly as a hand-written link would.

## Where uids come from

When the host starts, the resolver asks every registered content service for its cross-references and folds them into one case-insensitive uid → URL map. Markdown pages contribute through the `uid:` front-matter key. Razor pages contribute none by default. A custom `IContentService` can return its own `CrossReference` records — for rows in a JSON feed or entries in a database — and those uids become linkable from markdown like any other; this is how the generated API reference makes types and members xref targets.

If two sources claim the same uid, the first one registered wins.

The map is rebuilt when watched content changes, so renaming a file or editing a `uid:` during development shows up on the next request without a restart.

## When a uid does not resolve

An unresolved uid is never a hard failure. The page still renders, and the link is emitted with `data-xref-error` and `data-xref-uid` attributes so it is visible in dev tools and can be styled in CSS. A warning is recorded for the request at the same time.

In development that warning appears in the diagnostic overlay on the page that contains the bad link. In a static build it lands in the build report next to broken links and render failures — the build requests every page through the same pipeline, so every unresolved uid on the site is reported in one run, with no separate "verify xrefs" step. Run `dotnet run -- diag warnings` to get the same list without writing output.

## Further reading

- How-to: [Link to a page without breakage](xref:how-to.navigation.linking) — the authoring recipe for setting `uid:` and linking with `<xref:uid>` or `[text](xref:uid)`.
- Reference: [Markdown extensions catalog](xref:reference.markdown.extensions) — cross-reference tag and attribute syntax alongside the other non-CommonMark features.
- Related explanation: [The response-processing pipeline](xref:explanation.core.response-processing) — where xref resolution sits among the HTML rewriters, and why it runs first.
