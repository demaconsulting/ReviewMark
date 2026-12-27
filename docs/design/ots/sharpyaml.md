## SharpYaml

SharpYaml is the YAML parsing library for .NET used by the Configuration subsystem to read `.reviewmark.yaml`
configuration files.

### Purpose

SharpYaml was chosen because it exposes a node tree (mappings, sequences, and scalars) and parsing events in which
every node and every syntax error carries a line and column; because the tree and the events do not rely on reflection;
and because it lets the reader bound what it reads: a nesting limit, a limit on alias expansion, and the YAML 1.2 Core
schema. It is faster and uses less memory than the library it replaced, which has no limit on nesting (a deeply nested
file overflows the stack, which ends the process and cannot be caught). It is a runtime dependency that ships with the
tool.

### Features Used

- **`YamlSerializer.Deserialize<YamlElement>(string, YamlSerializerOptions)`**: builds the node tree of the first
  document, with `MaxDepth`, `MaxAliasExpansion`, and `Schema = YamlSchemaKind.Core` set explicitly
- **`YamlMapping`, `YamlSequence`, and `YamlValue`**: traversed by the reader to fill the raw configuration model and to
  read the written text of scalars (identifiers, titles, glob patterns, and locations)
- **The `Scalar`, `MappingStart`, and `SequenceStart` events of a node**: give the zero-based start `Mark` (line and
  column) of each node, and its tag, for the positions of diagnostics
- **`Parser.CreateParser(TextReader, int)` and its events**: read the whole text with the same nesting limit, without
  building a tree, to find a syntax error in any document, a second document, and a mapping key that is an alias or a
  collection
- **`SharpYaml.YamlException`** (`Reason` and `Start`): the exception type for every parse failure, including the ones
  that the reader raises itself; caught at the Configuration subsystem boundary

Deliberately not used: the unbounded model loader (`YamlStream.Load`), which has no limit on alias expansion; the
overloads that take a `Stream`, which decode strictly and throw for a byte that is not UTF-8; and the typed
deserializer, which rejects a repeated key and a tag that ReviewMark has always accepted or refused differently, and
would hide node positions.

### Integration Pattern

`ReviewMarkYamlReader`, a file-local class inside `ReviewMarkConfiguration.cs`, is the only code that uses SharpYaml.
`ReviewMarkConfigurationHelpers.DeserializeRaw()` calls it with the `.reviewmark.yaml` text, which has been read from
disk as a string. No state is shared between loads, nothing needs disposal or initialization, and no SharpYaml type
appears in a public signature. The deserialization models are private `file sealed class` types declared inside
`ReviewMarkConfiguration.cs` that mirror the raw YAML structure and form no part of the public API.

1. The text is given to SharpYaml as a string. The nesting limit is 64 levels, on the event parser and on the
   deserializer, and the alias expansion limit is 100,000 nodes; both are stated explicitly because a fresh
   `YamlSerializerOptions` means the defaults of the library. The nesting limit is the only protection between a hostile
   file and a stack overflow.
2. `Deserialize` reads the first document and ignores the rest, and an alias used as a mapping key is
   indistinguishable from the scalar it copies. The reader therefore reads the whole text as events first: a syntax
   error in the first document (or before the second one starts) fails the load, a second document is refused at the
   position where it starts, before its content is read (as it always has been), and a mapping key that is an
   alias or a collection is refused at its position (an alias is not a `NodeEvent` in SharpYaml, so it is checked
   explicitly). The tree is built next.
3. The tree is read by enumeration, in document order, because a mapping that repeats a key throws for every keyed
   lookup. A key that a mapping repeats is not an error: every occurrence is read and the last one wins. Keys are
   matched by their text, so a quoted key matches. An unknown key is ignored with its value, and a YAML merge key
   (`<<`) is an ordinary unknown key and is not expanded.
4. A scalar becomes a string as written (`123`, `yes`, and `010` are those strings); a plain `~`, `null`, or empty
   scalar, or one tagged as null, is a null value. A tag outside the seven tags of the YAML Core schema (`null`, `bool`,
   `int`, `float`, `str`, `seq`, and `map`) on a node that is read is refused
   at the node, as an unresolved tag. A node of the wrong kind (a scalar where a list is expected, or the reverse) is
   refused at the node.
5. A `YamlException` is caught in `DeserializeRaw()` and reported with its one-based line and column, and its `Reason`
   rather than its message, because the message starts with a position of its own. `Load()` turns it into an error issue
   located at `file:line:column`, and `Parse()` throws an `ArgumentException`. Marks count from zero; the reader
   converts them to the one-based line and column of a diagnostic in one place.

The package version is an exact pin because the behavior that the reader relies on (the limits, the reasons and
positions of errors) can change between releases. An upgrade is a deliberate change that, in the same change, reviews
the license in the package SBOM and the license conclusion of the project file, and updates this design, the OTS
requirements, and the verification evidence.

### Version

ReviewMark uses the SharpYaml version referenced in `DemaConsulting.ReviewMark.csproj`, an exact pin.
