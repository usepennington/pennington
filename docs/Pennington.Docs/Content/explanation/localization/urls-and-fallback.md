---
title: "Locale-aware URLs and content fallback"
description: "Why Pennington treats the URL path prefix as the authoritative locale signal, what a reader sees when a translation is missing, and why fallback pages stay out of other locales' search results."
uid: explanation.localization.urls-and-fallback
order: 1
sectionLabel: "Localization"
tags: [localization, routing, fallback, search]
---

When a reader hits `/fr/guides/intro`, how does Pennington know which language to serve, which markdown file to load, and what to do if `guides/intro.md` only exists in English?

## Why the URL is the locale signal

A multilingual site has to pick a locale signal early enough that routing, content resolution, link rewriting, and the search index all agree on it. The obvious candidate is the browser's `Accept-Language` header, but that signal is noisy: users travel, share links, and sit behind corporate proxies, and a locale chosen from a header cannot be bookmarked, cached by a CDN, or indexed distinctly by search engines.

Pennington uses the URL instead. The path prefix (`/fr/…`, `/es/…`) is the single source of truth, and the default locale owns the unprefixed root. `Accept-Language` is never consulted, so the same link produces the same page for everyone who clicks it, and a static host can serve every locale with no negotiation logic at all.

## How it works

### One page definition serves every locale

The locale middleware reads the first path segment, records the locale for the request, and then removes the prefix from the path before routing runs. Everything downstream sees `/guides/intro` rather than `/fr/guides/intro`, which means a single `@page "/guides/intro"` Razor page serves every locale without duplication. The request culture is derived from the same prefix, so localized strings and date formatting agree with the URL.

Links work the same way in reverse. Content and components emit unprefixed links, and the locale rewriter adds the active prefix as the response is written, so a French page's internal links stay in French without the author writing `/fr/` anywhere.

### Fallback: the default locale stands in

Translation coverage is rarely complete, so "what happens when `/fr/guides/intro` has no French source?" needs a principled answer. Pennington's answer is that the default-locale page is served at the French URL. The address bar keeps `/fr/guides/intro` — there is no redirect — the body is the default-locale content, and the page is flagged as a fallback so the layout can show a "this page has not been translated yet" notice through `FallbackNotice`.

For markdown content the fallback routes are known up front: at startup, each default-locale file registers a route at every locale prefix that lacks its own copy, with `ContentRoute.IsFallback` set. Those fallback pages are real routes, so a static build writes them to disk like any other page. A custom content service that reports only default-locale routes still degrades gracefully: when a prefixed URL matches nothing, DocSite retries the unprefixed path and marks the result as a fallback.

There is exactly one fallback step. A missing `/es/guides/intro` falls through to the unprefixed default-locale source, not to `/fr/guides/intro`. There is no cascade across non-default locales, no per-locale fallback chain, and no "similar language" matcher. The reason is that a cascade hides coverage gaps: readers see a page in a language they did not request and cannot tell why, and translators cannot tell which pages still need work because every miss silently inherits from a neighbor. A single step keeps the rule easy to reason about and makes missing translations easy to find — the [translation audit](xref:how-to.discovery.audit-translations) reports them directly.

The default locale is not a special setting, either. It is the locale that owns the unprefixed URL space: content at `Content/guides/intro.md` is default-locale content by virtue of sitting outside every locale subdirectory. Fallback is a consequence of that layout, not a separate "fallback locale" option to configure.

### Per-locale search indices

The search index is split per locale — a query typed into the Spanish UI ranks against Spanish content, not a mixed-language pool — and <xref:explanation.discovery.search> covers how that split is built and served. What belongs here is how the split interacts with fallback.

A page that exists only in the default locale appears once, in the default-locale index. Fallback happens when a page renders; it does not add that page to other locales' indices. That asymmetry is deliberate. When a French reader searches for a term that only exists in English content, the right answer is "no results in French" rather than silently returning English hits the reader cannot read. The same per-locale split applies to sitemap construction and `hreflang` alternate-language tags, so search, sitemap, and alternates report the same set of pages for each locale.

## Further reading

- Reference: [`LocalizationOptions`](xref:reference.api.localization-options) — `DefaultLocale`, `AddLocale`, and the URL helpers that back this mechanism.
- How-to: [Enable multiple locales](xref:how-to.discovery.localization) — the recipe for populating `LocalizationOptions`, organizing content subdirectories, and wiring `UseLocaleRouting`.
- External: [W3C — Language tags in HTML and XML](https://www.w3.org/International/articles/language-tags/) — background on BCP 47 locale codes, which the URL prefix scheme surfaces one-to-one.
