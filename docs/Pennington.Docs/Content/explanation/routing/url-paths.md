---
title: "URL paths and content routes"
description: "What UrlPath, FilePath, and ContentRoute are for, why a route keeps its canonical URL separate from its output file, and the one rule that keeps links correct under locales and sub-path deployments."
uid: explanation.routing.url-paths
order: 1
sectionLabel: "Routing and Navigation"
tags: [routing, value-types, urls, canonical]
---

Authoring markdown never requires touching a `UrlPath` or a `ContentRoute`. You meet them when you extend the engine — a custom content service that reports routes, an HTML rewriter that edits links, a feed that lists pages. This page explains what the types are for and the rule they exist to protect: write root-relative canonical paths, and let the engine add everything else.

## Paths are typed, not strings

The hard bugs in a content engine cluster at the points where one kind of path turns into another: a URL becomes a file path, a locale prefix is applied, a base URL is prepended, a sitemap entry is assembled. When every path is a `string`, nothing in a method signature says whether it expects a leading slash, a trailing slash, a `.html` extension, or a base URL already folded in, and the wrong shape passes through silently until it surfaces somewhere unrelated.

Pennington uses two small value types instead. `UrlPath` is a logical address; `FilePath` is a location on disk. Both convert implicitly from `string`, so call sites stay readable, but a parameter typed `UrlPath` says what it means and the two are not interchangeable.

The parts worth knowing as a consumer:

- **The `/` operator composes paths.** It trims the trailing slash from the left side and the leading slash from the right before joining, so `basePath / "guides" / slug` never produces a doubled or missing slash.
- **`UrlPath.Matches` compares the way a web server does.** `/foo/`, `/foo`, and `/foo/index.html` are the same directory page. Use it instead of string equality when checking whether a link or the current request points at a route.
- **Normalization has names.** `EnsureLeadingSlash`, `EnsureTrailingSlash`, and their `Remove…` counterparts replace ad-hoc `TrimEnd('/')` calls.

## A route has two identities

Every page has two addresses that look similar and are not the same. The canonical path is the URL a reader bookmarks, the one cross-references resolve to and the sitemap lists. The output file is where the static build writes the HTML. For a page served at `/docs/getting-started/`, the canonical path is `/docs/getting-started/` and the output file is `docs/getting-started/index.html`.

`ContentRoute` carries both, along with the source file (absent for routes with no backing file), the locale the route serves, and whether it is a default-locale fallback for a missing translation. Keeping the two addresses as separate fields is what stops on-disk paths from leaking into sitemaps and `/index.html` from leaking into links: anything that generates a link reads the canonical path, and only the build reads the output file.

A custom content service does not compute either by hand. `ContentRouteFactory` builds a route from a URL and derives the output file for you; the [custom content service how-to](xref:how-to.content-services.custom-content-service) shows which factory method fits which case.

## Write canonical paths; let the rewriters do the rest

A canonical path is always root-relative and carries neither a locale prefix nor the deployment base URL. Those are added later, as the response is written, by the HTML rewriters in [the response-processing pipeline](xref:explanation.core.response-processing): one prefixes the active locale, another prepends the base URL.

That layering gives extension code a simple rule. Emit `/guides/intro/` — in a component, a head contributor, a rewriter, a generated page — and the same code is correct on the default locale, under `/fr/`, and when the site is deployed to `https://example.com/docs/`. Code that prepends the base URL itself gets it applied twice.

The exception is output that leaves the site. A feed entry or a structured-data block needs a fully qualified URL, and no rewriter runs over XML or JSON. For those, `ContentRoute.AbsoluteUrl` composes the absolute form explicitly from the site's canonical base.

## Further reading

- Reference: [Routing types](xref:reference.api.content-route) — the full member surface of `UrlPath`, `FilePath`, and `ContentRoute`.
- How-to: [Host under a sub-path (base URL)](xref:how-to.deployment.base-url)
- Explanation: [The response-processing pipeline](xref:explanation.core.response-processing) — the rewriter chain that layers locale and base URL onto canonical paths.
