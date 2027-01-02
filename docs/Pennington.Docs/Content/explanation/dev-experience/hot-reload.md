---
title: "Hot reload and file watching"
description: "Why content edits reload the browser without restarting the app, how that relates to dotnet watch, and how a service of your own joins the reload cycle."
sectionLabel: "Developer Experience"
order: 1
tags: [live-reload, file-watching, dev-loop, websockets]
uid: explanation.dev-experience.hot-reload
---

Save a markdown file while the site is running and the browser refreshes with the change, without the app restarting. This page explains what is happening, how it relates to `dotnet watch`, and how a service of your own — one that caches something derived from content — takes part.

Content files — markdown, front matter, images, `_meta.yml`, data files — are not part of the .NET compilation, so the tools that watch compiled code do not see them. Restarting the host for every typo would also throw away the in-memory caches that make the second request fast. Pennington instead watches content in process: services that derive state from content drop and rebuild it on change, and the browser is told to reload over a WebSocket.

## How it works

The mechanism is a single chain: files change, cached services drop their state, a debounce window elapses, and the browser reloads.

```beck
type: sequence
participants:
  - { id: files, title: Content files, kind: db }
  - { id: watcher, title: FileWatcher }
  - { id: service, title: IFileWatchAware service, subtitle: "nav builder · xref map · search index" }
  - { id: reload, title: LiveReloadServer }
  - { id: browser, title: Browser, kind: user }
messages:
  - { from: files, to: watcher, label: change, note: "A save, create, delete, or rename lands in a watched ContentPath" }
  - { from: watcher, to: service, label: OnFileChanged }
  - { from: service, to: watcher, label: Recreate, reply: true, note: "The stale instance is dropped; the next request rebuilds it through normal constructor injection" }
  - { from: watcher, to: reload, label: notify }
  - { from: reload, to: reload, label: reset 300ms debounce, note: "Rapid saves keep resetting the timer — a burst of changes coalesces into one reload" }
  - { from: reload, to: browser, label: "reload · /__pennington/reload", kind: async, note: "One WebSocket broadcast after 300ms of quiet" }
```

### Watching content directories

A service tells the engine which directories to watch by declaring `WatchScopes` — the public contract through which every file-reactive service registers its content roots. Creates, deletes, and renames count as changes, not just edits in place, so a new markdown file or a deleted asset reloads the same way a save does.

### The `IFileWatchAware` contract

Several services build expensive lookup tables from disk on startup: link resolvers, cross-reference uid maps, search indexes, sitemaps, and blog content resolvers. They register through `AddFileWatched<T>`, which is constrained to types implementing `IFileWatchAware` — the single contract every file-reactive service shares. A service declares the directories it needs watched and an `OnFileChanged` method whose return value says how the change should be handled: `Ignore` it, report it `Refreshed` its own state, or ask to be `Recreate`d.

The services above return `Recreate`, so on the next request the stale instance is dropped — disposed if it implements `IDisposable` — and a fresh one is rebuilt through normal constructor injection. The approach is to discard and rebuild the whole instance rather than bust individual caches: no service needs to know when to flush itself, because the engine replaces the entire instance when the underlying content moves.

This is the extension point you reach for when your own service caches something derived from content files. The how-tos that lean on it: [write a custom content service](xref:how-to.content-services.custom-content-service), [publish a custom feed from a content service](xref:how-to.feeds.custom-feed), and [use a YAML or JSON data file in pages](xref:how-to.content-services.data-files).

### Debouncing and broadcasting over WebSocket

`LiveReloadServer` resets a 300ms debounce timer on every change notification, so it broadcasts a single reload only after 300ms of quiet — coalescing rapid saves (editor auto-save, multi-file renames) into one browser reload. It listens on the WebSocket endpoint `/__pennington/reload`, which is worth knowing if a reverse proxy or a Content-Security-Policy sits in front of the dev server and needs to allow the upgrade.

### Script injection and reconnection

`LiveReloadScriptProcessor` injects an inline script before the closing `</body>` that opens a WebSocket to `/__pennington/reload`, reloads when a reload message arrives, and reloads on reconnect so a host restart refreshes the browser without waiting for a file change.

### Nothing ships in the build

Live reload is switched off for any one-shot run — `build` and `diag` alike. The script is not injected and the WebSocket endpoint is not registered, so the static build writes clean HTML: there is no publish-time stripping step, no build configuration to set, and no dev-only flag to forget.

## Relation to `dotnet watch` and .NET Hot Reload

This is a different layer from .NET Hot Reload and `dotnet watch`, and the two are complementary. .NET Hot Reload patches running CLR code — your `.cs` and `.razor` source — and `dotnet watch` restarts or re-applies edits when compiled code changes. Pennington's watcher covers the half they don't: content files (`.md`, front matter, images, `_meta.yml`, data files) that never enter the compilation. Run the host under `dotnet watch` and you get both — code edits patched by the runtime, content edits reloaded by Pennington — without either stepping on the other.

## Disabling reload or tuning the debounce

In serve mode live reload is always on, and the 300ms debounce and reconnection behavior are fixed; there is no option to tune them or switch reload off while still serving. The single off-switch is build mode: a headless one-shot run (`build` or `diag`) gates the whole subsystem out, which is exactly what you want for published output. If you need a dev server with no reload at all, host the engine without `UsePennington`'s dev path rather than reaching for a flag.

## Further reading

- Reference: [DI and middleware extension methods](xref:reference.host.extensions)
- Reference: [Response processing interfaces](xref:reference.api.i-response-processor)
- Explanation: [The response-processing pipeline](xref:explanation.core.response-processing)
- Explanation: [Dev mode and build mode share one code path](xref:explanation.core.dev-vs-build)
