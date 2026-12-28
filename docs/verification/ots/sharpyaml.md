## SharpYaml

### Verification Approach

ReviewMark uses SharpYaml, at the exact version referenced from `DemaConsulting.ReviewMark.csproj`, to read
`.reviewmark.yaml` content in the Configuration subsystem. The integration surface is `ReviewMarkYamlReader`, which
`ReviewMarkConfigurationHelpers.DeserializeRaw()` calls: it reads the whole text as parsing events with a nesting limit,
builds the node tree of the first document with explicit limits, and fills the raw model by enumeration so that
hyphenated YAML keys such as `needs-review` and `evidence-source` bind to it. A failure is caught as `YamlException` and
converted into a user-visible diagnostic with a one-based line and column. The library has no self-validation mode and
is never mocked. Fitness for intended use is verified in two ways: pin tests in
`test/OtsSoftwareTests/SharpYamlTests.cs`, which call the public API of the library directly, with explicit options and
never the unbounded model loader, to record the behaviors that ReviewMark depends on and its own tests cannot show on
their own (the fixed limits, the lenient places that ReviewMark guards itself, and the zero-based marks); and the
companion configuration tests in `test/DemaConsulting.ReviewMark.Tests/Configuration/ReviewMarkConfigurationTests.cs`,
which run the real configuration load with the real library. Both run in the `dotnet test` step of the `build` matrix
job of `build.yaml`, on every operating system and .NET version of the matrix, and publish TRX evidence to `artifacts/`.
A SharpYaml upgrade that changes one of the pinned behaviors fails the pin tests first;
`SharpYaml_Assembly_IsTheReviewedVersion` fails on every version bump, so that an upgrade re-runs the tests and revisits
the OTS documents and the SBOM license conclusion on purpose. No project-specific issues have been observed in this
validated integration surface.

### Test Scenarios

**SharpYamlNodeTree**: A well-formed `.reviewmark.yaml` text is deserialized into a node tree that exposes the text,
style, tag, and zero-based start position of each scalar, sequence, and mapping, so the Configuration subsystem can
build a usable `ReviewMarkConfiguration`. Scalars stay the text that was written (`010` and `yes` are strings and a
quoted `'null'` is not a null), a key with no value is an empty plain scalar, a merge key is an ordinary key, an alias
is a copy of its anchor that keeps the anchor position, and a mapping that repeats a key loads with its entries in
document order while a keyed lookup of it throws. This scenario is tested by `SharpYaml_Assembly_IsTheReviewedVersion`,
`SharpYaml_Deserialize_NodeTree_HasScalarSequenceMappingAndZeroBasedMarks`,
`SharpYaml_Deserialize_ScalarText_IsKeptAsWritten`, `SharpYaml_Deserialize_KeyWithNoValue_IsEmptyPlainScalar`,
`SharpYaml_Deserialize_CustomTag_IsAcceptedAndExposedOnTheNode`, `SharpYaml_Deserialize_MergeKey_IsAnOrdinaryKey`,
`SharpYaml_Deserialize_Alias_IsCopyThatKeepsPositionOfAnchor`, and
`SharpYaml_YamlMapping_DuplicateKey_LoadsButLookupThrowsArgumentException`; and, through the real configuration load, by
`ReviewMarkConfiguration_Parse_ValidYaml_ReturnsConfiguration`,
`ReviewMarkConfiguration_Parse_NeedsReviewPatterns_ParsedCorrectly`,
`ReviewMarkConfiguration_Parse_EvidenceSource_ParsedCorrectly`, `ReviewMarkConfiguration_Parse_Reviews_ParsedCorrectly`,
`ReviewMarkConfiguration_Parse_NoneEvidenceSource_ParsedCorrectly`,
`ReviewMarkConfiguration_Parse_AnchorAndAlias_ResolveToAnchoredValue`,
`ReviewMarkConfiguration_Parse_UnknownKeys_AreIgnored`, and
`ReviewMarkConfiguration_Parse_ScalarValues_AreKeptAsWritten`.

