---
title: "H2-02: UI seams with WPF implementations"
tags:
  - work-item
  - h2
area: work-items
status: active
contentType: Reference
---

# H2-02: UI seams with WPF implementations

Work item of milestone `H2` in [h2-work-items](h2-work-items.md), from the deliverables of [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md). Roadmap entry V10 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Dispatcher (with concurrent background-mutation tests for the queued default), notification sink, prompt, file and folder dialog seam, and split dialog request (interactive setup dialogs fail headless, operational status views no-op), each with a default and a WPF implementation (no `CommandManager` refresh seam per explicit CD10)

## Complete when

1. A search of the 3 foundation projects finds no direct dispatcher call and no `Application.Current`
2. Each default has a test in the headless suite, including concurrent background-mutation tests for `IUiDispatcher` and tests showing interactive setup dialogs fail while operational status views no-op
3. In the WPF application notifications appear, file dialogs work and message boxes work, shown by the UI smoke suite of [ui-smoke-tests](../../headless-core/03-target-design/ui-smoke-tests.md), and by a recorded manual check for what the suite has no flow for

## Does not count as complete

- A default that throws unexpectedly (only interactive setup dialogs fail when headless; operational status views, dispatcher, file dialog, notification sink and prompt do not)
- `Application.Current` reached through reflection or a string type name

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
3. none
