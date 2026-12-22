---
title: Proposals that wait for the owner
tags:
  - decisions
  - open-items
  - version-4
area: decisions
status: active
contentType: Reference
---

# Proposals that wait for the owner

An audit of the 3 plans on 2026-12-21 led to 8 proposals. Three more followed on 2026-12-22 for the last subjects without a roadmap entry. The owner answered all of them, and nothing is open. A new proposal is added here with a recommendation and moves to the table when it is answered.

## Answers

The table keeps the result of each closed proposal:

| ID | Proposal | Answer | Recorded in |
| --- | --- | --- | --- |
| OP1 | Move 3 items from 4.0 to 4.1 | Declined; the full cleanup ships in 4.0 | CD27 |
| OP2 | Require 3 plugin ports before 4.0 | Declined as a gate; ports happen in the nightly phase | HD20 |
| OP3 | Make the simulated night with failures a gate | Accepted | CD27 |
| OP4 | Name the supported plugin types | Accepted, as a promise and not a barrier | HD32 |
| OP5 | Add a contract version for plugins | Withdrawn; the loader's plugin minimum version already does this, see [plugin-contract-surface](headless-core/03-target-design/plugin-contract-surface.md) | None |
| OP6 | Prepare contracts for more than one device of a kind | Accepted | HD33 |
| OP7 | Queue stop calls by default, and send them at once only for a family with a hardware test | Accepted | CD25 |
| OP8 | Keep the XML format for profiles | Accepted | HD34 |
| OP9 | Use `TimeProvider` of .NET as the clock, and remove `ICustomDateTime` | Accepted | HD35 |
| OP10 | Update core plugins only from the NINA plugin repository, with a SHA256 checksum | Accepted | HD36 |
| OP11 | Give version 4 its own installer identity and update channels beside 3.x | Declined; version 4 upgrades 3.x seamlessly, like every version before | HD37 |
