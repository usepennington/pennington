---
title: "The response-processing pipeline"
description: "The two extension points for changing a response on its way out — body processors and HTML rewriters — how to choose between them, and the ordering rule the built-in link rewriters follow."
uid: explanation.core.response-processing
order: 5
sectionLabel: "Core Architecture"
tags: [response-processing, rewriters, anglesharp, middleware]
---

Every HTML response — a markdown page, a Razor page, a custom endpoint — passes through one more stage after it renders. This is where cross-references resolve, locale prefixes and the base URL are applied, the head is composed, and the dev tools inject their scripts. It is also where your own code can change a response, through one of two extension points: `IResponseProcessor` for the body as a string, and `IHtmlResponseRewriter` for the parsed document. This page explains why there are two, which one to reach for, and where a new one fits in the order.

## Two kinds of work

Some concerns care about HTML structure — rewriting `href` attributes, inserting elements at a selector, adding attributes to every table. Others treat the body as an opaque string — appending a script before `</body>`, injecting a dev overlay.

A single chain of string-to-string processors would force the structure-aware concerns to each reparse the body or rewrite HTML with regex. A single DOM-shaped contract would force a parse on work that does not need one. Pennington splits along that line: a string-in, string-out contract for body-level work, and one shared parse that every DOM concern takes part in.

## How it works

`NotFoundStatusProcessor` is the built-in processor with a behavior worth knowing about. A page that turns out not to exist does not set `StatusCode = 404` itself — it calls `HttpContext.MarkNotFound()` and renders the 404 body normally. Every other processor gates on a 2xx status, so flipping the status early would skip them. `NotFoundStatusProcessor` runs last and sets the 404 only after the body is fully composed, which keeps the rendered 404 page — localized chrome, layout, resolved links — intact while still returning a real 404 to crawlers and link checkers. If your own page needs to signal "not found", use the same call.

### `IResponseProcessor`: the body as a string

`ResponseProcessingMiddleware` wraps the response body stream, captures it into memory, runs every registered `IResponseProcessor` whose `ShouldProcess` returns `true` in ascending `Order`, then flushes the final string back to the socket. The contract is intentionally narrow — an ordering integer, a predicate over `HttpContext`, and an async body transform — so anything that wants to touch the response body can participate without taking an AngleSharp dependency.

The built-in live-reload and diagnostic-overlay injectors are the model case. Both are pure string operations — a targeted insert and a before-`</body>` append — and parsing the document for them would be wasted work. Reach for this contract when your change is an append, a prepend, or a replacement that does not depend on document structure, or when the response is not HTML at all.

### `IHtmlResponseRewriter`: the parsed document

HTML rewriters are hosted by one built-in processor. It asks each rewriter's `ShouldApply(HttpContext)` first; if none apply, the body comes back untouched and nothing is parsed. If at least one applies, they all run through two phases.

The first phase, `PreParseAsync`, operates on the raw HTML string. This handles constructs AngleSharp cannot represent cleanly — the `<xref:uid>` tag syntax is not valid HTML, so it needs to be rewritten into something the parser can consume before the document is built. The second phase, `ApplyAsync`, receives a single shared `IDocument` that every rewriter mutates in turn. The document is serialized once at the end.

The result is what makes rewriters cheap: however many are registered, the document is parsed once and serialized once. Adding your own — a heading-anchor normalizer, an image lazy-loader, a table classifier — costs a method call, not another round trip, and it sees the document with every earlier rewriter's changes already applied. See <xref:reference.api.i-response-processor> for both contracts.

