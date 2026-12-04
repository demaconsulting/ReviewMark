---
title: Command-line options
summary: Every option of the tool, the order in which a run handles them, and exit codes.
aliases:
  - options
  - flags
  - usage
  - exit-codes
tags:
  - reference
order: 2
see-also:
  - configuration
  - plan-and-report
  - troubleshooting
examples:
  - name: usage
    kind: command
    language: shell
    description: Print the short usage text. It ends with a pointer to this help.
    content: '{{tool}} --help'
    expect: "Run '{{tool}} help' for topics and examples."
  - name: silent-log
    kind: command
    language: shell
    description: Hide the console output and keep it in a log file.
    content: '{{tool}} --silent --log output.log --version'
  - name: unknown-option
    kind: command
    language: shell
    description: An unknown argument is an error, printed even with --silent. Exits 1.
    content: '{{tool}} --silent --unknown'
    exit: 1
    expect: "Error: Unknown argument '--unknown'"
---
Every operation is an option; the only command is `{{tool}} help`. Long
options start with --, the short forms with a single -, and options may be
given in any order. Common runs:

```shell
{{tool}} --lint
{{tool}} --plan plan.md --report report.md --enforce
{{tool}} --elaborate Core-Logic
```

## Options

- -v, --version: Print only the version.
- -?, -h, --help: Print the short usage text.
- --silent: Hide console output. Errors still set exit code 1.
- --log FILE: Also write the output to a file. A missing folder is created.
- --definition FILE: The definition; default .reviewmark.yaml.
- --lint: Check the definition (more in [[configuration]]).
- --plan FILE: Write the review plan (more in [[plan-and-report]]).
- --report FILE: Write the review report.
- --depth N: First heading level of the documents, 1 to 5; default 1.
- --plan-depth N: Heading level of the plan; default --depth.
- --report-depth N: Heading level of the report; default --depth.
- --index GLOB: Index PDF review records (more in [[evidence]]). May repeat.
- --dir FOLDER: The folder to work in; default the current folder.
- --enforce: Plan or report issues are errors (more in [[enforcement]]).
- --elaborate ID: Describe one review set (more in [[elaborate]]).
- --affected FILE: Review sets that changed files touch (more in [[affected]]).
- --validate: Run the self-tests (more in [[self-validation]]).
- --results FILE: Write the self-test results as .trx or .xml.

--result also works for --results, and --affected - reads standard input.

## Order of a run

--version, when all arguments are valid, prints only the version and skips
everything else. Without it, the tool prints a banner, except for --lint and
for --affected without --help or --validate. It then handles the first of
--help, --validate, or --lint. Otherwise it writes the index, then the plan,
the report, the elaboration, and the affected list that options ask for. With
no operation it prints a short description. So this command writes the
version to the log file only:

```shell
{{tool}} --silent --log output.log --version
```

## Folder

--dir is where the tool finds .reviewmark.yaml, matches the file patterns,
scans --index paths, and writes index.json. Paths given to --definition,
--plan, and --report are used as given.

## Errors

An unknown argument, an option without its value, or a depth out of range
prints `Error: ...` and exits 1. These errors are found before --silent and
--log take effect, so they are always printed and never logged. This command
prints `Error: Unknown argument '--unknown'`:

```shell
{{tool}} --silent --unknown
```

Errors found later, such as a results file that cannot be written, follow
--silent and --log, and also exit 1.

## Exit codes

- 0: Success, also for a run with warnings only.
- 1: An error: a wrong argument, a definition error, an unknown review-set id, --enforce with issues, a failed
  self-test, a definition, evidence index, changed-file list, or file under review that cannot be read, or a plan,
  report, index, results, or log file that cannot be written (a missing folder of these files is created).

Any other failure prints `Unexpected error: ...` and ends the run abnormally
with a code other than 0 or 1 (more in [[troubleshooting]]).

## The help command

`help` is a command, not an option, and must be the first argument. --silent
and --log do not apply to it, and an unknown topic exits 2.
