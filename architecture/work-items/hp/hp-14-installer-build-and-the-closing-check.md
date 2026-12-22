---
title: "HP-14: Installer, build and the closing check"
tags:
  - work-item
  - hp
area: work-items
status: active
contentType: Reference
---

# HP-14: Installer, build and the closing check

Work item of the core driver plugin prework in [hp-work-items](hp-work-items.md), from the deliverables of [core-driver-plugins-in-3x](../../headless-core/04-milestones/core-driver-plugins-in-3x.md). Roadmap entry P21 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The installer ships the bundled folder, and the plugin projects copy the vendor binaries

## Complete when

1. A fresh installation without network access offers every driver
2. A metadata scan finds no vendor SDK type referenced by `NINA.Equipment`, `NINA.WPF.Base` or the application
3. `ThirdPartyLicensesView.xaml` and `3rd-party-licenses.txt` still list every vendor SDK

## Does not count as complete

- A vendor binary still copied by `NINA.csproj`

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
