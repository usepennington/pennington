---
title: "The front-matter capability system"
description: "What a front-matter record gets for free from IFrontMatter, which features it opts into by implementing a capability interface, and how to decide what a custom record should declare."
uid: explanation.core.front-matter-capabilities
order: 4
sectionLabel: "Core Architecture"
tags: [front-matter, capabilities, design, interfaces]
---

Front matter in Pennington is typed: the YAML block at the top of a page is parsed into a C# record. Most sites use the record their template ships — `DocSiteFrontMatter` or `BlogSiteFrontMatter` — and never look further. This page is for the point where you write your own record, or wonder why a key such as `order:` or `tags:` works on one kind of page and is ignored on another. The answer in both cases is the same split between what every page has and what a page type opts into.

## Universal versus selective

A content engine asks a lot of questions about each page. Is it a draft? Does it belong in search? In the LLM index? Does it carry a cross-reference uid, a description, or a date? These apply to every page, even when the answer is trivially "no." A smaller set — does it have tags? does it take part in ordered navigation? is it a redirect? — applies only to some content types.

The universal questions live on `IFrontMatter` itself, with defaults, so every record answers them without opting in. The selective ones live on separate capability interfaces, and a record that does not implement one does not get the feature.

## How it works

### `IFrontMatter`: universal capabilities with defaults

`IFrontMatter` has one abstract member (`Title`) and seven default-implemented ones. Every front-matter record inherits `IsDraft => false`, `Search => true`, `Llms => true`, `SearchOnly => false`, `Uid => null`, `Description => null`, and `Date => null` without declaring them.

```csharp:symbol
src/Pennington/FrontMatter/IFrontMatter.cs > IFrontMatter
```

A minimal custom record is therefore one required `Title` property. It is published, searchable, and included in llms.txt by default, and it becomes a draft, gains a uid, or carries a date the moment you declare the matching property — the YAML key binds to it and the engine starts honoring it.

### The capability interfaces

Tags, order, section labels, redirects, and Standard Site document keys live on separate interfaces because not every content type has them: a blog post has tags but no meaningful order among siblings, and a doc page has an order but no syndication key. Folding these into `IFrontMatter` would force every record to carry empty tag arrays and meaningless sort keys.

```csharp:symbol
src/Pennington/FrontMatter/Capabilities.cs > IOrderable
```

The engine looks for the interface, not for a sentinel value. A record either implements `IOrderable` and takes part in ordered navigation, or it does not. The practical consequence for a custom record: declaring an `Order` property is not enough — without the interface, the `order:` key in your YAML is parsed and then ignored. The same applies to `ITaggable` (tag cloud participation), `ISectionable` (section-label breadcrumbs), `IRedirectable` (redirect-stub semantics), and `IStandardSiteDocument` (the AT Protocol record key for Standard Site syndication).

The whole matrix fits in one view. The two shipped records implement different subsets — a doc page orders itself within its section, a blog post syndicates to Standard Site instead — and that difference is visible in the type declarations, not in runtime flags:

```beck
type: class
meta: { direction: TB, spacing: { rank: 64, node: 20 }  }
classes:
  - id: ifm
    name: IFrontMatter
    stereotype: interface
    accent: primary
    fields: ["Title: string", "IsDraft = false", "Search = true", "Llms = true", "SearchOnly = false", "Uid = null", "Description = null", "Date = null"]
  - { id: orderable, name: IOrderable, stereotype: interface, fields: ["Order: int"] }
  - { id: taggable, name: ITaggable, stereotype: interface, fields: ["Tags: string[]"] }
  - { id: sectionable, name: ISectionable, stereotype: interface, fields: ["SectionLabel: string?"] }
  - { id: redirectable, name: IRedirectable, stereotype: interface, fields: ["RedirectUrl: string?"] }
  - { id: standard, name: IStandardSiteDocument, stereotype: interface, fields: ["AtprotoRkey = null"] }
  - { id: doc, name: DocSiteFrontMatter, stereotype: record, accent: info, rank: -1 }
  - { id: blog, name: BlogSiteFrontMatter, stereotype: record, accent: info, rank: 1 }
relations:
  - { from: doc, to: ifm, kind: implements }
  - { from: doc, to: taggable, kind: implements }
  - { from: doc, to: sectionable, kind: implements }
  - { from: doc, to: orderable, kind: implements }
  - { from: doc, to: redirectable, kind: implements }
  - { from: blog, to: ifm, kind: implements }
  - { from: blog, to: taggable, kind: implements }
  - { from: blog, to: sectionable, kind: implements }
  - { from: blog, to: redirectable, kind: implements }
  - { from: blog, to: standard, kind: implements }
```

Both records also implement `IHasStructuredData`, which belongs to the JSON-LD subsystem rather than this capability system and is omitted here.

### Custom front-matter records

A custom record gives you typed access to extra keys (an `apiVersion` or `gitHubUrl` field becomes a strongly-typed property) plus the same set of capability interfaces to opt into. The defaults give what the shipped records would give; the custom record only declares what it adds. See <xref:how-to.pages.front-matter> for the recipe.

## Further reading

- Reference: [IFrontMatter and capability defaults](xref:reference.api.i-front-matter)
- Reference: [Front matter key reference](xref:reference.front-matter.keys)
- How-to: [Work with front matter](xref:how-to.pages.front-matter)
