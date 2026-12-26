# OTS Dependencies

This section describes the overall integration strategy for the off-the-shelf (OTS) runtime
libraries used by ReviewMark, and the OTS tools that build, test, and document it. Each runtime OTS
item's specific integration design is documented in `docs/design/ots/{name}.md`.

## Selection Criteria

OTS items are selected based on the following criteria:

- **License compatibility**: only permissive licenses (for example MIT or Apache-2.0) are
  acceptable, consistent with ReviewMark's own MIT license; copyleft and runtime-license
  obligations are not acceptable
- **Maturity and maintenance**: packages must be actively maintained with a track record of
  stable releases and published changelogs
- **NuGet availability**: packages must be published on NuGet.org with reproducible builds
- **API appropriateness**: the package must provide a focused, well-documented API for the
  required functionality without introducing unnecessary transitive dependencies

## Version Management Policy

- Version constraints are declared in the project file (`DemaConsulting.ReviewMark.csproj`)
  and managed using Dependabot for patch and minor upgrades
- Major version upgrades require a review of vendor release notes and, if the integration
  surface changes, an update to the relevant design and verification documents before merging
- No lock files are used; the project file constraints are the authoritative version policy

## General Integration Approach

- OTS items are used directly through their public APIs; no adapter or wrapper classes are
  introduced because the integration surface is isolated to a single unit in each case
- Each OTS item is consumed by exactly one subsystem, keeping the integration surface narrow
  and auditable
- Error handling at OTS boundaries follows standard .NET patterns: library exceptions are
  caught at the subsystem boundary, reported via `Context.WriteError`, and converted to a
  non-zero application exit code. DemaConsulting.HelpCards is the exception: it is consumed only
  by `HelpCommand`, which answers the `help` command before a `Context` exists and writes its
  answers and errors to the console directly

## Qualification Strategy

- Integration tests in `test/DemaConsulting.ReviewMark.Tests/` exercise each OTS integration
  surface and confirm the expected behavior
- The full test suite is executed on every CI run (`dotnet test` in `build.yaml`)
- Vendor release notes are reviewed before any OTS version upgrade; if a consumed feature
  changes, the affected design and verification documents are updated before merging the upgrade

## OTS Tools

OTS tools build, test, and document ReviewMark but never ship. They are parts of the `Toolchain` in
`docs/sysml2/model/tools.sysml`, not of the system, and their requirements and verification documents
are in `ots/tools/`:

![OTS Tools](ToolchainView.svg)

- BuildMark: build-notes documentation tool
- CanvasNet: image rendering and comparison tool for the README banner
- FileAssert: document assertion tool
- LintMark: Markdown lint and auto-fix tool
- PrintMark: Markdown-to-PDF document compilation tool (*PrintMark OTS Design*)
- ReqStream: requirements traceability tool
- SarifMark: SARIF report conversion tool
- SbomMark: package SBOM generation and checking tool (*SbomMark OTS Design*)
- SonarMark: SonarCloud quality report tool
- SonarScanner: SonarCloud analysis submission tool
- SysML2Tools: architecture model validation and diagram rendering tool (*SysML2Tools OTS Design*)
- TextLint: spell-check tool
- VersionMark: tool-version documentation tool
- xUnit: unit-testing framework
- YamlLint: YAML lint and auto-fix tool

CI does not run an earlier release of ReviewMark: the `build-docs` job plans, reports, and lints the reviews of
this repository with the ReviewMark package built by the same run, after the build and integration-test jobs have
passed its unit tests and `--validate` self-validation, so ReviewMark is not part of the `Toolchain`.
