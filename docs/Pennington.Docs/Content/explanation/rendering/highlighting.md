---
title: "The syntax-highlighting cascade"
description: "How a code fence finds its highlighter — a priority-ordered chain with a plain-text fallback — and how a grammar or highlighter of your own slots into it."
uid: explanation.rendering.highlighting
order: 2
sectionLabel: "Rendering and Theming"
tags: [highlighting, textmate, cascade]
---

Every fenced code block is handed to a chain of highlighters, and the first one that claims the fence's language wins. Most sites never notice: the built-in chain covers roughly eighty languages. This page explains how the chain decides, what happens to a language nothing claims, and where a grammar or highlighter of your own fits — which is the reason the design is a chain and not a single parser.

## Why a chain

Pennington renders code in very different shapes: shell sessions that want command-and-flag styling but no formal grammar, and mainstream languages that need real tokenization. A single-parser design forces one of those shapes to lose — a TextMate-only build styles a bash command no differently from its flags. So every shape is a highlighter, the one that cares most about a given language wins, and a plain-text fallback catches anything no highlighter claims.

## How it works

### The priority chain

The cascade is specificity-ordered, not quality-ordered. Shell wins over TextMate for bash not because it produces better HTML in the abstract, but because it knows the one thing worth styling in a command fence — the command itself versus its flags. Priority encodes "which highlighter cares most about this language," not "which highlighter is best."

`HighlightingService` takes every registered `ICodeHighlighter` at construction, sorts once by descending `Priority`, and for each code block walks that list checking whether the language is supported (or the highlighter declared `"*"` as a catch-all). The first hit wins. The shipped chain is a 50/75 ladder: `TextMateHighlighter` at 50 with `"*"` so it claims any language it can find a grammar for, and `ShellHighlighter` at 75 for `bash`/`shell`/`sh` specifically. Those two integers are illustrative of the shipped chain, not a stable contract — a custom highlighter should pick a priority *relative* to whatever currently handles its languages (above 50 to beat TextMate's catch-all, above 75 to displace shell), not hard-code `76`. The stable guarantee is the ordering rule, not the literal numbers.

When nothing claims a language, the code is rendered as plain, HTML-encoded text and a once-per-language `Info` diagnostic is recorded, so an author notices a missing grammar without the build failing. A typo in a fence tag or an obscure language never breaks a page. The fallback sits outside the priority chain, so a misconfigured priority cannot displace it.

Registration order never matters — priority is the only tiebreaker. A highlighter is three members: the languages it supports, its priority, and the `Highlight(code, language)` method. See <xref:reference.api.i-code-highlighter> for the interface.

### Why TextMateSharp

Most of the chain — every language except the shell family (`bash`, `shell`, `sh`) — runs through `TextMateHighlighter`, which loads TextMate grammars through TextMateSharp and tokenizes line by line. TextMate grammars are the same regex-state-machine format VS Code uses for its default highlighting, which gives Pennington roughly eighty mainstream languages in a single dependency, without compiling a parser, without building an AST, and without pulling a language service per language. The highlighter keeps a scope-to-hljs-class mapping table so the emitted HTML uses the familiar `hljs-keyword` / `hljs-string` / `hljs-type` class names, meaning the same CSS theme highlights Python, Rust, Go, and JSON uniformly.

The cost is real: a TextMate grammar is a regex state machine, so it does not know that `Foo` on line 40 refers to the `class Foo` on line 2. That ceiling is exactly what the chain lets a more capable highlighter rise above for the one language that needs it.

Because TextMate claims any language it has a grammar for, adding a language is usually a matter of adding a grammar, not writing a highlighter. `HighlightingOptions.AddTextMateGrammar` registers a grammar's JSON under a fence tag, and the same highlighter and the same `hljs-*` classes pick it up — so a language the defaults do not cover, or a DSL of your own, is themed like everything else.

### Slotting in a higher-priority highlighter

The cascade is the extension mechanism. A highlighter that wants to claim a language TextMate already handles — say a semantic C# highlighter that can tell a type name apart from a method name, resolve generic arguments, and annotate references to types in other files — registers at a priority above 50 for `csharp`/`cs`/`c#`. When it is present, the only change to the cascade is that C# rises from "TextMate handles it" to "the new highlighter handles it"; every other language keeps its previous highlighter.

A higher-priority highlighter is purely additive — declare the languages, pick a priority that beats whatever currently handles them, register. Reach for one only when a grammar cannot express what you need; for a new language, a TextMate grammar is the smaller job.

## Further reading

- Reference: [Highlighting interfaces](xref:reference.api.i-code-highlighter) — `ICodeHighlighter`, `HighlightingService`, `TextMateLanguageRegistry`, and `ICodeBlockPreprocessor` with full member tables.
- How-to: [Add a custom syntax highlighter](xref:how-to.markdown-pipeline.custom-highlighter) — the step-by-step for registering a TextMate grammar via `HighlightingOptions.AddTextMateGrammar`, or implementing `ICodeHighlighter`, picking a priority, and registering via `HighlightingOptions.AddHighlighter`.
- External: [TextMateSharp](https://github.com/danipen/TextMateSharp) — the upstream library that provides the grammar corpus; authoring new grammars follows its documentation, not Pennington's.
