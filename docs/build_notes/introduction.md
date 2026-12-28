# Introduction

This document contains the build notes for ReviewMark.

## Purpose

This document provides a record of the changes, new features, and bug fixes included in this
release of ReviewMark. It also records the versions of all tools used in the build pipeline,
providing traceability between the software artifacts and the environment that produced them.

## Scope

This build notes report covers:

- Version information and commit details for this release
- Changes and new features implemented since the previous version
- Bugs fixed in this release
- The software bill of materials (SBOM) of the package: the components it ships, grouped by license. The embedded
  CycloneDX and SPDX SBOMs conform to the NTIA 2021 minimum elements
- Versions of all tools used in the build and compliance pipeline

## Behavior Changes

ReviewMark reads `.reviewmark.yaml` as strict YAML 1.2 and no longer accepts the following input, which earlier
versions read leniently. Each is now an error at the line and column of the problem:

- **A repeated mapping key** (for example two `needs-review:` entries at the top level, or two `type:` entries in
  `evidence-source`). YAML 1.2 requires the keys of a mapping to be unique; earlier versions kept the last one. The
  error is `Duplicate key '<key>'`, at the position of the second occurrence.
- **The merge key `<<`** (for example `- <<: *base` in a review set). YAML 1.2 does not define the merge key, which
  belongs to YAML 1.1; earlier versions silently ignored it as an unknown key, so the merged fields were lost. The
  error is `The merge key '<<' is not supported (it is not defined in YAML 1.2)`.
- **A Core tag that does not match its value** (for example `id: !!int abc`, `!!bool yes`, `!!int 1_000`, `!!null x`, or
  `!!seq` on a mapping). A tag never converts text: YAML 1.2 (Core schema, section 10.3.2) allows `!!int`, `!!bool`,
  `!!float`, and `!!null` only on a scalar written in that type's form, `!!seq` only on a sequence, and `!!map` only on
  a mapping; earlier versions accepted the tag and kept the text. The error is
  `The tag 'tag:yaml.org,2002:int' does not match the value`, at the position of the node. A tag outside the Core schema
  was already refused (`Encountered an unresolved tag`). Only the nodes that ReviewMark reads are checked: a value under
  an unknown key is ignored, tag included.

## References

- [ReviewMark releases](https://github.com/demaconsulting/ReviewMark/releases)