**SharpYamlEvents**: The parser exposes every document of a stream with its position, and every alias as an
`AnchorAlias` event, which is not a `NodeEvent`, with its name and position, so ReviewMark can refuse a second document
and an alias used as a key. Malformed text, an alias of an unknown anchor, and a control character fail with a
`YamlException` that carries a reason and a zero-based position, and ReviewMark turns that failure into a deterministic
configuration issue at a one-based line and column instead of accepting invalid input. The deserializer reads only the
first document, so a malformed later document is not seen by it. The events carry the text of every key, so ReviewMark
refuses, at its position, a key that its mapping already holds and the merge key `<<`, neither of which the tree
reports, and a Core tag that does not match its node (`!!int abc`), which neither the parser nor the tree checks. This
scenario is tested by `SharpYaml_Deserialize_MalformedSecondDocument_IsIgnored`,
`SharpYaml_Deserialize_UnknownAlias_ThrowsYamlException`,
`SharpYaml_Parser_Aliases_AreAnchorAliasEventsAndNotNodeEvents`, `SharpYaml_Parser_DocumentsAndSyntaxErrors_Reported`,
`SharpYaml_Parser_ControlCharacter_ThrowsYamlException`,
`ReviewMarkConfiguration_Load_InvalidYaml_ReturnsNullConfigWithErrorIssue`,
`ReviewMarkConfiguration_Load_SyntaxError_ReportsOneBasedPosition`,
`ReviewMarkConfiguration_Load_UnknownAlias_ReportsPosition`,
`ReviewMarkConfiguration_Load_SecondDocument_ReportsPositionOfSecondDocument`,
`ReviewMarkConfiguration_Load_MalformedSecondDocument_ReportsSecondDocumentNotSyntaxError`,
`ReviewMarkConfiguration_Load_AliasOrCollectionAsKey_ReportsPosition`,
`ReviewMarkConfiguration_Load_RepeatedKey_ReportsPositionOfSecondOccurrence`,
`ReviewMarkConfiguration_Load_MergeKey_ReportsPosition`,
`ReviewMarkConfiguration_Load_Tags_CoreAcceptedOthersRefusedWithPosition`,
`ReviewMarkConfiguration_Load_CoreTagMismatch_ReportsPosition`,
`ReviewMarkConfiguration_Parse_CoreTagMatchingValue_KeepsTextAsWritten`,
`ReviewMarkConfiguration_Parse_MismatchedTagUnderUnknownKey_IsIgnored`,
`ReviewMarkConfiguration_Load_ValueOfWrongShape_ReportsPositionOfValue`, and
`ReviewMarkConfiguration_Load_EmptyDocument_ReportsEmptyConfiguration`.

**SharpYamlLimits**: A text nested beyond 64 levels, and a document whose aliases expand to more than 100,000 nodes,
fail with a `YamlException` that names the limit and carries a position, both when the events are read and when the tree
is built; a text nested 100,000 levels deep fails the same way and the test process survives. The nesting inputs are
modest (one level past the limit) except where the stack overflow is the point. This scenario is tested by
`SharpYaml_Deserialize_AliasFanOut_IsBoundedByMaxAliasExpansion`,
`SharpYaml_Deserialize_NestingBeyondSixtyFour_ThrowsYamlException`,
`SharpYaml_Deserialize_NestingOneHundredThousand_FailsWithoutStackOverflow`,
`SharpYaml_Parser_NestingBeyondSixtyFour_ThrowsYamlException`,
`SharpYaml_Parser_NestingOneHundredThousand_FailsWithoutStackOverflow`,
`ReviewMarkConfiguration_Load_NestingBeyondLimit_ReportsPositionWithoutOverflow`, and
`ReviewMarkConfiguration_Load_AliasExpansionBeyondLimit_ReportsPosition`.

### Requirements Coverage

