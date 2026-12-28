# Introduction

This guide describes how to install, configure, and use ReviewMark.

## Purpose

ReviewMark is a DEMA Consulting command-line tool for automated file-review evidence management in
regulated environments. It computes cryptographic fingerprints of defined file-sets, queries a
review evidence store for corresponding code-review PDFs, and produces compliance documents on every
CI/CD run.

The workflow below shows how ReviewMark is used: define review sets and the evidence source in
`.reviewmark.yaml`, record each review as a PDF whose keywords carry the review-set ID and
fingerprint, run `reviewmark` locally or in a CI pipeline, and use the resulting review plan,
review report, and pass/fail result as compliance evidence, release documents, and a CI gate.

![ReviewMark workflow: define review sets in .reviewmark.yaml, record reviews as PDF evidence and
index them, run reviewmark from the command line or a CI pipeline, get the review plan, review report,
and pass/fail result, then use them as compliance evidence, PDF documents, and a CI gate](workflow.svg)

## Scope

This guide covers:

- Installation of the ReviewMark .NET global tool
- Usage examples for common tasks
- The built-in `reviewmark help` command
- Command-line options reference
- Configuration of the `.reviewmark.yaml` definition file
- End-to-end typical workflow for a regulated repository
- Practical examples for various scenarios

Prerequisites: the latest .NET SDK (the .NET host reports an error if the runtime is too old) and access to a review
evidence store (URL or file share), or `type: none` for initial setup.

## References

