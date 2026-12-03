### PathHelpers

![Indexing Structure](IndexingView.svg)

#### Purpose

`PathHelpers` is a static utility class that provides a safe path-combination primitive.
It guards against path-traversal attacks by verifying the resolved combined path remains
within the base directory, protecting the tool when it constructs file paths from
`file` fields read from externally supplied evidence index records.

#### Data Model

N/A — static utility class with no instance state.

#### Key Methods

**`PathHelpers.SafePathCombine(string basePath, string relativePath)`** → `string`

- *Parameters*:
  - `string basePath` — the root directory that the result must reside within; must not
    be null
  - `string relativePath` — the relative path to combine with `basePath`; must not be null
- *Returns*: The combined path as a string (the caller's relative or absolute style is
  preserved; the absolute form is used only for the containment check)
- *Preconditions*: Both parameters are non-null and the combined path resolves inside
  `basePath`
- *Postconditions*: Returned path is within `basePath`; throws otherwise

Algorithm:

1. Reject null inputs via `ArgumentNullException.ThrowIfNull`.
2. Combine the paths with `Path.Combine` to produce a candidate path.
3. Resolve both `basePath` and the candidate to absolute form via `Path.GetFullPath`.
4. Compute `Path.GetRelativePath(absoluteBase, absoluteCombined)`.
5. Reject the input if the relative result is `".."`, starts with `".."` followed by a
   directory-separator character, or is rooted (absolute) — any of these conditions
   indicates the combined path escapes `basePath`.

Using `Path.GetRelativePath()` after resolving to absolute form handles all traversal
patterns (`../`, embedded `/../`, absolute-path overrides) without fragile pre-combine
string inspection. The check treats `..` as an escaping segment only when it is the
complete relative result or is followed by a separator, avoiding false positives for
valid names such as `..data`.

Note: `Path.GetFullPath` normalizes `.`/`..` segments but does not resolve symlinks or
reparse points; this containment check guards against string-level traversal only.

**`PathHelpers.ParseChangedPaths(string text, string directory)`** →
`IReadOnlyList<string>`

Splits a changed-file list into entries and normalizes each with `NormalizeChangedPath()`.
A single leading byte-order mark is removed once from the whole text (stdin does not strip
it). The separator is auto-detected: if the text contains any NUL character the entries are
NUL-separated (as produced by `git -z`) and CR and LF are left inside names; otherwise
entries are separated by `\n` and one trailing `\r` is removed per entry (CRLF handling).
Entries that are empty after that are dropped; whitespace-only entries are kept as names. The
result is de-duplicated after normalization (so `a` and `./a` collapse) and sorted with
`StringComparer.Ordinal` for deterministic output. No file-system access occurs.

**`PathHelpers.NormalizeChangedPath(string rawPath, string directory)`** → `string`

Does not trim (whitespace is significant); replaces `\` with `/` only where `\` is the directory separator (Windows;
elsewhere it is an ordinary file-name character and is preserved); makes an absolute path relative to `directory` when
it lies under it (absolute paths outside `directory` are retained unchanged apart from platform separator conversion,
and `GlobMatcher.IsMatch` never matches them); and strips leading `./` segments. `..` segments are not collapsed, and an
absolute path containing a `..` segment (checked before relativizing, using `GlobMatcher.HasParentSegment`, the same
platform-specific separator rule as relative paths) is left rooted and therefore never matched, even if the traversal
would stay inside `directory`.

**`PathHelpers.EscapeRecordField(string value)`** → `string`

Escapes a field of an `--affected` output record in one left-to-right pass: `\` → `\\`,
TAB → `\t`, LF → `\n`, CR → `\r`. The escaping is reversible: a consumer scans left to right
replacing `\\`, `\t`, `\n` and `\r` with the original characters. The sentinel line
`No affected review-sets` never starts with `affected<TAB>` or `unreviewed<TAB>`, so it cannot
collide with a record. Null is rejected with `ArgumentNullException`.

**`PathHelpers.CreateParentDirectory(string filePath)`**

- *Parameters*: `string filePath` — path of an output file, absolute or relative to the current
  directory; must not be null, empty, or blank
- *Returns*: void
- *Preconditions*: None
- *Postconditions*: The folder of `filePath` exists; the file itself is not created

Resolves the full path, takes its folder, and calls `Directory.CreateDirectory()`, which creates
every missing folder and leaves an existing one as it is. A root path has no folder and is left
alone. Every output file ReviewMark writes (log, results, plan, report, and `index.json`) goes
through this method first.

#### Error Handling

| Exception | Condition |
| --- | --- |
| `ArgumentNullException` | `basePath` or `relativePath` is null |
| `ArgumentException` | Resolved path escapes `basePath` |
| `NotSupportedException` | Unsupported path format (e.g. a non-root colon on Windows); propagated without wrapping |
| `PathTooLongException` | Combined path exceeds the platform path-length limit; propagated without wrapping |
| `ArgumentNullException` | `CreateParentDirectory`: `filePath` is null |
| `ArgumentException` | `CreateParentDirectory`: `filePath` is empty, blank, or invalid |
| `IOException` | `CreateParentDirectory`: the folder cannot be created (a file has its name) |
| `UnauthorizedAccessException` | `CreateParentDirectory`: the caller may not create the folder |

#### Dependencies

- No dependencies on other ReviewMark units, subsystems, or OTS libraries — uses only
  `System.IO.Path` and `System.IO.Directory` from the .NET runtime.

#### Callers

- **`ReviewIndex.Scan()`** (Indexing subsystem) — calls `SafePathCombine()` to validate
  each PDF file path constructed from index `file` fields before opening the file,
  preventing directory-traversal attacks from maliciously crafted evidence index records
- **`Context`** (Cli), **`Validation`** (SelfTest), **`Program`**, and **`ReviewIndex.Save()`** — call
  `CreateParentDirectory()` before writing the log, results, plan, report, and index files
