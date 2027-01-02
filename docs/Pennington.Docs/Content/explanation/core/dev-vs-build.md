---
title: "Dev mode and build mode share one code path"
description: "Why the static build crawls the same ASP.NET app you run in development instead of using a second renderer, and what that means for your own middleware, endpoints, and startup code."
sectionLabel: "Core Architecture"
order: 3
tags: [build, architecture, static-site, invariants]
uid: explanation.core.dev-vs-build
---

Why doesn't Pennington have a separate offline build step — one that reads markdown and writes HTML without starting a web server — when `dotnet run -- build` boots the entire ASP.NET host first?

## Context

Most static site generators are built as compilers: read content files, transform them, write HTML. That shape is intuitive, and it was on the table for Pennington too. The problem with a separate publish renderer surfaces not at the first feature but at the second. Locale middleware runs in dev, so it needs a second implementation in the offline path; response processors run in dev, so they need it too; Blazor SSR for islands, the xref rewriter, the CSS discovery pipeline — each one accrues a corresponding "also do this in build" edit. The two implementations then diverge over time, invisibly, until a feature that works in development produces different output in publish.

Pennington keeps one host. Dev mode is that host serving requests over Kestrel; build mode is a crawler that drives the same host's request pipeline in process. There is exactly one ASP.NET pipeline, and the static build is a consumer of it. The rest of this page works through what that buys.

```beck
type: architecture
meta: { direction: TB }
nodes:
  - { id: browser, title: Browser, kind: user }
  - { id: kestrel, title: Kestrel, subtitle: "dev serve" }
  - { id: crawler, title: Build crawler, subtitle: "in-process TestServer" }
  - { id: pipeline, title: ASP.NET request pipeline, subtitle: "middleware · response processors · renderers", accent: primary }
  - { id: output, title: Output directory, kind: db }
edges:
  - { from: browser, to: kestrel, label: HTTP, arrow: both }
  - { from: kestrel, to: pipeline }
  - { from: crawler, to: pipeline, label: in-process }
  - { from: pipeline, to: output, label: build writes HTML }
flow:
  repeatDelay: 2
  steps:
    - narrate: "Dev serve: one request, one render"
    - packet: { from: browser, to: kestrel, label: GET /foo }
    - packet: { from: kestrel, to: pipeline }
    - working: { node: pipeline }
    - wait: 0.6
    - idle: { node: pipeline }
    - packet: { from: pipeline, to: kestrel, color: success }
    - packet: { from: kestrel, to: browser, color: success, label: HTML }
    - narrate: "The response goes back to the browser — nothing touches the output directory"
    - wait: 0.5
    - narrate: "Build: the crawler fires every discovered URL through the same pipeline"
    - working: { node: pipeline }
    - burst: { from: crawler, to: pipeline, count: 5, stagger: 0.15 }
    - burst: { from: pipeline, to: output, count: 5, stagger: 0.15, color: success }
    - idle: { node: pipeline }
```

## How it works

### Dev serve: the ASP.NET host is the renderer

With no `build` argument, `dotnet run` starts the app on Kestrel like any other ASP.NET host. Every request that lands at `localhost:5000` flows through the full middleware stack: locale routing, markdown rendering, Razor components, and the response-processing stage that resolves links and composes the head.

Nothing in this path is marked "dev-only." The diagnostic overlay and live-reload script injection are response processors ordered behind environment gates — not separate code paths. The renderer behind `localhost:5000` is the same renderer the build uses.

### Build mode: a crawler driving the same pipeline

When the first argument is `build`, Pennington swaps Kestrel for an in-memory test server and starts the same app without binding a port or prompting for a dev certificate. The crawler dispatches requests straight into the request pipeline Kestrel would have invoked — there is no network round trip, but every request runs the full pipeline.

URL discovery comes from two sources. Every registered `IContentService` exposes `DiscoverAsync`, which returns the set of content routes it knows about. The live `EndpointDataSource` covers `MapGet` handlers — `/styles.css`, `/sitemap.xml`, the per-locale `/search/{locale}/...` artifacts, and anything else the host has wired up explicitly. Each response is written to `OutputOptions.OutputDirectory` using the route's `OutputFile` mapping.

The 404 page is a small special case: the crawler fetches a URL that no route matches, so the catch-all fallback fires and its output is written as `404.html`. The mechanism remains a GET against the same pipeline.

### What the shared pipeline means for your site

Because the build drives requests through the same pipeline, dev and build cannot drift apart. The pipeline that produced `localhost:5000/foo` is the pipeline that produced `output/foo/index.html`. A feature that works in dev works in build, and one that breaks in build would have broken in dev first.

The same fact has practical consequences for code you add to the host:

- **Your middleware and response processors run in the build.** Anything registered in `Program.cs` sees every crawled request, so a custom rewriter or header applies to the published HTML with no build-specific wiring.
- **Your `MapGet` endpoints become files.** The crawler requests the host's mapped GET endpoints alongside the content routes, which is how `/styles.css` and `/sitemap.xml` reach the output directory — and how a JSON route or generated feed of your own does too.
- **Pages are fetched before endpoints.** Content pages are requested first and mapped endpoints last, so an endpoint whose output depends on what was rendered — the stylesheet, which contains only the classes the pages used — sees the whole site.
- **The app has to start.** A build is a real host startup. Configuration, secrets, or services the app needs in order to boot are needed in CI as well; anything that should not run during a one-shot build has to be gated on the run mode.

### Why not a separate renderer?

The alternative — a pure in-process renderer that drives Markdig directly, writes files, skips the request pipeline entirely — is faster for small sites and simpler to maintain if the feature set never grows. The tradeoff is that every capability built on top of ASP.NET would have to be reimplemented for the offline path. Each new feature becomes two edits and two chances for the implementations to diverge.

Build mode does add a fixed cost per page — routing and the middleware stack run on every URL rather than being bypassed — but with no socket round-trip that cost is a thin slice of each page's render time and stays flat as the site grows. Each URL is rendered once, and the search index and llms.txt are derived from that same render rather than from extra passes. The cost of maintaining a second renderer, by contrast, grows with every feature added. Pennington accepts the per-request overhead to avoid it.

## Further reading

- Reference: [Build report fields](xref:reference.api.build-report)
- Reference: [CLI and build arguments](xref:reference.host.cli)
- How-to: [Build a static site](xref:how-to.deployment.static-build)
- How-to: [Host under a sub-path (base URL)](xref:how-to.deployment.base-url)
