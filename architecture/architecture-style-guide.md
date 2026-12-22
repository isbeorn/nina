---
title: Writing style rules for the architecture vault
tags:
  - meta
  - style-guide
  - obsidian
area: meta
status: active
contentType: Reference
---

# Writing style rules for the architecture vault

Every note under `architecture/` follows the [Vercel Labs writing guidelines](https://github.com/vercel-labs/writing-guidelines) with four project overrides. This page is the one source for those rules. It covers [version-4-strategy](version-4-strategy.md), the image pipeline plan and the headless core plan, and any plan added later. Check a finished note against this page before you mark it `active`.

## Project overrides that win over the external guideline

These rules replace the matching Vercel rule wherever the two conflict:

- **Straight quotes**: use ASCII `"` and `'`, never curly quotes
- **No em dashes**: use a colon, a comma, a period or a shorter sentence
- **No Oxford comma**: write `render, stretch and detect`
- **ASCII punctuation only**: no ellipsis character, no en dash and no non-breaking space

## Grounding rules for every claim

A reader must be able to check each claim against a file, a measurement, a count or a named decision:

- **Code claims**: cite the repository-relative path and line, for example `NINA.Plugin/PluginLoader.cs:542`
- **Measured claims**: cite the capture or report that produced the number
- **Counts**: state how the count was taken, or link the note that lists the search patterns
- **Branch claims**: cite the branch and path, for example `experiments/avalonia:NINA.Application`
- **Decisions**: cite the identifier, for example `D21` or `HD11`, and never restate a decision with a different meaning
- **Owner statements**: attribute them to the owner and quote where the wording matters
- **Inferences**: mark them with the word "inferred" and list them in the plan's open questions until someone verifies them
- **Proposals**: mark names and thresholds that nobody has agreed on as "proposed" or "working name"

No note contains a personal path, an account name or data copied from a user's machine beyond counts.

## Voice and sentence rules

The Vercel rules apply unchanged to voice:

- **Active voice**: name the thing that acts
- **Direct address**: write `you`, not `the user`, unless you mean a person operating NINA; never write `we`
- **Present tense**: describe current behavior and design contracts in the present
- **Short sentences**: aim for fewer than 20 words
- **Banned words**: `easy`, `simple`, `quick`, `very`, `just`, `really`, `simply`
- **No vague quantities**: replace `many`, `often`, `typically`, `generally` and `significantly` with a number and its source
- **Literal verbs**: write `copies`, `allocates`, `loads` or `waits`, not `carries`, `lands` or `hits`
- **No filler adjectives**: `configurable`, `robust` and `seamless` say nothing a fact would not say better

## Structure rules for a note

Each note does one job and declares it in frontmatter:

- **Frontmatter**: `title`, `tags`, `area`, `status` and `contentType` (`Landing`, `Reference`, `Conceptual` or `How-to`)
- **Opening**: one summary paragraph directly under the H1, and exactly one H1 per note
- **Sections**: sentence-case headings that name their content, each opened by one summary sentence
- **Paragraphs**: 2 to 4 sentences, one line per paragraph in the source
- **Lists**: three or more parallel items become a list, introduced with a colon, in `**Term**: description` form
- **Dividers**: `---` appears only as the frontmatter delimiter

A milestone note states goal, entry criteria, deliverables, exit gates and risks. A decision entry states the decision, its consequences and, where it applies, what it supersedes or how it differs from the recommendation.

## Formatting rules for numbers, code and links

Numbers and identifiers follow one format so you can scan for them:

- **Units**: a space and an uppercase unit for sizes and milliseconds (`52 MB`, `347 ms`), bare seconds (`120s`)
- **Counts**: numerals (`5 copies`, `76 converters`)
- **Identifiers**: inline code for types, members, paths and file names
- **Code blocks**: a language tag, at most 25 lines and 80 columns, explained by the sentence before them
- **Language**: C# for code unless the subject is a file format or a shell command
- **Links**: relative Markdown links with the note name as the text, such as `[note-name](../folder/note-name.md)`, because GitHub does not resolve wikilinks; write the surrounding sentence so the link text names its destination
- **Folders and files outside the vault**: a path in inline code; the public page [version-4-roadmap](version-4-roadmap.md) may link to them
- **Bold**: list terms and critical facts only

## Note names and identifiers

The folder is one vault, so every note name is unique across all plans. Identifiers have a prefix per plan and never collide:

| Plan | Folder | Decisions | Milestones | Risks |
| --- | --- | --- | --- | --- |
| Image pipeline | `image-pipeline` | `D1`, `D2` and so on | `M0` to `M8` | `R1`, `R2` and so on |
| Headless core | `headless-core` | `HD1`, `HD2` and so on | `H0` to `H8` | `HR1`, `HR2` and so on |
| Code health | `code-health` | `CD1`, `CD2` and so on | Workstreams `C1` to `C6` | `CR1`, `CR2` and so on |

A new plan gets its own folder, its own prefixes and a name prefix for its notes where a generic name such as `roadmap` is already taken.

The `roadmap` folder is not a plan. It tracks the work of all plans as entries with 3 further prefixes: `P01` and up for prework on 3.x, `V01` and up for work on the version 4 line, and `A1` and up for activities that are not a pull request. [roadmap-entry-conventions](roadmap/roadmap-entry-conventions.md) defines them.

The `work-items` folder is not a plan either. It holds one note per work item of a milestone. An identifier is the milestone or workstream and a number with 2 digits, such as `M4-03`, `H2-01` or `C2-03`; `HP` stands for the core driver plugin prework. [work-item-conventions](work-items/work-item-conventions.md) defines the fields of these notes, which differ from the other content types: scope, checks, what does not count and a record.

## Files

Notes are stored the way the repository stores text:

- **Encoding**: UTF-8 without a byte order mark
- **Line endings**: CRLF
- **Location**: a plan's notes are in numbered folders by kind; shared notes are in the `architecture` folder itself

## Checks before a note is active

A note passes 7 checks:

1. Every relative link resolves to a file, which the progress tool of [work-item-conventions](work-items/work-item-conventions.md) checks
2. The 5 frontmatter fields exist and the note has 2 divider lines
3. No curly quote, em dash, en dash, ellipsis character or non-breaking space
4. No banned word, vague quantity or `we` outside inline code
5. Every code block has a language tag and stays within 25 lines and 80 columns
6. Every cited path exists and every cited line shows what the note says
7. Counts and identifiers agree with the notes they refer to
