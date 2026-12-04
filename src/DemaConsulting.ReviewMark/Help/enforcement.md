---
title: Enforce reviews in CI
summary: Fail a build when a file is uncovered or a review is not current.
aliases:
  - enforce
  - ci
  - pipeline
tags:
  - tutorial
order: 8
see-also:
  - plan-and-report
  - evidence
  - getting-started
examples:
  - name: warn
    kind: command
    language: shell
    description: Without --enforce, issues are warnings. Exits 0.
    content: '{{tool}} --report report.md'
    expect: 'Warning: Review report has review issues.'
  - name: enforce
    kind: command
    language: shell
    description: With --enforce, issues are errors. Exits 1.
    content: '{{tool}} --plan plan.md --report report.md --enforce'
    exit: 1
    expect: 'Review report has review issues.'
---
--enforce turns review issues into a failed build. An issue is a file that
needs review but is in no review set, or a review set that is not Current
(more in [[plan-and-report]]). With --enforce, the plan and report are still
written, but an issue is an error and the exit code is 1:

```shell
{{tool}} --plan plan.md --report report.md --enforce
```

Without --enforce, the documents are written, their issues are warnings such
as `Warning: Review report has review issues.`, and the exit code is 0. Start
with warnings while the first reviews are recorded, and add --enforce once
every set is Current.

## CI recipe

1. Install the tool in CI: restore the local tool manifest and run the tool
   as `dotnet {{tool}}` (more in [[getting-started]]).
2. Give it the evidence. For a `url` evidence source, map the CI secrets to
   the environment variables that `credentials` names, so that the index can
   be downloaded (more in [[evidence]]).
3. Write the documents and enforce, then publish the two files with the other
   compliance documents of the build:

   ```shell
   dotnet tool restore
   dotnet {{tool}} --plan plan.md --report report.md --enforce
   ```

4. Fix a failure. Add a review set or a `!` pattern for an uncovered file. For
   a review set that is not Current, run --elaborate ID, review the set, and
   add its record to the index.
