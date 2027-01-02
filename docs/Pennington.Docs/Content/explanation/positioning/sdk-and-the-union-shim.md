---
title: "Which .NET SDK a Pennington site needs"
description: "Why the published packages need only the .NET 10 SDK even though Pennington is written in C# 15, and what targeting .NET 11 adds for people who extend the pipeline."
uid: explanation.positioning.sdk-and-the-union-shim
order: 2
sectionLabel: "Positioning"
tags: [sdk, dotnet, unions, shim, pipeline]
---

Pennington's source is written in C# 15 — it uses the `union` keyword for its pipeline types. A reasonable question follows: does building a site on Pennington need the C# 15 compiler and the .NET 11 SDK? For the published packages, no. The .NET 10 SDK is enough.

## What a site needs

Every consumer path — the DocSite template, the BlogSite template, and a host wired directly on `AddPennington` — builds against the .NET 10 SDK. The project file needs nothing more than `<TargetFramework>net10.0</TargetFramework>`; there is no `<LangVersion>` to set.

The reason is that a consumer never writes the `union` keyword. Pennington's pipeline types — `ContentItem`, `ContentSource`, and the rest — are unions, but you only ever *call* methods that return them and read the case through `.Value`. Reading `.Value` is ordinary C# that compiles on .NET 10 unchanged. The [first-site tutorial](xref:tutorials.getting-started.first-site) wires a host this way, on plain `net10.0`.

Underneath, the packages multi-target `net10.0` and `net11.0`. The `net11.0` build uses the real `union` keyword; the `net10.0` build substitutes a hand-written struct with the same cases and the same `.Value` member, so the API looks identical from either target. NuGet hands a `net10.0` project the `net10.0` build, and the .NET 11 SDK never enters the picture. The only place that SDK is required is building Pennington itself from source.

## What targeting .NET 11 adds

Opting into the .NET 11 SDK and targeting `net11.0` changes one thing, and it matters to one audience: people extending the pipeline. When you branch on the `ContentItem` or `ContentSource` cases in your own code, the `net11.0` build lets you switch over the union directly, and the compiler enforces exhaustiveness — a `switch` that stops covering every case becomes a compile error that points at exactly the code a new case broke. On `net10.0` you read the case through `.Value` and switch over that instead — `item.Value switch { ParsedItem p => … }` — which compiles cleanly but gives up the exhaustiveness check. Reading `.Value` works on both targets, which is why the templates and examples use it.

Opting in is two concrete changes. Install the .NET 11 SDK, then move the project's `<TargetFramework>` from `net10.0` to `net11.0`. C# 15 is the default language version for `net11.0`, so there is no `<LangVersion>` to set. Nothing about a host's content, layout, or wiring changes.

That compiler check is the whole of the upgrade. It is invisible to anyone who is not extending the pipeline, which is why the templates and tutorials assume .NET 10. For a pipeline author the tradeoff — a newer SDK and target framework in exchange for a compiler guarantee — is the one worth weighing; <xref:explanation.core.content-pipeline> describes the cases you would be switching over, and <xref:how-to.content-services.custom-content-service> is the extension recipe.

## Further reading

- Explanation: [How a page moves through the content pipeline](xref:explanation.core.content-pipeline) — the pipeline unions and their cases.
- Tutorial: [Create your first Pennington site](xref:tutorials.getting-started.first-site) — a consumer host wired on .NET 10.