```beck
type: sequence
participants:
  - { id: req, title: Request, kind: user }
  - { id: mw, title: ResponseProcessingMiddleware }
  - { id: host, title: HtmlResponseRewritingProcessor }
  - { id: doc, title: AngleSharp document, kind: db }
messages:
  - { from: req, to: mw, label: response body captured }
  - { from: mw, to: host, label: run IResponseProcessors in Order }
  - { from: host, to: host, label: PreParse (raw string) }
  - { section: One AngleSharp pass, accent: info }
  - { from: host, to: doc, label: parse (once) }
  - { from: host, to: doc, label: N rewriters mutate }
  - { from: doc, to: host, label: serialize (once), reply: true }
  - { section: Back to the socket }
  - { from: host, to: mw, label: rewritten body, reply: true }
  - { from: mw, to: req, label: flush, reply: true }
```

### Choosing between them

The choice follows one question: does the change depend on HTML structure? If it selects elements, reads attributes, or needs to know it is inside `<head>` or `<main>`, write an `IHtmlResponseRewriter`. If it treats the body as text, or the response is CSS, XML, or JSON, write an `IResponseProcessor`.

Going the other way costs something in each direction. A string operation written as a rewriter forces a parse it does not need and lets the parser normalize markup the operation was content to leave alone. A DOM operation written as a processor parses and serializes on its own, once per processor, and cannot see the shared document the other rewriters are editing.

### Why the order matters

Six rewriters ship, and they run lowest `Order` first:

| `Order` | Rewriter | What it does |
|---|---|---|
| 10 | `XrefHtmlRewriter` | Resolves `<xref:uid>` tags and `href="xref:uid"` into canonical paths |
| 20 | `LocaleLinkHtmlRewriter` | Prefixes internal links with the active locale segment |
| 25 | `HeadCompositionHtmlRewriter` | Composes the `IHeadContributor` output into the head |
| 30 | `BaseUrlHtmlRewriter` | Prepends the deployment base URL and stamps `data-base-url` |
| 40 | `FallbackLangHtmlRewriter` | Marks links served from default-locale fallback |
| 60 | `WordBreakHtmlRewriter` | Inserts soft word breaks into long identifiers |

These integers are illustrative of the shipped chain, not a stable contract. What is guaranteed is the ordering *rule* the rest of this section explains — which rewriter must run before which — not the specific values, so a custom rewriter should pick an `Order` relative to the slot it needs rather than hard-code one of these. The <xref:reference.api.i-response-processor> reference carries the authoritative numbers.

The first four form a dependency chain because each produces the link shape the next consumes. `XrefHtmlRewriter` runs first so everything downstream sees real URLs rather than symbolic cross-reference handles. `LocaleLinkHtmlRewriter` runs after it because an unresolved `xref:uid` is not yet a path, and before base-URL rewriting so the locale segment ends up inside the base URL rather than outside it. `HeadCompositionHtmlRewriter` slots in between locale and base-URL rewriting so that any root-relative `href` a head contributor emits gets sub-path prefixed exactly as literal head markup would — the head subsystem explains this dependency from its own side. `BaseUrlHtmlRewriter` runs last of the four as the outermost transport layer: everyone upstream works with clean `/`-rooted paths and never has to strip a base URL before operating.

`FallbackLangHtmlRewriter` and `WordBreakHtmlRewriter` slot in afterward without joining that chain — they read the finished URLs but no later rewriter depends on their output.

For a rewriter of your own, the chain tells you where to sit. To see and emit clean root-relative paths — the usual case — run after xref resolution and before the base-URL rewriter, and your links are prefixed for you. To inspect the final URLs exactly as the browser will receive them, run after it.

## Further reading

- Reference: [Response processing interfaces](xref:reference.api.i-response-processor) — the member-by-member catalog of `IResponseProcessor`, `IHtmlResponseRewriter`, and the built-in rewriters.
- How-to: [Write a response processor](xref:how-to.response-pipeline.response-processor) — for touching the raw body.
- How-to: [Write an HTML rewriter](xref:how-to.response-pipeline.html-rewriter) — for working inside the shared DOM pass.
- Related explanation: [Dev mode and build mode share one code path](xref:explanation.core.dev-vs-build) — why the same processor chain runs against both live requests and the static-build crawler.
