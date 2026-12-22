---
title: "H5-05: Headless service composition above NINA.Plugin"
tags:
  - work-item
  - h5
area: work-items
status: active
contentType: Reference
---

# H5-05: Headless service composition above NINA.Plugin

Work item of milestone `H5` in [h5-work-items](h5-work-items.md), from the deliverables of [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md) and completed in [h7-plugin-system](../../headless-core/04-milestones/h7-plugin-system.md). Roadmap entry V53b in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Full headless composition (`NINA.Composition`, working name) above `NINA.Plugin` per revised decision HD17, avoiding circular references from `NINA.Application` to `NINA.Sequencer` and `NINA.Plugin`, called by both `NINA/Utility/IoCBindings.cs` and the Linux simulated-sequence test

## Complete when

1. Both `NINA/Utility/IoCBindings.cs` and the Linux simulated-sequence test call the shared headless composition layer above `NINA.Plugin`
2. The Linux test resolves the full headless service graph (including sequencer and plugin loader) without the Windows executable project

## Does not count as complete

- A second headless registration list maintained in the headless test project
- A service in the shared extension replaced by a test double that the application does not use

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
