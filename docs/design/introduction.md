# Introduction

This document provides the detailed design for ReviewMark — a .NET command-line application for
automated file-review evidence management in regulated environments. It covers local software
items (systems, subsystems, and units) and the OTS software items they consume.

## Purpose

The purpose of this document is to define the design for each software item in ReviewMark — full
architectural and detailed design for local items (systems, subsystems, and units), and
integration and usage design for OTS software items. A reviewer should be able to understand how
each item satisfies its requirements without reading source code. The document does not restate
requirements; it explains how they are realized.

## Scope

This document covers the following software items:

Local items:

- **ReviewMark**: system, subsystem, and unit design for all local components.

Runtime OTS items (shipped with ReviewMark), with integration and usage design:

- **DemaConsulting.HelpCards**
- **DemaConsulting.TestResults**
- **Microsoft.Extensions.FileSystemGlobbing**
- **PdfPig**
- **YamlDotNet**

OTS tools (never shipped) are shown in the Toolchain of *OTS Dependencies*. Design pages are optional
for tools; PrintMark, SbomMark, and SysML2Tools are the only tools with one.

The following topics are out of scope:

- External library internals
- Build pipeline configuration
- Deployment and packaging
- Test projects

## Software Structure

The software structure is modeled in SysML2 under `docs/sysml2/` and rendered to the
diagram below by SysML2Tools as part of the build pipeline. AI agents should query the
SysML2 model directly (see the `sysml2tools-query` skill) rather than parsing this
diagram or the prose below.

![Software Structure](SoftwareStructureView.svg)

The diagram below complements the structure view by showing how data flows at run time: the
command line and the `.reviewmark.yaml` definition drive `Program`, which uses the Configuration,
Indexing, Cli, and SelfTest subsystems to match repository files against the evidence store and
write the review plan, review report, console output, and test results.

![ReviewMark architecture: command line, definition file, repository files, and evidence store flowing through Program
and its Configuration, Indexing, Cli, and SelfTest subsystems to the plan, report, console, and test
results](architecture.svg)

## Folder Layout

- **src/** - source files and projects
  - **DemaConsulting.ReviewMark/** - ReviewMark system source
    - **Cli/** - Cli subsystem, including the built-in `help` command (`HelpCommand.cs`)
    - **Configuration/** - Configuration subsystem
    - **Indexing/** - Indexing subsystem
    - **SelfTest/** - SelfTest subsystem
    - **Help/** - built-in help cards (Markdown with front matter), embedded in the assembly

## Document Conventions

Throughout this document:

- Class names, method names, property names, and file names appear in `monospace` font.
- The word **shall** denotes a design constraint that the implementation must satisfy.
- Section headings within each unit chapter follow a consistent structure: overview, data model,
  methods/algorithms, and interactions with other units.
- Rendered SysML2 diagrams (SVG) illustrate software structure; text tables are used in preference
  to hand-maintained diagrams elsewhere, since hand-maintained diagrams may not render in all PDF
  viewers and drift out of sync with the model.

## Companion Artifact Structure

Each in-house software item has corresponding artifacts in parallel directory trees:

- Requirements: `docs/reqstream/review-mark.yaml`, `docs/reqstream/review-mark/.../{item}.yaml`
- Design docs: `docs/design/review-mark.md`, `docs/design/review-mark/.../{item}.md`
- Verification: `docs/verification/review-mark.md`, `docs/verification/review-mark/.../{item}.md`
- Source code: `src/DemaConsulting.ReviewMark/.../{Item}.cs`
- Tests: `test/DemaConsulting.ReviewMark.Tests/.../{Item}Tests.cs`

Runtime OTS items have integration/usage design docs at `docs/design/ots/{ots-name}.md` describing
how ReviewMark integrates the third-party library; their artifacts sit parallel to system folders:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml`
- Design: `docs/design/ots/{ots-name}.md`
- Verification: `docs/verification/ots/{ots-name}.md`
- OTS tools use the same paths under an `ots/tools/` subfolder; their design page is optional and
  present only for PrintMark, SbomMark, and SysML2Tools

Review-sets: defined in `.reviewmark.yaml`

## References

- ReviewMark User Guide — the `README.md` document at the root of the ReviewMark repository.
- ReviewMark Repository — the `demaconsulting/ReviewMark` source repository hosted on GitHub.
- [Continuous Compliance](https://github.com/demaconsulting/ContinuousCompliance) — methodology
  framework for automated compliance evidence generation