- **ReviewMark-OTS-SharpYaml-NodeModel**: SharpYaml shall deserialize the first document of a YAML text into a node
  tree of scalars, sequences, and mappings, resolving anchors and aliases and keeping the written text of every scalar.
  - *SharpYamlNodeTree*
    - `SharpYaml_Assembly_IsTheReviewedVersion`
    - `SharpYaml_Deserialize_NodeTree_HasScalarSequenceMappingAndZeroBasedMarks`
    - `SharpYaml_Deserialize_ScalarText_IsKeptAsWritten`
    - `SharpYaml_Deserialize_KeyWithNoValue_IsEmptyPlainScalar`
    - `SharpYaml_Deserialize_CustomTag_IsAcceptedAndExposedOnTheNode`
    - `SharpYaml_Deserialize_MergeKey_IsAnOrdinaryKey`
    - `SharpYaml_Deserialize_Alias_IsCopyThatKeepsPositionOfAnchor`
    - `SharpYaml_YamlMapping_DuplicateKey_LoadsButLookupThrowsArgumentException`
    - `ReviewMarkConfiguration_Parse_ValidYaml_ReturnsConfiguration`
    - `ReviewMarkConfiguration_Parse_NeedsReviewPatterns_ParsedCorrectly`
    - `ReviewMarkConfiguration_Parse_EvidenceSource_ParsedCorrectly`
    - `ReviewMarkConfiguration_Parse_Reviews_ParsedCorrectly`
    - `ReviewMarkConfiguration_Parse_NoneEvidenceSource_ParsedCorrectly`
    - `ReviewMarkConfiguration_Parse_AnchorAndAlias_ResolveToAnchoredValue`
    - `ReviewMarkConfiguration_Parse_UnknownKeys_AreIgnored`
    - `ReviewMarkConfiguration_Parse_ScalarValues_AreKeptAsWritten`
- **ReviewMark-OTS-SharpYaml-Events**: SharpYaml shall parse YAML text to parsing events with positions, and shall
  report malformed text as a `YamlException` with a reason and a position.
  - *SharpYamlEvents*
    - `SharpYaml_Deserialize_MalformedSecondDocument_IsIgnored`
    - `SharpYaml_Deserialize_UnknownAlias_ThrowsYamlException`
    - `SharpYaml_Parser_Aliases_AreAnchorAliasEventsAndNotNodeEvents`
    - `SharpYaml_Parser_DocumentsAndSyntaxErrors_Reported`
    - `SharpYaml_Parser_ControlCharacter_ThrowsYamlException`
    - `ReviewMarkConfiguration_Load_InvalidYaml_ReturnsNullConfigWithErrorIssue`
    - `ReviewMarkConfiguration_Load_SyntaxError_ReportsOneBasedPosition`
    - `ReviewMarkConfiguration_Load_UnknownAlias_ReportsPosition`
    - `ReviewMarkConfiguration_Load_SecondDocument_ReportsPositionOfSecondDocument`
    - `ReviewMarkConfiguration_Load_MalformedSecondDocument_ReportsSecondDocumentNotSyntaxError`
    - `ReviewMarkConfiguration_Load_AliasOrCollectionAsKey_ReportsPosition`
    - `ReviewMarkConfiguration_Load_RepeatedKey_ReportsPositionOfSecondOccurrence`
    - `ReviewMarkConfiguration_Load_MergeKey_ReportsPosition`
    - `ReviewMarkConfiguration_Load_Tags_CoreAcceptedOthersRefusedWithPosition`
    - `ReviewMarkConfiguration_Load_CoreTagMismatch_ReportsPosition`
    - `ReviewMarkConfiguration_Parse_CoreTagMatchingValue_KeepsTextAsWritten`
    - `ReviewMarkConfiguration_Parse_MismatchedTagUnderUnknownKey_IsIgnored`
    - `ReviewMarkConfiguration_Load_ValueOfWrongShape_ReportsPositionOfValue`
    - `ReviewMarkConfiguration_Load_EmptyDocument_ReportsEmptyConfiguration`
- **ReviewMark-OTS-SharpYaml-Limits**: SharpYaml shall refuse a text nested beyond the configured depth limit and a
  document whose aliases expand beyond the configured limit, without exhausting the stack or memory.
  - *SharpYamlLimits*
    - `SharpYaml_Deserialize_AliasFanOut_IsBoundedByMaxAliasExpansion`
    - `SharpYaml_Deserialize_NestingBeyondSixtyFour_ThrowsYamlException`
    - `SharpYaml_Deserialize_NestingOneHundredThousand_FailsWithoutStackOverflow`
    - `SharpYaml_Parser_NestingBeyondSixtyFour_ThrowsYamlException`
    - `SharpYaml_Parser_NestingOneHundredThousand_FailsWithoutStackOverflow`
    - `ReviewMarkConfiguration_Load_NestingBeyondLimit_ReportsPositionWithoutOverflow`
    - `ReviewMarkConfiguration_Load_AliasExpansionBeyondLimit_ReportsPosition`
