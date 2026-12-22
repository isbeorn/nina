---
title: "H1-08: Seamless upgrade from 3.x"
tags:
  - work-item
  - h1
area: work-items
status: active
contentType: Reference
---

# H1-08: Seamless upgrade from 3.x

Work item of milestone `H1` in [h1-work-items](h1-work-items.md), from the deliverables of [h1-user-data-migration-and-settings-store](../../headless-core/04-milestones/h1-user-data-migration-and-settings-store.md). Roadmap entry V65 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- A 3.x installation becomes version 4 through the update check and can be turned back, and the publishing workflow keeps both lines apart in the shared channels, as designed in [upgrade-from-3x](../../headless-core/03-target-design/upgrade-from-3x.md) (decision HD37)

## Complete when

1. On a clean machine a 3.x installation with a profile, changed settings and a plugin accepts the update to version 4 from a test address; version 4 starts with the migrated profile and settings, and one entry for NINA is in the list of installed apps
2. The release notes in the update window begin with the plugin change, and after the first start the list names the 3.x plugin with its version 4 state
3. After uninstalling version 4 and installing 3.x again, 3.x starts with the profile, the settings and the plugin from before, and their files have the same hashes
4. A dry run of the publishing workflow with a 3.x version, while the channel offers a version 4 build, leaves the channel unchanged; a higher version replaces it

## Does not count as complete

- An upgrade tested only by starting the installer by hand, without the update check of 3.x
- A nightly published for testers before the 4 checks hold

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
4. none