- [ReviewMark releases](https://github.com/demaconsulting/ReviewMark/releases)
- [Continuous Compliance](https://github.com/demaconsulting/ContinuousCompliance)

# Continuous Compliance

This tool follows the Continuous Compliance methodology, which ensures compliance evidence is
generated automatically on every CI run.

## Key Practices

- **Requirements Traceability**: Every requirement is linked to passing tests, and a trace matrix
  is auto-generated on each release
- **Linting Enforcement**: LintMark, TextLint, and YamlLint are enforced before any build proceeds
- **Automated Audit Documentation**: Each release ships with generated requirements, justifications,
  trace matrix, and quality reports
- **CodeQL and SonarCloud**: Security and quality analysis runs on every build

# Installation

Install the tool globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.ReviewMark
```

# Usage

## Display Version

Display the tool version:

```bash
reviewmark --version
```

## Display Help

Display usage information:

```bash
reviewmark --help
```

The usage information ends with a pointer to the built-in help.

## Built-in Help

The `help` command prints help topics that explain each task with worked examples, for people and
for AI agents that have only the installed tool. List the topics, then print one with its examples:

```bash
reviewmark help
reviewmark help getting-started
```

Add `--search <words>` to find a topic, `--example <name>` to print one example of a topic, and
`--json` to get any help answer as JSON. `help` is a command, not an option: it must be the first
argument, and `--silent` and `--log` do not apply to it. It exits with code 0 on success, and with
code 2 after printing a hint for an unknown topic or a wrong help argument.

## Self-Validation

Self-validation produces a report demonstrating that ReviewMark is functioning correctly. This is
useful in regulated industries where tool validation evidence is required.

### Running Validation

To perform self-validation:

```bash
reviewmark --validate
```

To save validation results to a file:

```bash
reviewmark --validate --results results.trx
```

The results file format is determined by the file extension: `.trx` for TRX (MSTest) format, or
`.xml` for JUnit format.

### Validation Report

The validation report contains the tool version, machine name, operating system version, .NET
runtime version, timestamp, and test results.

Example validation report:

```text
# DEMA Consulting ReviewMark

| Information         | Value                                              |
| :------------------ | :------------------------------------------------- |
| Tool Version        | 1.0.0                                              |
| Machine Name        | BUILD-SERVER                                       |
| OS Version          | Ubuntu 22.04.3 LTS                                 |
| DotNet Runtime      | .NET 10.0.0                                        |
| Time Stamp          | 2024-01-15 10:30:00 UTC                            |

✓ ReviewMark_VersionDisplay - Passed
✓ ReviewMark_HelpDisplay - Passed
✓ ReviewMark_ReviewPlanGeneration - Passed
✓ ReviewMark_ReviewReportGeneration - Passed
✓ ReviewMark_IndexScan - Passed
✓ ReviewMark_WorkingDirectoryOverride - Passed
✓ ReviewMark_Enforce - Passed
✓ ReviewMark_Elaborate - Passed
✓ ReviewMark_Lint - Passed

Total Tests: 10
Passed: 10
Failed: 0
```

### Validation Tests

Each test proves specific functionality works correctly:

- **`ReviewMark_VersionDisplay`** - `--version` outputs a valid version string.
- **`ReviewMark_HelpDisplay`** - `--help` outputs usage and options information.
- **`ReviewMark_ReviewPlanGeneration`** - `--definition` + `--plan` generates a review plan.
- **`ReviewMark_ReviewReportGeneration`** - `--definition` + `--report` generates a review report.
- **`ReviewMark_IndexScan`** - `--index` scans PDF evidence files and writes `index.json`.
- **`ReviewMark_WorkingDirectoryOverride`** - `--dir` overrides the working directory for file
  operations.
- **`ReviewMark_Enforce`** - `--enforce` exits with non-zero code when reviews have issues.
- **`ReviewMark_Elaborate`** - `--elaborate` prints a Markdown elaboration of a review set.
- **`ReviewMark_Lint`** - `--lint` validates a definition file and reports issues.

## Lint Definition File

The `--lint` command validates the definition file (`.reviewmark.yaml`) and reports all structural
and semantic issues in a single pass. Unlike running the full tool, `--lint` never queries the
evidence store — it only checks the definition file itself.

A successful lint exits with code 0; any issue causes a non-zero exit code.

### Running Lint

Lint the default definition file (`.reviewmark.yaml` in the working directory):

```bash
reviewmark --lint
```

Lint a specific definition file:

```bash
reviewmark --lint --definition path/to/definition.yaml
```

### What Lint Checks

Lint checks the following:

- **File readability** — the definition file exists and can be read.
- **YAML syntax** — the file is valid YAML; syntax errors include the filename, line, and column. The file must hold a
  single YAML document, must not nest mappings or sequences more than 64 levels deep, must not use aliases that
  expand to more than 100,000 nodes, and must not use a mapping key that is an alias or a collection, a key that its
  mapping already holds (a repeated key), the YAML 1.1 merge key `<<`, a tag outside the YAML Core schema (such as
  `!custom`) or a Core tag that does not match its value (such as `!!int abc` or `!!bool yes`; a tag never converts a
  value) on a key or value that ReviewMark reads, or a control character; each of these is reported as an error with its
  line and column. A repeated key is reported at the position of the second one, as `Duplicate key 'name'`.
- **`evidence-source` block** — the block is present and has a `type` field (`none`, `url`, or
  `fileshare`); when `type` is `url` or `fileshare`, it must also include a `location` field
  (no `location` field is used with `type: none`).
- **Review sets** — each set has an `id`, a `title`, and at least one `paths` entry.
- **Duplicate IDs** — no two review sets share the same `id`.

All detected issues are reported together so you can fix multiple problems in one pass.

### Lint Verbosity

When linting, the application banner and any summary messages are suppressed. Only the actual issue
messages are printed, making the output suitable for direct integration with linting scripts and CI
pipelines:

- **Success (exit code 0)** — no output is produced. Silence means the definition file is valid.
- **Failure (exit code 1)** — only the issue messages are printed, with no surrounding banner or
  summary text.

### Lint Error Messages

Lint errors follow the standard `[location]: [severity]: [issue]` format. For YAML syntax errors
the location includes the line and column number:

```text
definition.yaml:3:5: error: (yaml parse details)
definition.yaml: error: Configuration is missing required 'evidence-source' block.
definition.yaml: error: reviews[1] has duplicate ID 'core-module' (first defined at reviews[0]).
```

## Silent Mode

Suppress console output:

```bash
reviewmark --silent
```

## Logging

Write output to a log file:

```bash
reviewmark --log output.log
```

## Elaborate a Review Set

Print the review set ID, fingerprint, and full sorted file list to the console:

```bash
reviewmark --elaborate Core-Logic
```

Use `--dir` to specify the root directory when the current working directory is not the repository
root:

```bash
reviewmark --dir /path/to/repo --elaborate Core-Logic
```

## Find Affected Review Sets

Use `--affected <file|->` to find out which review sets are affected by a list of changed files,
for example after editing code or before opening a pull request. The changed paths are read from a
file, or from standard input when the argument is `-`:

```bash
git diff --name-only HEAD | reviewmark --affected -
```

ReviewMark never runs git itself; it only reads the list of paths you give it.

### Input Rules

- Entries may be separated by newlines or, if the input contains any NUL character, by NUL
  characters (see the `-z` note below). Windows (CRLF) line endings are accepted: in newline mode
  one trailing CR is removed from each entry (in NUL mode CR is part of the name).
- A single leading byte-order mark is removed. Empty entries are ignored. All other whitespace is
  preserved, including leading, trailing and whitespace-only names, because it can be part of a
  real file name.
- On Windows, backslashes are converted to `/`; on other platforms a backslash is an ordinary file-name character and is
  kept. Leading `./` is removed, and absolute paths under `--dir` (or the current directory) are made relative to it.
  Paths outside that directory (absolute, drive-letter or containing a `..` segment, in absolute paths as well as
  relative ones, even if it would stay inside) are ignored: they are neither affected nor `unreviewed`.
- Duplicates (including `a` versus `./a`) are listed once.
- Bytes that cannot be decoded are replaced and then matched as text; there is no malformed-input
  failure other than being unable to read the source.
- Paths are matched against the `needs-review` and review-set `paths` globs as text; the file
  system is not consulted. Deleted files therefore still match their review sets.
- Context files are not fingerprinted, so a file that matches only `context` patterns does not
  make a review set affected.

### Output

Output is written through the normal log (so `--silent` and `--log` apply), without the banner (the banner is still
printed when `--affected` is combined with `--help` or `--validate`, because affected mode does not run). Fields are
separated by a single tab character because review-set IDs and paths may contain spaces:

| Line | Meaning |
| --------------------------------- | -------------------------------------------------------------------- |
| `affected<TAB><id><TAB><path>` | The changed file `<path>` belongs to review set `<id>` |
| `unreviewed<TAB><path>` | A changed file that needs review but is in no review set |
| `No affected review-sets` | Written first when no review set is affected (for example no input) |

"Unreviewed" means the changed path matches `needs-review` (or `needs-review` is empty) but
matches no review set's `paths` after the ordered include/exclude evaluation; `context` patterns
do not count as coverage.

Inside `<id>` and `<path>` these characters are escaped: `\` as `\\`, TAB as `\t`, LF as `\n` and
CR as `\r`. To read a field back, scan left to right replacing `\\`, `\t`, `\n` and `\r` with the
original characters. The sentinel line is not a record (records always start with `affected<TAB>`
or `unreviewed<TAB>`), so it cannot be confused with one.

Lint warnings in the definition file are not printed in this mode so that the output stays
machine-readable; run `--lint` to see them. Lint errors are always reported on standard error, even
with `--silent`.

Lines are deterministic: review sets appear in definition order, and files are sorted. Changed
files that do not match `needs-review` (such as build output) are ignored. A file may appear under
several review sets.

For example:

```text
affected<TAB>Core-Logic<TAB>src/Core/Parser.cs
affected<TAB>Core-Logic<TAB>src/Core/Lexer.cs
unreviewed<TAB>src/Tools/NewTool.cs
```

In these examples `<TAB>` stands for a single TAB character.

The exit code is 0 even when unreviewed files are listed.

### Errors and Combining Options

The exit code is 1, with `Error: ...` on standard error, when the definition file is missing or
invalid, when the input file or standard input cannot be read, when the `--affected` value is empty
or starts with `--` (use `./--name` for such a file name), or when `--affected` is combined
with `--plan`, `--report`, `--elaborate`, `--index` or `--lint` (the tool performs exactly one
operation per invocation). These errors are written to standard error even with `--silent`.
`--definition`, `--dir`, `--silent` and `--log` may be combined with
`--affected`; `--enforce` and the depth options are accepted but have no effect. `--version`,
`--help` and `--validate` keep their higher priority.

### Using Git

Uncommitted changes (staged and unstaged) relative to `HEAD`:

```bash
git diff --name-only HEAD | reviewmark --affected -
```

Staged changes only:

```bash
git diff --name-only --cached | reviewmark --affected -
```

New files that git does not yet track:

```bash
git ls-files --others --exclude-standard | reviewmark --affected -
```

All local changes including new files. In bash, group the commands in parentheses:

```bash
(git diff --name-only HEAD; git ls-files --others --exclude-standard) | reviewmark --affected -
```

In PowerShell, use a script block:

```powershell
& { git diff --name-only HEAD; git ls-files --others --exclude-standard } | reviewmark --affected -
```

All changes on a branch compared with `origin/main`:

```bash
git diff --name-only origin/main...HEAD | reviewmark --affected -
```

The same using the merge base explicitly (bash, then PowerShell):

```bash
git diff --name-only $(git merge-base origin/main HEAD) | reviewmark --affected -
```

```powershell
git diff --name-only (git merge-base origin/main HEAD) | reviewmark --affected -
```

A specific commit or a range of commits:

```bash
git diff --name-only abc1234^ abc1234 | reviewmark --affected -
git diff --name-only v1.0.0..HEAD | reviewmark --affected -
```

Instead of piping, you can save the list to a file and pass the file name:

```bash
git diff --name-only HEAD > changed.txt
reviewmark --affected changed.txt
```

**Deleted files:** `git diff --name-only` includes deleted files. They are matched by path, so a
deleted file still reports the review set it belonged to, which is the review set that needs to be
re-reviewed.

**Special characters:** by default git quotes paths containing non-ASCII or special characters
(`core.quotepath`), which produces entries ReviewMark cannot match. Disable quoting with
`git -c core.quotepath=false diff --name-only HEAD`, or use NUL-separated output, which is never
quoted:

```bash
git diff --name-only -z HEAD | reviewmark --affected -
```

ReviewMark detects NUL-separated input automatically. PowerShell cannot reliably pass NUL
characters through a pipeline, so use `-c core.quotepath=false` there. In PowerShell, you may also
need `[Console]::OutputEncoding = [System.Text.Encoding]::UTF8` for non-ASCII paths.

### Agent Workflow

An agent preparing a review of its changes can chain the commands:

1. Run `git diff --name-only HEAD | reviewmark --affected -` to list the affected review sets.
2. For each review-set ID on an `affected` line, run `reviewmark --elaborate <id>` to get its
   fingerprint and file list.
3. Perform the review of those files for each review set.
4. Treat `unreviewed` lines as files that need a review set added to the definition file.

# Command-Line Options

The following command-line options are supported:

| Option | Description |
| ------------------------- | ------------------------------------------------------------------------------ |
| `-v`, `--version` | Display version information |
| `-?`, `-h`, `--help` | Display help message |
| `--silent` | Suppress console output |
| `--validate` | Run self-validation |
| `--lint` | Validate the definition file and report issues |
| `--results <file>` | Write validation results to file (TRX or JUnit format) |
| `--log <file>` | Write output to log file (a missing folder is created) |
| `--definition <file>` | Specify the definition YAML file (default: .reviewmark.yaml) |
| `--depth <#>` | Default heading depth for all generated documents (default: 1) |
| `--plan <file>` | Write review plan to the specified Markdown file |
| `--plan-depth <#>` | Heading depth for the review plan (overrides --depth; default: --depth or 1) |
| `--report <file>` | Write review report to the specified Markdown file |
| `--report-depth <#>` | Heading depth for the review report (overrides --depth; default: --depth or 1) |
| `--index <glob-path>` | Index PDF evidence files matching the glob path |
| `--dir <directory>` | Set the working directory for default paths and glob paths |
| `--enforce` | Exit with non-zero code if there are review issues |
| `--elaborate <id>` | Print a Markdown elaboration of the specified review set |
| `--affected <file\|->` | List review sets affected by the changed files in the file (or stdin for `-`) |

## Unknown and Invalid Arguments

If an unrecognized or malformed argument is supplied, ReviewMark writes a descriptive error message
to stderr in the format `Error: {message}` and exits with code 1. No output is produced to stdout.
For example:

```bash
reviewmark --unknown-flag
# Error: Unknown argument '--unknown-flag'
# (exit code 1)
```

Argument errors are found before `--silent` and `--log` take effect, so they are always printed and
never logged. Errors found later, such as a results file that cannot be written, follow `--silent` and
`--log`: they are hidden from the console by `--silent`, written to the log file by `--log`, and still give
exit code 1. A file that cannot be read or written is reported as `Error: {message}` with exit code 1.

An option that takes a value does not accept another option as that value: `reviewmark --log --silent`
reports `Error: --log requires a filename argument`. The folder of every output file (`--log`,
`--results`, `--plan`, `--report`, and `index.json`) is created when it does not exist.

## Working Directory (`--dir`)

`--dir` sets the root directory used for operations that do not have an explicit path provided by
another argument. Specifically it affects:

- **Default definition file** — when `--definition` is omitted, `.reviewmark.yaml` is resolved
  relative to `--dir` (or the current directory if `--dir` is also omitted).
- **Glob scanning** — `--index` glob patterns are rooted at `--dir`, and `index.json` is written
  there.
- **File scanning** — when generating a plan or report, source files are enumerated relative to
  `--dir`.

Paths that the caller explicitly supplies via `--definition`, `--plan`, or `--report` are used
exactly as provided and are **not** re-rooted under `--dir`. This keeps each argument independent:
specifying one argument's path cannot silently change another argument's path.

# Configuration

ReviewMark is configured through a `.reviewmark.yaml` file, normally placed at the repository root.
The file has four top-level keys:

| Key | Required | Description |
| :---------------- | :------- | :------------------------------------------------------- |
| `needs-review` | No | Glob patterns identifying all files that require review |
| `evidence-source` | Yes | Location of the review evidence index |
| `reviews` | Yes | List of review sets, each grouping related files |
| `context` | No | Global context files read by all reviewers |

A complete annotated example:

```yaml
# .reviewmark.yaml

# Patterns identifying every file in the repository that requires review.
# Processed in order; prefix a pattern with '!' to exclude.
needs-review:
  - "src/**/*.cs"
  - "src/**/*.yaml"
  - "docs/**/*.md"
  - "!**/obj/**"         # exclude build output
  - "!src/Generated/**"  # exclude auto-generated files

# Where to find the evidence index (index.json).
evidence-source:
  type: fileshare
  location: \\reviews.example.com\evidence\index.json

# Review sets: groups of related files reviewed together.
reviews:
  - id: core-logic
    title: Review of core business logic
    paths:
      - "src/Core/**/*.cs"
      - "!src/Core/obj/**"   # exclude build output within the set
    context:                 # optional: reference docs a reviewer must read
      - "docs/core.md"

  - id: security-layer
    title: Review of authentication and authorization
    paths:
      - "src/Auth/**/*.cs"
      - "tests/Auth/**/*.cs"
```

## Review Sets

A **review set** is a named group of files that are reviewed together as a single unit. Each set
has four fields:

| Field | Required | Description |
| :-------- | :------- | :------------------------------------------------------- |
| `id` | Yes | Stable identifier used in evidence PDFs |
| `title` | Yes | Human-readable description shown in the plan and report |
| `paths` | Yes | Ordered list of glob include/exclude patterns |
| `context` | No | Review-set context files the reviewer must read |

### Glob Patterns

Patterns are applied in the order they appear. A pattern prefixed with `!` is an **exclusion**:

```yaml
paths:
  - "src/Payments/**/*.cs"     # include all C# files under Payments
  - "tests/Payments/**/*.cs"   # include corresponding tests
  - "!src/Payments/obj/**"     # exclude build artifacts
```

The same `!`-prefix syntax applies to the top-level `needs-review` list.

### Fingerprinting

ReviewMark computes a cryptographic fingerprint for each review set from the hashes of all matched
files. The fingerprint changes whenever files are **added, removed, or modified**, but is stable
across renames or moves that keep the same set of file contents, so those do not invalidate a
review.

When a reviewer creates evidence, they record the current fingerprint in the PDF Keywords field.
ReviewMark matches that recorded fingerprint against the current fingerprint to determine whether
the review is still current.

#### Constraint: paths are a subset of needs-review

When `needs-review` patterns are present, ReviewMark intersects each review set's `paths:` results
with the `needs-review` file set before computing the file count and fingerprint. This means:

- A file that matches a `paths:` pattern but is excluded from `needs-review` (for example a file
  under `obj/` or `bin/`) does **not** appear in the review set and does **not** affect the
  fingerprint.
- You do not need to repeat every `!**/obj/**` exclusion in every review set — the `needs-review`
  exclusions apply globally.
- Context files are **not** constrained by `needs-review`; they are reference material and are
  never subject to coverage or fingerprint computation.

When `needs-review` is absent or empty, no constraint is applied and all glob-matched files are
included, preserving backward compatibility for configurations written before `needs-review` was
introduced.

### Design Guidance

Good review sets share these properties:

- **Cohesive** — group implementation files with their corresponding tests and any documentation
  they are paired with (e.g. a module's `.md` file alongside its `.cs` files).
- **Stable `id`** — choose an identifier that will not need to change as the code evolves, such as
  `authentication-module` or `payment-api`. The `id` is embedded in every evidence PDF, so renaming
  it breaks the evidence chain.
- **Right-sized** — a set that is too large is difficult to review in a single sitting; a set that
  is too small creates an unmanageable number of review artifacts.
- **Exclude generated files** — use `!` patterns to omit `obj/`, `bin/`, and other build outputs
  that change frequently without meaningful content changes.

Example of a well-structured set that groups a feature module with its tests and documentation:

```yaml
reviews:
  - id: payment-processor
    title: Payment processing module
    paths:
      - "src/Payments/**/*.cs"
      - "tests/Payments/**/*.cs"
      - "docs/payments.md"
      - "!src/Payments/obj/**"
      - "!tests/Payments/obj/**"
```

## Evidence Source

The `evidence-source` block configures how ReviewMark obtains review evidence. For `url` and
`fileshare` sources it points to `index.json` — the catalog of completed review PDFs. The `none`
source skips loading any index and always returns empty evidence (useful during initial project
setup before an evidence store is provisioned).

### Source Types

| Type | Description |
| :---------- | :---------------------------------------------------------------------------------- |
| `none` | No evidence source; always returns an empty index (for initial project setup) |
| `fileshare` | Full UNC or local file-system path to `index.json` |
| `url` | Full HTTP or HTTPS URL to `index.json` |

#### None

Use `none` when an evidence source has not yet been provisioned:

```yaml
evidence-source:
  type: none
```

#### File Share

```yaml
evidence-source:
  type: fileshare
  location: \\reviews.example.com\evidence\index.json
```

> **Note**: The `\\server\share\` syntax above is Windows UNC notation. On Linux and macOS, mount
> the network share first (for example via NFS or CIFS) and reference the mounted path instead,
> e.g. `location: /mnt/reviews/evidence/index.json`.

#### URL

```yaml
evidence-source:
  type: url
  location: https://reviews.example.com/evidence/index.json
```

#### Environment Variable Expansion

The `evidence-source.location` value (and only that field) supports `${VAR}` references, which are
replaced with the value of the named environment variable:

```yaml
evidence-source:
  type: url
  location: ${REVIEW_HOST}/evidence/index.json
```

- Variable names match `[A-Za-z_][A-Za-z0-9_]*`.
- Use `$${` to write a literal `${`.
- Expansion is a single pass; values that themselves contain `${...}` are not expanded again.
- A variable that is unset or empty, or a malformed `${` reference (unclosed or invalid name), is an
  error. The error names the variable, never its value.
- Expansion applies only to `fileshare` and `url` sources; the `location` of a `none` source is ignored
  and never expanded.
- Expansion happens before relative `fileshare` paths are resolved against the configuration file.
- `%20`, a lone `$`, `$VAR`, and `%VAR%` are left unchanged.
- `reviewmark --lint` reports an unset variable as an error, so lint fails on machines where the
  variable is not defined.

### Credentials

For authenticated URL sources, supply credentials through environment variables so that secrets are
never stored in the definition file or source control:

```yaml
evidence-source:
  type: url
  location: https://reviews.example.com/evidence/index.json
  credentials:
    username-env: REVIEWMARK_USER   # name of the environment variable holding the username
    password-env: REVIEWMARK_TOKEN  # name of the environment variable holding the password
```

In a CI/CD pipeline, map repository secrets to those environment variables:

```yaml
- name: Run ReviewMark
  env:
    REVIEWMARK_USER: ${{ secrets.REVIEW_USER }}
    REVIEWMARK_TOKEN: ${{ secrets.REVIEW_TOKEN }}
  run: reviewmark --plan plan.md --report report.md --enforce
```

# Typical Workflow

The following steps describe the end-to-end workflow for a repository that uses ReviewMark.

## Step 1 — Create the Definition File

Add a `.reviewmark.yaml` at the repository root. Define `needs-review` patterns to identify every
file that must be reviewed, an `evidence-source` pointing to your review evidence store, and at
least one review set grouping related files.

```yaml
needs-review:
  - "src/**/*.cs"
  - "tests/**/*.cs"
  - "docs/**/*.md"
  - "!**/obj/**"

evidence-source:
  type: fileshare
  location: \\reviews.example.com\evidence\index.json

reviews:
  - id: core-module
    title: Core module implementation
    paths:
      - "src/Core/**/*.cs"
      - "tests/Core/**/*.cs"
      - "docs/core.md"
      - "!**/obj/**"
```

## Step 2 — Generate the Review Plan

Run ReviewMark with `--plan` to produce the Review Plan document. The plan lists every review set,
how many files it covers, its current fingerprint, and reports any files that are not covered by
any review set.

```bash
reviewmark --plan docs/review/review-plan.md
```

The plan is checked into the repository alongside the source code so that reviewers have a
structured starting point.

## Step 3 — Elaborate the Review Set

Before beginning a review, use `--elaborate` to obtain the precise fingerprint and the full sorted
list of files for a specific review set. This information is required when creating the evidence
PDF:

```bash
reviewmark --elaborate Core-Logic
```

The command prints a Markdown document to the console:

```markdown
# Core-Logic

| Field | Value |
| :--- | :--- |
| ID | Core-Logic |
| Title | Review of core business logic |
| Fingerprint | `a3f9c2d1e4b5e2f8d7c6b9a3f0e2d5c8a1b4e7f0a3d6c9b2e5f8a1d4c7b0e3` |

## Context

- `docs/design/introduction.md`
- `docs/design/core.md`

## Files

- `src/Core/Business/CustomerService.cs`
- `src/Core/Business/OrderService.cs`
- `src/Core/Models/Customer.cs`

```

Copy the full fingerprint and file list into your review documentation. The fingerprint must be
embedded verbatim in the PDF Keywords field for ReviewMark to recognize the evidence.

## Step 4 — Perform and Record the Review

A reviewer works through the file list from Step 3, examining each file. When the review is
complete, the reviewer creates a PDF (following your organization's QMS numbering standard) and
embeds the review metadata in the PDF Keywords field:

```text
id=core-module fingerprint=a3f9c2d1... date=2026-03-15 result=pass
```

All four fields are **required** — a PDF without any one of them will be skipped with a warning
when the evidence store is scanned. The PDF is deposited in the evidence store folder. ReviewMark
never dictates file names — the reviewer uses whatever name the QMS requires.

## Step 5 — Update the Evidence Index

Scan the evidence store to regenerate `index.json`. This step is typically run on the evidence
server after each new PDF is deposited:

```bash
reviewmark --dir \\reviews.example.com\evidence\ --index "**/*.pdf"
```

The `--index` flag may be repeated to cover evidence organized across multiple sub-directories:

```bash
reviewmark --dir \\reviews.example.com\evidence\ --index "2025/**/*.pdf" --index "2026/**/*.pdf"
```

> **Note**: The `\\server\share\` path syntax above is Windows UNC notation. On Linux and macOS,
> mount the network share first (for example via NFS or CIFS) and use the resulting mount point
> instead, e.g. `--dir /mnt/reviews/evidence/`.

## Step 6 — Generate the Review Report

Run ReviewMark with both `--plan` and `--report` to produce the Review Report alongside the plan.
The report shows the status of each review set — Current, Stale, Missing, or Failed — and lists
the referenced evidence documents.

```bash
reviewmark --plan docs/review/review-plan.md --report docs/review/review-report.md
```

## Step 7 — Enforce Compliance in CI

Add `--enforce` to fail the CI pipeline when any review set is missing, stale, or failed, or when
any file matching `needs-review` is not covered by a review set:

```bash
reviewmark \
  --plan    docs/review/review-plan.md \
  --report  docs/review/review-report.md \
  --enforce
```

With `--enforce`, the pipeline blocks until all outstanding reviews are completed and the evidence
index is updated.

# Examples

## Example 1: Complete CI/CD Run

Generate the review plan and report, and enforce compliance in a single command. Credentials are
supplied as environment variables mapped from CI secrets.

```bash
REVIEWMARK_USER=${{ secrets.REVIEW_USER }} \
REVIEWMARK_TOKEN=${{ secrets.REVIEW_TOKEN }} \
reviewmark \
  --definition .reviewmark.yaml \
  --plan    docs/review/review-plan.md \
  --report  docs/review/review-report.md \
  --enforce
```

With a corresponding definition file:

```yaml
# .reviewmark.yaml
needs-review:
  - "src/**/*.cs"
  - "tests/**/*.cs"
  - "docs/**/*.md"
  - "!**/obj/**"

evidence-source:
  type: url
  location: https://reviews.example.com/evidence/index.json
  credentials:
    username-env: REVIEWMARK_USER
    password-env: REVIEWMARK_TOKEN

reviews:
  - id: core-module
    title: Core module implementation
    paths:
      - "src/Core/**/*.cs"
      - "tests/Core/**/*.cs"
      - "docs/core.md"
      - "!**/obj/**"

  - id: api-layer
    title: Public API layer
    paths:
      - "src/Api/**/*.cs"
      - "tests/Api/**/*.cs"
      - "docs/api.md"
      - "!**/obj/**"
```

## Example 2: Indexing Evidence Across Year Directories

When evidence PDFs are organized by year, supply multiple `--index` patterns to scan all of them
in a single run:

```bash
reviewmark \
  --dir \\reviews.example.com\evidence\ \
  --index "2024/**/*.pdf" \
  --index "2025/**/*.pdf" \
  --index "2026/**/*.pdf"
```

## Example 3: Excluding Generated Files in a Review Set

Use `!`-prefixed patterns to exclude build outputs and auto-generated files from a review set,
keeping the fingerprint stable across builds:

```yaml
reviews:
  - id: data-layer
    title: Data access layer
    paths:
      - "src/Data/**/*.cs"      # include all C# source files
      - "tests/Data/**/*.cs"    # include all corresponding tests
      - "!src/Data/obj/**"      # exclude build output
      - "!src/Data/bin/**"      # exclude compiled binaries
      - "!src/Data/Generated/**" # exclude auto-generated entity classes
```

## Example 4: Lint a Definition File

Lint the default definition file (`.reviewmark.yaml`) to catch all configuration errors before
running the full tool:

```bash
reviewmark --lint
```

Lint a specific definition file:

```bash
reviewmark --lint --definition path/to/.reviewmark.yaml
```

With logging to capture any issues (useful in CI pipelines):

```bash
reviewmark --log lint.log --lint
```

## Example 5: Self-Validation with Results

```bash
reviewmark --validate --results validation-results.trx
```

## Example 6: Silent Mode with Logging

```bash
reviewmark --silent --log tool-output.log
```
