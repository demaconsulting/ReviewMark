---
title: Errors and fixes
summary: How to fix the common error messages and review problems.
aliases:
  - errors
  - problems
tags:
  - troubleshooting
order: 10
see-also:
  - command-line
  - configuration
  - evidence
examples:
  - name: help-not-first
    kind: command
    language: shell
    description: help after an option is an unknown argument. Exits 1.
    content: '{{tool}} --plan plan.md help'
    exit: 1
    expect: "Error: Unknown argument 'help'"
  - name: depth-range
    kind: command
    language: shell
    description: A heading depth above 5. Exits 1.
    content: '{{tool}} --plan plan.md --depth 6'
    exit: 1
    expect: '--depth cannot be greater than 5'
  - name: missing-definition
    kind: command
    language: shell
    description: A definition file that does not exist. Exits 1.
    content: '{{tool}} --plan plan.md --definition missing.yaml'
    exit: 1
    expect: 'missing.yaml: error:'
  - name: no-index-definition
    kind: source
    language: yaml
    save-as: no-index.yaml
    description: A definition whose evidence index does not exist.
    content: |
      ---
      evidence-source:
        type: fileshare
        location: no-index.json

      reviews:
        - id: Core-Logic
          title: Review that the core logic is correct
          paths:
            - "src/Core/**/*.cs"
  - name: missing-index
    kind: command
    language: shell
    description: A report whose evidence index is missing. Exits 1.
    content: '{{tool}} --definition no-index.yaml --report report.md'
    exit: 1
    expect: 'Failed to read review index file'
---
Find the message you see, then apply the fix below it. Errors are printed to
standard error and set exit code 1. A file that cannot be read or written is
such an error; the folder of an output file is created when it is missing.

## Wrong arguments

- `Unknown argument 'ARG'`: Check the spelling (more in [[command-line]]). `help` must be the first argument
  (example: [[#help-not-first]]).
- `requires a ... argument`: The option needs a value after it.
- `cannot be greater than 5`: Depths are 1 to 5 (example: [[#depth-range]]).
- `--affected cannot be combined with ...`: Run --affected on its own.

## Definition errors

- `Could not find file`: There is no .reviewmark.yaml in the folder, or the --definition path is wrong (example:
  [[#missing-definition]]).
- `FILE:LINE:COLUMN: error:`: A YAML syntax error at that place.
- `is missing a required 'id' field` and similar: Add the key (more in [[configuration]]).
- `environment variable 'NAME' is not set`: Set the variable that `location` uses, or write `$${` for a literal `${`.

## Evidence errors

- `Failed to read review index file`: The `fileshare` index does not exist. A relative `location` is relative to the
  definition file. Run --index or fix the path. The error stops the report even without --enforce (example:
  [[#missing-index]]).
- `Failed to download review index`: The `url` cannot be reached or returned an error. Check the address and the
  `credentials` variables; without both of them set, no credentials are sent.
- `Skipping 'FILE'`: A PDF lacks one of the four Keywords, or cannot be read (more in [[evidence]]).

## Review problems

- A set is Stale: Any change to the content of one of its files makes it Stale. Review it again and record the new
  fingerprint.
- Files are uncovered: Add them to a review set, or exclude them from `needs-review` with a `!` pattern.
- `No review set found with ID`: The --elaborate id is not in the definition; ids are compared exactly.

## Unexpected errors

A line `Unexpected error: ...` ends the run abnormally; it is a defect, so
please report it.
