---
title: "Why the sidebar mirrors your folders"
description: "Why Pennington derives the sidebar tree from folder structure and front-matter order instead of a hand-written nav file, and the ordering rules that follow from that choice."
uid: explanation.routing.navigation-tree
order: 2
sectionLabel: "Routing and Navigation"
tags: [navigation, routing, hierarchy]
---

A Pennington site has no navigation file. The sidebar is derived: folder structure supplies the tree, and front matter supplies the order and the labels. This page explains the rules behind that derivation, because they answer the questions that come up once a site has more than a handful of sections — why a folder appeared as a heading nobody declared, why a section jumped above its neighbor, and why two pages with the same `sectionLabel:` did not end up grouped together.

## Why there is no nav file

Some documentation tools require a hand-written `nav.yml` that names every section, sets every order, and assigns every label. The maintenance cost is real: the file drifts whenever authors move pages, and it duplicates information the filesystem already encodes.

Pennington treats the filesystem as the outline. Moving a file moves its sidebar entry; adding a folder adds a section. The tradeoff is that the sidebar cannot be arranged independently of the content tree — a page appears where its file lives. The settings that do exist are small and sit next to the content they affect: `order:` and `title:` in a page's front matter, and an optional `_meta.yml` sidecar in a folder.

## Folders become sections

Every page's URL path is also its position in the tree: `/how-to/deployment/github-pages` sits under `how-to`, then `deployment`. A folder does not need an `index.md` to appear. When a folder has pages but no index, the sidebar shows it as a collapsible heading that is not itself a link, titled from the folder name — `getting-started` becomes "Getting Started". Dropping markdown files into `how-to/deployment/` is enough to get a "Deployment" section.

When the folder does have an `index.md`, the section takes its title and order from that page. An area's own landing page is pinned to the top of that area's tree regardless of its `order:` value.

### `sectionLabel:` does not group pages

Grouping comes entirely from folders. The per-page `sectionLabel:` key controls only the label shown in breadcrumbs and prev/next links. Two files with `sectionLabel: "Advanced"` in different folders render under two different sidebar headings, each named after its own folder.

That is deliberate. Merging by label would let two unrelated folders collide under one heading, which reintroduces exactly the kind of cross-file coordination the folder-driven approach removes.

## How siblings are ordered

Pages at the same level sort by their `order:` value, then by title (case-insensitive) as a tiebreak.

Folders have no front matter, so by default a folder without an index page sorts by the smallest `order:` among its children — it sorts as if it were whichever of its pages would come first.

That default has an awkward consequence: sibling sections interleave by the smallest `order:` found anywhere inside each. If "Getting Started" contains a page with `order: 10` and "Deployment" contains a page with `order: 20`, Getting Started comes first. If someone later adds a page with `order: 5` to Deployment — because they want it first *within that section* — the whole Deployment group jumps above Getting Started. Sites that lean on the default end up inventing globally unique numbering schemes (`301010, 301020, 302010, …`) to keep folders stable.

The fix is a `_meta.yml` sidecar. A folder that declares its own `order: 1` is positioned by that value and no longer by its children, so each folder's pages can restart at `1` without disturbing where the folder lands in its parent. The sidecar can also override the folder's display title. The full schema and precedence rules are in <xref:reference.front-matter.folder-sidecar>; for a site of any size, giving every folder a sidecar is the setup that stays predictable.

## One tree from several content sources

The tree is built from every registered content source at once, not one source at a time. A Razor page and a markdown page that share a parent folder are sorted together as siblings, and if two sources report the same URL the sidebar shows it once. A custom content service that reports its pages into the table of contents gets sidebar entries under the same rules, with no extra navigation code.

## Locales get the same tree

Translated content lives under a locale folder (`Content/fr/…`), but the French sidebar is not nested under an `fr` heading. Before the tree is built, entries are filtered to the requested locale and the locale segment is removed, so every locale sees a tree of the same shape with the same ordering rules. Entries that are not tied to a locale appear in every locale's sidebar.

## Building your own sidebar

DocSite renders this tree for you. On a bare `AddPennington` host you ask `NavigationBuilder` for it and render it yourself: `BuildTreeAsync` takes the current path and returns an immutable tree in which the current page is marked `IsSelected` and each of its ancestors `IsExpanded`. One call therefore carries both the "where am I" highlight and the open or collapsed state of every folder. A folder-only heading and a real page are the same `NavigationTreeItem` type; the heading has an empty route, which is how a component tells a label from a link. The [navigation tutorial](xref:tutorials.getting-started.navigation) builds a sidebar this way.

## Further reading

- Reference: [Folder sidecar (`_meta.yml`)](xref:reference.front-matter.folder-sidecar) — the full schema and precedence rules for the folder-level overrides this page motivates.
- Reference: [Navigation components (`TableOfContentsNavigation`, `OutlineNavigation`)](xref:reference.ui.navigation) — the UI that renders the tree.
- Reference: [`NavigationTreeItem`](xref:reference.api.navigation-tree-item) and [`ContentTocItem`](xref:reference.api.content-toc-item) — the tree node and the per-page entry it is built from.
- How-to: [Customize the sidebar](xref:how-to.navigation.customize-sidebar) — the recipe that leans on the ordering rules this page explains.
- Tutorial: [Organize content with sections and areas](xref:tutorials.docsite.sections-and-areas) — the tutorial that introduces folder-driven grouping for new authors.
