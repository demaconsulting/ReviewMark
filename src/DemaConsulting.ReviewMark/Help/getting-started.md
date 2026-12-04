---
title: Getting started
summary: Install the tool, describe the review sets, and write the plan and report.
aliases:
  - start
  - quickstart
  - examples
  - install
tags:
  - tutorial
order: 1
see-also:
  - configuration
  - plan-and-report
  - evidence
  - enforcement
examples:
  - name: install-local
    kind: snippet
    language: shell
    save-as: install-local.sh
    description: Add the tool to the tool manifest of a repository.
    content: |
      dotnet new tool-manifest
      dotnet tool install --local DemaConsulting.ReviewMark
  - name: ci-steps
    kind: snippet
    language: yaml
    save-as: ci-steps.yaml
    description: GitHub Actions steps that set up .NET and run the tool.
    content: |
      - name: Check out the repository
        uses: actions/checkout@v4
      - name: Set up .NET 10
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: 10.x
      - name: Restore the local .NET tools
        run: dotnet tool restore
      - name: Run {{tool}}
        run: >-
          dotnet {{tool}} --definition .reviewmark.yaml
          --plan plan.md --report report.md --enforce
  - name: version
    kind: command
    language: shell
    description: Print the version and exit.
    content: '{{tool}} --version'
  - name: lint
    kind: command
    language: shell
    description: Check .reviewmark.yaml. Prints nothing when it is valid.
    content: '{{tool}} --lint'
  - name: plan
    kind: command
    language: shell
    description: Write the review plan to plan.md.
    content: '{{tool}} --plan plan.md'
    expect: 'Review plan written to plan.md'
  - name: report
    kind: command
    language: shell
    description: Write the review report to report.md.
    content: '{{tool}} --report report.md'
    expect: 'Review report written to report.md'
  - name: topic
    kind: command
    language: shell
    description: Print a help topic, here the configuration file.
    content: '{{tool}} help configuration'
    expect: 'needs-review'
---
{{tool}} groups the files of a project into review sets, fingerprints their
content, and checks that a current review record exists for every set. It
writes a review plan and a review report for compliance documents, and can
fail a CI build when a review is missing or out of date. It writes only the
files that options name (creating their folders), index.json for --index, and
a temporary folder that --validate uses.

1. Install it in your repository as a local tool (needs the .NET 10 SDK or
   later). A local tool runs as `dotnet {{tool}}`, as in every command below:

   ```shell
   dotnet new tool-manifest
   dotnet tool install --local DemaConsulting.ReviewMark
   dotnet {{tool}} --version
   ```

2. Describe the review sets in .reviewmark.yaml in the root of the
   repository: which files need review, how they are grouped, and where the
   review records are (more in [[configuration]]). Check it; a valid file
   prints nothing:

   ```shell
   dotnet {{tool}} --lint
   ```

3. Write the review plan, which shows every review set and any file that
   needs review but is in no set, and the review report, the status of every
   set (more in [[plan-and-report]]):

   ```shell
   dotnet {{tool}} --plan plan.md
   dotnet {{tool}} --report report.md
   ```

4. Record reviews. Review a set, save the record as a PDF with its
   fingerprint in the Keywords, and index the records (more in
   [[evidence]]).

5. Enforce in CI. Add --enforce so that a missing or out-of-date review fails
   the build (more in [[enforcement]]).

The other topics write commands as `{{tool}} ...`, the global form; with a
local tool, start them with `dotnet {{tool}}`. Print a topic with
`{{tool}} help TOPIC`, find one with `{{tool}} help --search WORDS`, and add
--json to get any help answer as JSON.

## Install details

Skip `dotnet new tool-manifest` when .config/dotnet-tools.json already exists,
and commit that file. In GitHub Actions, set up .NET 10 with
actions/setup-dotnet, run `dotnet tool restore`, and then run
`dotnet {{tool}}` (full steps: [[#ci-steps]]).

For one machine, install it globally and run it as {{tool}}, without the
`dotnet` prefix:

```shell
dotnet tool install -g DemaConsulting.ReviewMark
```

This help describes {{tool}} {{version}}.
