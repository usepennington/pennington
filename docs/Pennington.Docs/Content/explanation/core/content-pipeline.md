---
title: "How a page moves through the content pipeline"
description: "The four stages every page passes through, where your own content service, parser, or renderer plugs in, and why one broken page becomes a build-report entry instead of a failed build."
uid: explanation.core.content-pipeline
order: 1
sectionLabel: "Core Architecture"
tags: [pipeline, unions, architecture, content-source]
---

Every page on a Pennington site — a markdown file, a Razor page, a redirect, a row from a remote API — passes through the same pipeline. You can run a site for a long time without thinking about it. It starts to matter in three situations: a build report names a page that failed, you write your own content service or content format, or your own code needs to branch on what kind of item it was handed.

## The stages

A page is discovered, parsed, and rendered, and each stage knows different things about it. A discovered page has a route and a source, but no front matter yet. A parsed page has typed front matter and its text, but no HTML. A rendered page has HTML and a heading outline, ready to serve or write to disk.

Pennington models that as a `ContentItem` with four cases — `DiscoveredItem`, `ParsedItem`, `RenderedItem`, and `FailedItem` — and each stage replaces the case it receives with the next one. A case carries only the fields that exist at its stage, so code cannot read the HTML of a page that has not been rendered: it has to match on `RenderedItem` first. The one thing every case shares is `Route`, because every item, even a failed one, belongs to a URL.

```beck
type: sequence
participants:
  - { id: pipeline, title: ContentPipeline }
  - { id: parser, title: IContentParser }
  - { id: renderer, title: IContentRenderer }
  - { id: generate, title: GenerateAsync, subtitle: "output · build report", kind: db }
messages:
  - { section: One item succeeds, accent: info }
  - { from: pipeline, to: parser, label: DiscoveredItem, note: "ParseAsync hands each discovered item to the parser" }
  - { from: parser, to: pipeline, label: ParsedItem, reply: true, note: "The case is replaced, not mutated — front matter and text take the source's place" }
  - { from: pipeline, to: renderer, label: ParsedItem }
  - { from: renderer, to: pipeline, label: RenderedItem, reply: true }
  - { from: pipeline, to: generate, label: RenderedItem, color: success, note: "The HTML and outline are written to disk" }
  - { section: Another item fails to parse, accent: danger }
  - { from: pipeline, to: parser, label: DiscoveredItem }
  - { from: parser, to: pipeline, label: FailedItem, reply: true, color: danger, note: "The parser throws; the pipeline turns the exception into a data case" }
  - { from: pipeline, to: generate, label: FailedItem, color: danger, note: "The failed item rides the same stream — it becomes a build-report entry, not a crash" }
```

## Where your code plugs in

Each stage has one extension point, and they are independent — replacing one does not mean replacing the others.

- **Discovery** belongs to `IContentService`. A content service reports the routes it knows about and where each one comes from. To put pages on the site that do not live in a markdown folder, write one: <xref:how-to.content-services.custom-content-service>.
- **Parsing** belongs to `IContentParser`, which turns a discovered item's raw content into front matter and text.
- **Rendering** belongs to `IContentRenderer`, which turns parsed text into HTML and an outline.

Parsers and renderers are selected by format, so a new file format is a parser and a renderer registered under a new format key; discovery, routing, navigation, and search come along unchanged. <xref:how-to.content-services.custom-content-format> walks through that with Cooklang recipes.

## A broken page is a report entry, not a crash

When a parser or renderer throws, the pipeline catches the exception at the stage boundary and replaces the item with a `FailedItem` carrying the route and a `ContentError`. From there the failed item travels the same stream as the successful ones, and later stages pass it along untouched.

```csharp:symbol
src/Pennington/Pipeline/ContentItem.cs > FailedItem
```

What this buys you is a build that finishes. One markdown file with malformed front matter does not stop the other four hundred pages from rendering; it shows up as a named entry in the build report, with the route and the error, next to any broken links and unresolved xrefs from the same run. A parser or renderer you write gets the same treatment for free — throw, and the pipeline does the reporting.

## Where an item came from

A `DiscoveredItem` pairs its route with a `ContentSource` that records the page's origin. A custom content service picks one of five cases for each route it reports, and the choice decides how the page is produced and where it shows up:

| Case | Carries | How the page is produced | In `sitemap.xml` |
|---|---|---|---|
| `FileSource` | A file path and a format key (`"markdown"`, `"cook"`, …) | Parsed and rendered by the parser and renderer registered for that format | Yes |
| `RazorPageSource` | A Razor component type | Rendered by the component | Yes |
| `EndpointSource` | Nothing | A sibling `MapGet` endpoint returns the response; the pipeline skips parsing | Yes, when the output is an HTML page |
| `RedirectSource` | A target URL | No body — the old URL forwards to the target | No |
| `LlmsOnlySource` | A file path | Never rendered as HTML; feeds `llms.txt` and the page's Markdown twin | No |

The sitemap column follows one rule: a route is listed when it has a canonical HTML page to advertise. A redirect has no body and an llms-only page has no HTML, so both stay out. `EndpointSource` looks like it should join them but does not — a custom content service's pages or an `AddTaxonomy` term page are real HTML at a stable URL, which is exactly what a sitemap is for. Endpoints that emit something other than `.html`, such as a JSON route or a generated feed, are dropped by their output extension.

The source matters only during discovery and parsing. Once an item is parsed, the renderer works against front matter and text and never asks where they came from.

## Reading a case in your own code

`ContentItem` and `ContentSource` are C# unions. Code that receives one reads the case through `.Value` and pattern-matches on the result — `item.Value switch { ParsedItem p => … }`, or `discovered.Source.Value is RedirectSource`. That read compiles on both target frameworks Pennington ships for.

A project that targets `net11.0` can also switch over the union directly, and the compiler then checks the switch covers every case. <xref:explanation.positioning.sdk-and-the-union-shim> covers which SDK each form needs and when the upgrade is worth it.

## Further reading

- Reference: [Content pipeline interfaces](xref:reference.api.i-content-service) — `IContentService`, `IContentParser`, `IContentRenderer`, and every case record with its members.
- How-to: [Implement a custom `IContentService`](xref:how-to.content-services.custom-content-service) — plug a new source into the discovery stage.
- How-to: [Add a custom content format](xref:how-to.content-services.custom-content-format) — a parser and renderer for a non-markdown file type.
- How-to: [Sitemap configuration](xref:how-to.feeds.sitemap)
