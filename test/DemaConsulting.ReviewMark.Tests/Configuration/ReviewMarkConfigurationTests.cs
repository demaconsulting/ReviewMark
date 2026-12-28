// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.ReviewMark.Cli;
using DemaConsulting.ReviewMark.Configuration;
using DemaConsulting.ReviewMark.Indexing;

namespace DemaConsulting.ReviewMark.Tests.Configuration;

/// <summary>
///     Unit tests for <see cref="ReviewMarkConfiguration" />, <see cref="EvidenceSource" />,
///     and <see cref="ReviewSet" />.
/// </summary>
[Collection("ConsoleTests")]
public sealed class ReviewMarkConfigurationTests : IDisposable
{
    /// <summary>
    ///     Sample minimal YAML used by several parse tests.
    /// </summary>
    private const string MinimalYaml = """
        needs-review:
          - "**/*.cs"
        evidence-source:
          type: url
          location: https://reviews.example.com/
        reviews:
          - id: Core-Logic
            title: Review of core business logic
            paths:
              - "src/**/*.cs"
        """;

    /// <summary>
    ///     Unique temporary directory created before each test and deleted after.
    /// </summary>
    private readonly string _testDirectory;

    /// <summary>
    ///     Initializes a new instance of <see cref="ReviewMarkConfigurationTests" />.
    /// </summary>
    public ReviewMarkConfigurationTests()
    {
        _testDirectory = PathHelpers.SafePathCombine(Path.GetTempPath(), $"ReviewMarkConfigurationTests_{Guid.NewGuid()}");
        Directory.CreateDirectory(_testDirectory);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    ///     YAML with two review sets and a needs-review filter used by the affected tests.
    /// </summary>
    private const string AffectedYaml = """
        needs-review:
          - "src/**/*.cs"
          - "docs/**/*.md"
        evidence-source:
          type: none
        reviews:
          - id: Core Logic
            title: Core
            paths:
              - "src/Core/**/*.cs"
          - id: Docs
            title: Docs
            paths:
              - "docs/**/*.md"
              - "!docs/draft/**"
        """;

    /// <summary>
    ///     Test that changed files map to the review sets whose paths match them, in definition order.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_GetAffectedReviewSets_MatchingFiles_ReturnsSetsInDefinitionOrder()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse(AffectedYaml);

        // Act — the files do not exist on disk (deleted files must still match)
        var result = config.GetAffectedReviewSets(["docs/b.md", "src/Core/Z.cs", "src/Core/A.cs"]);

        // Assert
        Assert.Collection(
            result.ReviewSets,
            s =>
            {
                Assert.Equal("Core Logic", s.Id);
                Assert.Equal(["src/Core/A.cs", "src/Core/Z.cs"], s.Files);
            },
            s =>
            {
                Assert.Equal("Docs", s.Id);
                Assert.Equal(["docs/b.md"], s.Files);
            });
        Assert.Empty(result.Unreviewed);
    }

    /// <summary>
    ///     Test that files needing review but belonging to no review set are unreviewed.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_GetAffectedReviewSets_NeedsReviewFileInNoSet_IsUnreviewed()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse(AffectedYaml);

        // Act — draft doc is excluded from Docs, src/Other is in no set
        var result = config.GetAffectedReviewSets(["docs/draft/x.md", "src/Other/O.cs"]);

        // Assert
        Assert.Empty(result.ReviewSets);
        Assert.Equal(["docs/draft/x.md", "src/Other/O.cs"], result.Unreviewed);
    }

    /// <summary>
    ///     Test that files outside needs-review are ignored and empty input yields an empty result.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_GetAffectedReviewSets_NotNeedingReviewOrEmpty_ReturnsEmpty()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse(AffectedYaml);

        // Act
        var ignored = config.GetAffectedReviewSets(["bin/out.dll", "README.txt"]);
        var empty = config.GetAffectedReviewSets([]);

        // Assert
        Assert.Empty(ignored.ReviewSets);
        Assert.Empty(ignored.Unreviewed);
        Assert.Empty(empty.ReviewSets);
        Assert.Empty(empty.Unreviewed);
    }

    /// <summary>
    ///     Test that context-only matches do not make a review set affected.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_GetAffectedReviewSets_ContextOnlyMatch_NotAffected()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse("""
            needs-review:
              - "**/*.cs"
            evidence-source:
              type: none
            context:
              - "ctx/**"
            reviews:
              - id: A
                title: A
                paths:
                  - "src/**/*.cs"
                context:
                  - "ref/**/*.cs"
            """);

        // Act
        var result = config.GetAffectedReviewSets(["ref/R.cs"]);

        // Assert — ref/R.cs needs review but is only context, so it is unreviewed, not affecting A
        Assert.Empty(result.ReviewSets);
        Assert.Equal(["ref/R.cs"], result.Unreviewed);
    }

    /// <summary>
    ///     Test that a null path list is rejected.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_GetAffectedReviewSets_NullPaths_ThrowsArgumentNullException()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse(AffectedYaml);

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => config.GetAffectedReviewSets(null!));
    }

    /// <summary>
    ///     Test that passing null yaml throws <see cref="ArgumentNullException" />.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_NullYaml_ThrowsArgumentNullException()
    {
        // Arrange
        string? yaml = null;

        // Act & Assert
#pragma warning disable CS8604 // Possible null reference argument — intentional for this test
        Assert.Throws<ArgumentNullException>(() =>
            ReviewMarkConfiguration.Parse(yaml!));
#pragma warning restore CS8604
    }

    /// <summary>
    ///     Test that valid YAML is parsed without throwing.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_ValidYaml_ReturnsConfiguration()
    {
        // Arrange — uses MinimalYaml constant defined at class level

        // Act
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);

        // Assert — a non-null configuration is returned from valid YAML
        Assert.NotNull(config);
    }

    /// <summary>
    ///     Test that needs-review patterns are parsed correctly.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_NeedsReviewPatterns_ParsedCorrectly()
    {
        // Arrange
        var yaml = """
            needs-review:
              - "**/*.cs"
              - "**/*.yaml"
              - "!**/obj/**"
            evidence-source:
              type: url
              location: https://reviews.example.com/
            """;

        // Act
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Assert — all three patterns are present and in order
        Assert.Equal(3, config.NeedsReviewPatterns.Count());
        Assert.Equal("**/*.cs", config.NeedsReviewPatterns[0]);
        Assert.Equal("**/*.yaml", config.NeedsReviewPatterns[1]);
        Assert.Equal("!**/obj/**", config.NeedsReviewPatterns[2]);
    }

    /// <summary>
    ///     Test that the evidence-source block is parsed correctly.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceSource_ParsedCorrectly()
    {
        // Arrange — uses MinimalYaml constant defined at class level

        // Act
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);

        // Assert — evidence-source type, location, and absent credentials are parsed correctly
        Assert.Equal("url", config.EvidenceSource.Type);
        Assert.Equal("https://reviews.example.com/", config.EvidenceSource.Location);
        Assert.Null(config.EvidenceSource.UsernameEnv);
        Assert.Null(config.EvidenceSource.PasswordEnv);
    }

    /// <summary>
    ///     Test that the reviews list is parsed correctly.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_Reviews_ParsedCorrectly()
    {
        // Arrange — uses MinimalYaml constant defined at class level

        // Act
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);

        // Assert — one review set with expected id, title, and path
        Assert.Single(config.Reviews);
        var review = config.Reviews[0];
        Assert.Equal("Core-Logic", review.Id);
        Assert.Equal("Review of core business logic", review.Title);
        Assert.Single(review.Paths);
        Assert.Equal("src/**/*.cs", review.Paths[0]);
    }

    /// <summary>
    ///     Test that evidence-source credentials are parsed correctly when present.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceSourceWithCredentials_ParsedCorrectly()
    {
        // Arrange
        var yaml = """
            evidence-source:
              type: url
              location: https://reviews.example.com/
              credentials:
                username-env: REVIEWMARK_USER
                password-env: REVIEWMARK_TOKEN
            """;

        // Act
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Assert — credential environment variable names are parsed correctly
        Assert.Equal("REVIEWMARK_USER", config.EvidenceSource.UsernameEnv);
        Assert.Equal("REVIEWMARK_TOKEN", config.EvidenceSource.PasswordEnv);
    }

    /// <summary>
    ///     Test that GetNeedsReviewFiles returns files matching the needs-review patterns.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_GetNeedsReviewFiles_ReturnsMatchingFiles()
    {
        // Arrange — a configuration with a .cs pattern; one .cs and one .txt file in the test directory
        var yaml = """
            needs-review:
              - "**/*.cs"
            evidence-source:
              type: url
              location: https://reviews.example.com/
            """;
        var config = ReviewMarkConfiguration.Parse(yaml);
        File.WriteAllText(PathHelpers.SafePathCombine(_testDirectory, "Program.cs"), "class Program {}");
        File.WriteAllText(PathHelpers.SafePathCombine(_testDirectory, "readme.txt"), "readme");

        // Act
        var files = config.GetNeedsReviewFiles(_testDirectory);

        // Assert — only the .cs file is returned
        Assert.Single(files);
        Assert.Contains("Program.cs", files);
    }

    /// <summary>
    ///     Test that the fingerprint is identical when the same content is present in two directories.
    /// </summary>
    [Fact]
    public void ReviewSet_GetFingerprint_SameContent_ReturnsSameFingerprint()
    {
        // Arrange — two subdirectories with identical file content
        var dir1 = PathHelpers.SafePathCombine(_testDirectory, "dir1");
        var dir2 = PathHelpers.SafePathCombine(_testDirectory, "dir2");
        Directory.CreateDirectory(dir1);
        Directory.CreateDirectory(dir2);
        File.WriteAllText(PathHelpers.SafePathCombine(dir1, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(dir1, "B.cs"), "class B {}");
        File.WriteAllText(PathHelpers.SafePathCombine(dir2, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(dir2, "B.cs"), "class B {}");

        var reviewSet = new ReviewSet("Test", "Test Review", ["**/*.cs"], []);

        // Act
        var fp1 = reviewSet.GetFingerprint(dir1);
        var fp2 = reviewSet.GetFingerprint(dir2);

        // Assert — identical content produces identical fingerprints
        Assert.Equal(fp1, fp2);
    }

    /// <summary>
    ///     Test that the fingerprint changes when file content changes.
    /// </summary>
    [Fact]
    public void ReviewSet_GetFingerprint_DifferentContent_ReturnsDifferentFingerprint()
    {
        // Arrange — two subdirectories with different file content
        var dir1 = PathHelpers.SafePathCombine(_testDirectory, "dir1");
        var dir2 = PathHelpers.SafePathCombine(_testDirectory, "dir2");
        Directory.CreateDirectory(dir1);
        Directory.CreateDirectory(dir2);
        File.WriteAllText(PathHelpers.SafePathCombine(dir1, "A.cs"), "class A { int x = 1; }");
        File.WriteAllText(PathHelpers.SafePathCombine(dir2, "A.cs"), "class A { int x = 2; }");

        var reviewSet = new ReviewSet("Test", "Test Review", ["**/*.cs"], []);

        // Act
        var fp1 = reviewSet.GetFingerprint(dir1);
        var fp2 = reviewSet.GetFingerprint(dir2);

        // Assert — different content produces different fingerprints
        Assert.NotEqual(fp1, fp2);
    }

    /// <summary>
    ///     Test that renaming a file does not change the fingerprint (content-based, not path-based).
    /// </summary>
    [Fact]
    public void ReviewSet_GetFingerprint_RenameFile_ReturnsSameFingerprint()
    {
        // Arrange — two subdirectories where one file differs only in name but has identical content
        var dir1 = PathHelpers.SafePathCombine(_testDirectory, "dir1");
        var dir2 = PathHelpers.SafePathCombine(_testDirectory, "dir2");
        Directory.CreateDirectory(dir1);
        Directory.CreateDirectory(dir2);

        // dir1 has OriginalName.cs; dir2 has the same content under RenamedFile.cs
        const string content = "class SameContent {}";
        File.WriteAllText(PathHelpers.SafePathCombine(dir1, "OriginalName.cs"), content);
        File.WriteAllText(PathHelpers.SafePathCombine(dir2, "RenamedFile.cs"), content);

        var reviewSet = new ReviewSet("Test", "Test Review", ["**/*.cs"], []);

        // Act
        var fp1 = reviewSet.GetFingerprint(dir1);
        var fp2 = reviewSet.GetFingerprint(dir2);

        // Assert — renaming should not affect the content-based fingerprint
        Assert.Equal(fp1, fp2);
    }

    /// <summary>
    ///     Test that Load returns null configuration with an error issue when the file does not exist.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_NonExistentFile_ReturnsNullConfigWithErrorIssue()
    {
        // Arrange — a path within the test directory that does not exist
        var nonExistentPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");

        // Act
        var result = ReviewMarkConfiguration.Load(nonExistentPath);

        // Assert — configuration is null and one error issue is reported
        Assert.Null(result.Configuration);
        Assert.Single(result.Issues);
        Assert.Equal(LintSeverity.Error, result.Issues[0].Severity);
    }

    /// <summary>
    ///     Test that Load returns null configuration with an error issue naming file and line when YAML is invalid.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_InvalidYaml_ReturnsNullConfigWithErrorIssue()
    {
        // Arrange — write a configuration file with invalid YAML syntax
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, "{{{invalid yaml");

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert — configuration is null, one error issue naming file and line
        Assert.Null(result.Configuration);
        Assert.Single(result.Issues);
        Assert.Equal(LintSeverity.Error, result.Issues[0].Severity);
        Assert.Contains(".reviewmark.yaml", result.Issues[0].Location);
        Assert.Contains("at line", result.Issues[0].Description);
    }

    /// <summary>
    ///     Test that a key that a mapping repeats is an error at the position of the second occurrence, at every level
    ///     (a repeated key is not allowed in YAML 1.2), and that Parse reports it as an
    ///     <see cref="ArgumentException" />.
    /// </summary>
    [Theory]
    [InlineData("needs-review: [\"a/**\"]\nneeds-review: [\"b/**\"]\nevidence-source:\n  type: none\n", 2, 1, "needs-review")]
    [InlineData("evidence-source:\n  type: none\n  type: url\n  location: https://reviews.example.com/\n", 3, 3, "type")]
    [InlineData("evidence-source:\n  type: none\nreviews:\n  - id: R1\n    id: R2\n    title: T\n    paths: [\"a/**\"]\n", 5, 5, "id")]
    [InlineData("evidence-source: {type: none, type: url}\n", 1, 31, "type")]
    [InlineData("evidence-source:\n  type: none\nfuture:\n  a: 1\n  \"a\": 2\n", 5, 3, "a")]
    public void ReviewMarkConfiguration_Load_RepeatedKey_ReportsPositionOfSecondOccurrence(
        string yaml,
        int line,
        int column,
        string key)
    {
        // Arrange
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, yaml);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);
        var ex = Assert.Throws<ArgumentException>(() => ReviewMarkConfiguration.Parse(yaml));

        // Assert — the load fails at the second occurrence, and Parse reports the same position
        Assert.Null(result.Configuration);
        var issue = Assert.Single(result.Issues);
        Assert.EndsWith($":{line}:{column}", issue.Location);
        Assert.Equal($"at line {line}, column {column}: Duplicate key '{key}'", issue.Description);
        Assert.Contains($"line {line}, column {column}", ex.Message);
    }

    /// <summary>
    ///     Test that an anchor and an alias resolve to the anchored value.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_AnchorAndAlias_ResolveToAnchoredValue()
    {
        // Arrange — the list of needs-review is anchored and reused as the global context
        const string yaml = "needs-review: &p [\"a/**\"]\ncontext: *p\nevidence-source:\n  type: none\n";

        // Act
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Assert — both lists hold the anchored value
        Assert.Equal(["a/**"], config.NeedsReviewPatterns);
        Assert.Equal(["a/**"], config.GlobalContext);
    }

    /// <summary>
    ///     Test that a YAML merge key (<c>&lt;&lt;</c>) is an error at its position, wherever it is used and
    ///     whatever it merges (YAML 1.2 does not define it), and that Parse reports it as an
    ///     <see cref="ArgumentException" />.
    /// </summary>
    [Theory]
    [InlineData("evidence-source:\n  type: none\nbase: &b\n  title: Merged\n  paths: [\"a/**\"]\nreviews:\n  - <<: *b\n    id: R1\n", 7, 5)]
    [InlineData("<<: {needs-review: [\"a/**\"]}\nevidence-source:\n  type: none\n", 1, 1)]
    [InlineData("evidence-source:\n  <<: {type: none}\n", 2, 3)]
    [InlineData("evidence-source:\n  type: none\nfuture: {<<: 1}\n", 3, 10)]
    [InlineData("evidence-source:\n  type: none\n\"<<\": 1\n", 3, 1)]
    public void ReviewMarkConfiguration_Load_MergeKey_ReportsPosition(string yaml, int line, int column)
    {
        // Arrange
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, yaml);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);
        var ex = Assert.Throws<ArgumentException>(() => ReviewMarkConfiguration.Parse(yaml));

        // Assert — the load fails at the merge key, and Parse reports the same position
        Assert.Null(result.Configuration);
        var issue = Assert.Single(result.Issues);
        Assert.EndsWith($":{line}:{column}", issue.Location);
        Assert.Equal(
            $"at line {line}, column {column}: The merge key '<<' is not supported (it is not defined in YAML 1.2)",
            issue.Description);
        Assert.Contains($"line {line}, column {column}", ex.Message);
    }

    /// <summary>
    ///     Test that unknown keys are ignored together with their values, at every level.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_UnknownKeys_AreIgnored()
    {
        // Arrange — unknown keys at the top level, in the evidence-source block and in a review set
        const string yaml = "future: {a: [1, 2], b: !custom x}\nneeds-review: [\"a/**\"]\n" +
                            "evidence-source:\n  type: none\n  extra: [1]\n" +
                            "reviews:\n  - id: R1\n    title: T\n    paths: [\"a/**\"]\n    owner: someone\n";

        // Act
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Assert — the known fields are read
        Assert.Equal(["a/**"], config.NeedsReviewPatterns);
        Assert.Equal("none", config.EvidenceSource.Type);
        Assert.Equal("R1", Assert.Single(config.Reviews).Id);
    }

    /// <summary>
    ///     Test that scalar values are kept as the text that was written, whatever their YAML type.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_ScalarValues_AreKeptAsWritten()
    {
        // Arrange — review set ids that YAML could read as a number, a boolean word and an octal-looking number
        const string yaml = "evidence-source:\n  type: none\nreviews:\n" +
                            "  - id: 123\n    title: T\n    paths: [\"a/**\"]\n" +
                            "  - id: yes\n    title: T\n    paths: [\"a/**\"]\n" +
                            "  - id: 010\n    title: T\n    paths: [\"a/**\"]\n" +
                            "  - id: 'null'\n    title: T\n    paths: [\"a/**\"]\n";

        // Act
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Assert — each id is the written text
        Assert.Equal(["123", "yes", "010", "null"], config.Reviews.Select(r => r.Id).ToArray());
    }

    /// <summary>
    ///     Test that a tag of the YAML Core schema is accepted and any other tag is refused at its position.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_Tags_CoreAcceptedOthersRefusedWithPosition()
    {
        // Arrange — a Core tag on an id, a custom tag on the needs-review list, and a tag in the Core namespace that
        // is not a Core tag
        var coreFile = PathHelpers.SafePathCombine(_testDirectory, "core.yaml");
        var customFile = PathHelpers.SafePathCombine(_testDirectory, "custom.yaml");
        var namespaceFile = PathHelpers.SafePathCombine(_testDirectory, "namespace.yaml");
        File.WriteAllText(coreFile, "evidence-source:\n  type: none\nreviews:\n  - id: !!str R1\n    title: T\n    paths: [\"a/**\"]\n");
        File.WriteAllText(customFile, "needs-review: !foo [\"a/**\"]\nevidence-source:\n  type: none\n");
        File.WriteAllText(namespaceFile, "needs-review: !<tag:yaml.org,2002:custom> [\"a/**\"]\nevidence-source:\n  type: none\n");

        // Act
        var core = ReviewMarkConfiguration.Load(coreFile);
        var custom = ReviewMarkConfiguration.Load(customFile);
        var inNamespace = ReviewMarkConfiguration.Load(namespaceFile);

        // Assert — the Core tag loads; the custom tag is an error at line 1, column 15, and so is the other tag
        Assert.NotNull(core.Configuration);
        Assert.Null(custom.Configuration);
        var issue = Assert.Single(custom.Issues);
        Assert.EndsWith(":1:15", issue.Location);
        Assert.Equal("at line 1, column 15: Encountered an unresolved tag '!foo'", issue.Description);
        Assert.Null(inNamespace.Configuration);
        Assert.Equal(
            "at line 1, column 15: Encountered an unresolved tag 'tag:yaml.org,2002:custom'",
            Assert.Single(inNamespace.Issues).Description);
    }

    /// <summary>
    ///     Test that a Core tag that does not match its node is an error at the node, so a tag never converts a
    ///     value, and that Parse reports it as an <see cref="ArgumentException" />.
    /// </summary>
    [Theory]
    [InlineData("evidence-source:\n  type: none\nreviews:\n  - id: !!int abc\n    title: T\n    paths: [\"a/**\"]\n", 4, 9, "int")]
    [InlineData("evidence-source:\n  type: none\nreviews:\n  - id: !!bool yes\n    title: T\n    paths: [\"a/**\"]\n", 4, 9, "bool")]
    [InlineData("evidence-source:\n  type: none\nreviews:\n  - id: !!int 1_000\n    title: T\n    paths: [\"a/**\"]\n", 4, 9, "int")]
    [InlineData("evidence-source:\n  type: none\nreviews:\n  - id: !!int 010x\n    title: T\n    paths: [\"a/**\"]\n", 4, 9, "int")]
    [InlineData("evidence-source:\n  type: none\nreviews:\n  - id: !!float 1.2.3\n    title: T\n    paths: [\"a/**\"]\n", 4, 9, "float")]
    [InlineData("evidence-source:\n  type: none\nreviews:\n  - id: !!null x\n    title: T\n    paths: [\"a/**\"]\n", 4, 9, "null")]
    [InlineData("needs-review: !!map [\"a/**\"]\nevidence-source:\n  type: none\n", 1, 15, "map")]
    [InlineData("needs-review: !!seq {a: 1}\nevidence-source:\n  type: none\n", 1, 15, "seq")]
    [InlineData("needs-review: !!int [\"a/**\"]\nevidence-source:\n  type: none\n", 1, 15, "int")]
    [InlineData("needs-review: [!!bool maybe]\nevidence-source:\n  type: none\n", 1, 16, "bool")]
    [InlineData("!!int abc: [\"a/**\"]\nevidence-source:\n  type: none\n", 1, 1, "int")]
    public void ReviewMarkConfiguration_Load_CoreTagMismatch_ReportsPosition(string yaml, int line, int column, string tag)
    {
        // Arrange
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, yaml);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);
        var ex = Assert.Throws<ArgumentException>(() => ReviewMarkConfiguration.Parse(yaml));

        // Assert — the load fails at the node, and Parse reports the same position
        Assert.Null(result.Configuration);
        var issue = Assert.Single(result.Issues);
        Assert.EndsWith($":{line}:{column}", issue.Location);
        Assert.Equal(
            $"at line {line}, column {column}: The tag 'tag:yaml.org,2002:{tag}' does not match the value",
            issue.Description);
        Assert.Contains($"line {line}, column {column}", ex.Message);
    }

    /// <summary>
    ///     Test that a Core tag on a value of its own type is accepted and the value stays the text that was
    ///     written, and that a tagged string is text, whatever it looks like.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_CoreTagMatchingValue_KeepsTextAsWritten()
    {
        // Arrange — ids tagged with the type that their text has, a string that looks like a number, and the
        // collection tags on a list and a mapping
        const string yaml = "needs-review: !!seq [\"a/**\"]\ncontext: !!null ~\nevidence-source: !!map\n  type: !!str none\nreviews:\n" +
                            "  - id: !!int 0x1F\n    title: T\n    paths: [\"a/**\"]\n" +
                            "  - id: !!bool True\n    title: T\n    paths: [\"a/**\"]\n" +
                            "  - id: !!float -.inf\n    title: T\n    paths: [\"a/**\"]\n" +
                            "  - id: !!str 123\n    title: !!str null\n    paths: [\"a/**\"]\n" +
                            "  - id: !!int 7\n    title: T\n    paths: [\"a/**\"]\n";

        // Act
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Assert — each id is the written text; a tagged string is not a null
        Assert.Equal(["0x1F", "True", "-.inf", "123", "7"], config.Reviews.Select(r => r.Id).ToArray());
        Assert.Equal("null", config.Reviews[3].Title);
        Assert.Equal("none", config.EvidenceSource.Type);
    }

    /// <summary>
    ///     Test that a mismatched tag under an unknown key is not checked, because the value is ignored.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_MismatchedTagUnderUnknownKey_IsIgnored()
    {
        // Arrange — an unknown key whose value carries a tag that does not match it, and one that is not Core
        const string yaml = "future: !!int abc\nother: !foo [x]\nneeds-review: [\"a/**\"]\nevidence-source:\n  type: none\n";

        // Act
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Assert — the known fields are read
        Assert.Equal(["a/**"], config.NeedsReviewPatterns);
    }

    /// <summary>
    ///     Test that an alias used as a mapping key, and a collection used as a mapping key, are refused at their
    ///     position.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_AliasOrCollectionAsKey_ReportsPosition()
    {
        // Arrange — an alias key on line 2, and a sequence key on line 1
        var aliasFile = PathHelpers.SafePathCombine(_testDirectory, "alias.yaml");
        var collectionFile = PathHelpers.SafePathCombine(_testDirectory, "collection.yaml");
        File.WriteAllText(aliasFile, "k: &k needs-review\n*k : [\"a/**\"]\nevidence-source:\n  type: none\n");
        File.WriteAllText(collectionFile, "? [a]\n: 1\nevidence-source:\n  type: none\n");

        // Act
        var alias = ReviewMarkConfiguration.Load(aliasFile);
        var collection = ReviewMarkConfiguration.Load(collectionFile);

        // Assert — both fail at the key, one-based
        Assert.Null(alias.Configuration);
        var aliasIssue = Assert.Single(alias.Issues);
        Assert.EndsWith(":2:1", aliasIssue.Location);
        Assert.Equal("at line 2, column 1: Expected 'Scalar', got 'AnchorAlias'", aliasIssue.Description);
        Assert.Null(collection.Configuration);
        var collectionIssue = Assert.Single(collection.Issues);
        Assert.EndsWith(":1:3", collectionIssue.Location);
        Assert.Equal("at line 1, column 3: Expected 'Scalar', got 'SequenceStart'", collectionIssue.Description);
    }

    /// <summary>
    ///     Test that an alias of an unknown anchor is refused at the position of the alias.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_UnknownAlias_ReportsPosition()
    {
        // Arrange — the alias starts at line 1, column 15
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, "needs-review: *missing\nevidence-source:\n  type: none\n");

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert
        Assert.Null(result.Configuration);
        var issue = Assert.Single(result.Issues);
        Assert.EndsWith(":1:15", issue.Location);
        Assert.StartsWith("at line 1, column 15: ", issue.Description);
    }

    /// <summary>
    ///     Test that a second YAML document is refused at its position, and that Parse reports it as an
    ///     <see cref="ArgumentException" />.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_SecondDocument_ReportsPositionOfSecondDocument()
    {
        // Arrange — the second document starts on line 4
        const string yaml = "needs-review: [\"a/**\"]\nevidence-source:\n  type: none\n---\nneeds-review: [\"b/**\"]\n";
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, yaml);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);
        var ex = Assert.Throws<ArgumentException>(() => ReviewMarkConfiguration.Parse(yaml));

        // Assert — the position is line 4, column 1 in both
        Assert.Null(result.Configuration);
        var issue = Assert.Single(result.Issues);
        Assert.EndsWith(":4:1", issue.Location);
        Assert.Equal("at line 4, column 1: Expected 'StreamEnd', got 'DocumentStart'", issue.Description);
        Assert.Contains("line 4, column 1", ex.Message);
    }

    /// <summary>
    ///     Test that a second document is refused as soon as it starts, so that a syntax error inside it is not the
    ///     problem reported, as it always has been.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_MalformedSecondDocument_ReportsSecondDocumentNotSyntaxError()
    {
        // Arrange — the second document starts on line 4 and is not valid YAML
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, "needs-review: [\"a/**\"]\nevidence-source:\n  type: none\n---\nneeds-review: [unclosed\n");

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert — the position and reason are those of the start of the second document
        Assert.Null(result.Configuration);
        var issue = Assert.Single(result.Issues);
        Assert.EndsWith(":4:1", issue.Location);
        Assert.Equal("at line 4, column 1: Expected 'StreamEnd', got 'DocumentStart'", issue.Description);
    }

    /// <summary>
    ///     Test that a value of the wrong shape is reported at the position of the value, one-based.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_ValueOfWrongShape_ReportsPositionOfValue()
    {
        // Arrange — a scalar where the list of needs-review is expected, and a mapping where a string is expected
        var listFile = PathHelpers.SafePathCombine(_testDirectory, "list.yaml");
        var stringFile = PathHelpers.SafePathCombine(_testDirectory, "string.yaml");
        File.WriteAllText(listFile, "needs-review: abc\nevidence-source:\n  type: none\n");
        File.WriteAllText(stringFile, "evidence-source:\n  type: none\nreviews:\n  - id: {a: b}\n");

        // Act
        var list = ReviewMarkConfiguration.Load(listFile);
        var text = ReviewMarkConfiguration.Load(stringFile);

        // Assert — both fail at the value
        Assert.Null(list.Configuration);
        var listIssue = Assert.Single(list.Issues);
        Assert.EndsWith(":1:15", listIssue.Location);
        Assert.Equal("at line 1, column 15: Expected 'SequenceStart', got 'Scalar'", listIssue.Description);
        Assert.Null(text.Configuration);
        var textIssue = Assert.Single(text.Issues);
        Assert.EndsWith(":4:9", textIssue.Location);
        Assert.Equal("at line 4, column 9: Expected 'Scalar', got 'MappingStart'", textIssue.Description);
    }

    /// <summary>
    ///     Test that a syntax error is reported with a one-based line and column.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_SyntaxError_ReportsOneBasedPosition()
    {
        // Arrange — a mapping value inside a plain scalar, at line 1, column 16
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, "needs-review: a: b\n");

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert
        Assert.Null(result.Configuration);
        var issue = Assert.Single(result.Issues);
        Assert.EndsWith(":1:16", issue.Location);
        Assert.StartsWith("at line 1, column 16: ", issue.Description);
    }

    /// <summary>
    ///     Test that an empty, comment-only, marker-only or null document is empty: Load reports an error issue and
    ///     Parse throws.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("# only a comment\n")]
    [InlineData("---\n")]
    [InlineData("~\n")]
    public void ReviewMarkConfiguration_Load_EmptyDocument_ReportsEmptyConfiguration(string yaml)
    {
        // Arrange
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, yaml);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);
        var ex = Assert.Throws<ArgumentException>(() => ReviewMarkConfiguration.Parse(yaml));

        // Assert
        Assert.Null(result.Configuration);
        Assert.Contains("is empty or null", Assert.Single(result.Issues).Description);
        Assert.Contains("empty or invalid", ex.Message);
    }

    /// <summary>
    ///     Test that a document nested beyond the fixed limit, and one that is nested far deeper than the stack would
    ///     bear, are refused with a position and without ending the process.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_NestingBeyondLimit_ReportsPositionWithoutOverflow()
    {
        // Arrange — an unknown key nested 70 levels, and one nested 100,000 levels
        var deepFile = PathHelpers.SafePathCombine(_testDirectory, "deep.yaml");
        var deeperFile = PathHelpers.SafePathCombine(_testDirectory, "deeper.yaml");
        File.WriteAllText(deepFile, "extra: " + new string('[', 70) + new string(']', 70) + "\nevidence-source:\n  type: none\n");
        File.WriteAllText(deeperFile, "extra: " + new string('[', 100_000) + new string(']', 100_000) + "\n");

        // Act
        var deep = ReviewMarkConfiguration.Load(deepFile);
        var deeper = ReviewMarkConfiguration.Load(deeperFile);

        // Assert — both fail on line 1 with the reason that names the limit
        Assert.Null(deep.Configuration);
        var deepIssue = Assert.Single(deep.Issues);
        Assert.EndsWith(":1:71", deepIssue.Location);
        Assert.Contains("maximum nesting depth of 64", deepIssue.Description);
        Assert.Null(deeper.Configuration);
        Assert.Contains("maximum nesting depth of 64", Assert.Single(deeper.Issues).Description);
    }

    /// <summary>
    ///     Test that aliases that expand to more nodes than the fixed limit are refused with a position.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_AliasExpansionBeyondLimit_ReportsPosition()
    {
        // Arrange — six levels of aliases, each repeating the level below nine times
        var yaml = new System.Text.StringBuilder("evidence-source:\n  type: none\nl0: &l0 [x]\n");
        for (var level = 1; level <= 6; level++)
        {
            yaml.Append($"l{level}: &l{level} [{string.Join(", ", Enumerable.Repeat($"*l{level - 1}", 9))}]\n");
        }

        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, yaml.ToString());

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert
        Assert.Null(result.Configuration);
        var issue = Assert.Single(result.Issues);
        Assert.StartsWith("at line ", issue.Description);
        Assert.Contains("expand to more than 100,000 nodes", issue.Description);
    }

    /// <summary>
    ///     Test that Load returns null configuration with an error issue naming the file and missing field
    ///     when required fields are missing.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_MissingEvidenceSource_ReturnsNullConfigWithErrorIssue()
    {
        // Arrange — write a valid YAML file that is missing the required evidence-source block
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, """
            needs-review:
              - "src/**/*.cs"
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
            """);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert — configuration is null and error mentions evidence-source
        Assert.Null(result.Configuration);
        Assert.Single(result.Issues);
        Assert.Equal(LintSeverity.Error, result.Issues[0].Severity);
        Assert.Contains("evidence-source", result.Issues[0].Description);
    }

    /// <summary>
    ///     Test that Load returns all issues from a file with multiple detectable errors
    ///     (missing evidence-source AND duplicate review IDs) without stopping at the first.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_MultipleErrors_ReturnsAllIssues()
    {
        // Arrange — write a YAML file missing evidence-source and containing duplicate IDs
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, """
            needs-review:
              - "src/**/*.cs"
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
              - id: Core-Logic
                title: Duplicate review set
                paths:
                  - "src/**/*.cs"
            """);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert — configuration is null and both errors are reported
        Assert.Null(result.Configuration);
        Assert.Equal(2, result.Issues.Count());
        Assert.DoesNotContain(result.Issues, (LintIssue i) => i.Severity != LintSeverity.Error);
        Assert.Contains(result.Issues, (LintIssue i) => i.Description.Contains("evidence-source"));
        Assert.Contains(result.Issues, (LintIssue i) => i.Description.Contains("duplicate ID") && i.Description.Contains("Core-Logic"));
    }

    /// <summary>
    ///     Test that Load resolves a relative fileshare location against the config file's directory.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_FileshareRelativeLocation_ResolvesToAbsolutePath()
    {
        // Arrange — write a config file with a relative fileshare location
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, """
            needs-review:
              - "**/*.cs"
            evidence-source:
              type: fileshare
              location: index.json
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
            """);

        // Act - load the configuration
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert — relative location is resolved to an absolute path under the config directory
        Assert.NotNull(result.Configuration);
        Assert.True(Path.IsPathRooted(result.Configuration.EvidenceSource.Location));
        Assert.Equal(PathHelpers.SafePathCombine(_testDirectory, "index.json"), result.Configuration.EvidenceSource.Location);
    }

    /// <summary>
    ///     Builds a YAML document with the supplied evidence-source location (single-quoted).
    /// </summary>
    private static string LocationYaml(string location, string type = "url", string reviewPath = "src/**/*.cs") =>
        "needs-review:\n  - \"**/*.cs\"\n" +
        $"evidence-source:\n  type: {type}\n  location: '{location}'\n" +
        $"reviews:\n  - id: Core\n    title: Core\n    paths:\n      - '{reviewPath}'\n";

    /// <summary>
    ///     Runs an action with an environment variable set (or unset when null), restoring it afterwards.
    /// </summary>
    private static void WithEnv(string name, string? value, Action action)
    {
        var original = Environment.GetEnvironmentVariable(name);
        try
        {
            Environment.SetEnvironmentVariable(name, value);
            action();
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, original);
        }
    }

    /// <summary>
    ///     Writes the YAML to a config file and loads it.
    /// </summary>
    private ReviewMarkLoadResult LoadYaml(string yaml)
    {
        var configPath = PathHelpers.SafePathCombine(_testDirectory, $"{Guid.NewGuid()}.reviewmark.yaml");
        File.WriteAllText(configPath, yaml);
        return ReviewMarkConfiguration.Load(configPath);
    }

    /// <summary>
    ///     Test that a set variable is expanded in the location.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceLocation_PlainVariable_Expands()
    {
        // Arrange — a variable is set to a host name
        WithEnv("RM_TEST_PLAIN_A1", "https://host.example.com", () =>
        {
            // Act
            var config = ReviewMarkConfiguration.Parse(LocationYaml("${RM_TEST_PLAIN_A1}/reviews/"));

            // Assert — the reference is replaced by the value
            Assert.Equal("https://host.example.com/reviews/", config.EvidenceSource.Location);
        });
    }

    /// <summary>
    ///     Test that an unset variable causes Parse to throw naming the variable.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceLocation_UnsetVariable_Throws()
    {
        // Arrange — the variable is not set
        WithEnv("RM_TEST_UNSET_A1", null, () =>
        {
            // Act
            var ex = Assert.Throws<ArgumentException>(() =>
                ReviewMarkConfiguration.Parse(LocationYaml("https://x/${RM_TEST_UNSET_A1}")));

            // Assert — the message names the variable
            Assert.Contains("RM_TEST_UNSET_A1", ex.Message);
        });
    }

    /// <summary>
    ///     Test that an unset variable produces a lint error from Load.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_EvidenceLocation_UnsetVariable_ReturnsErrorIssue()
    {
        // Arrange — the variable is not set
        WithEnv("RM_TEST_UNSET_A2", null, () =>
        {
            // Act
            var result = LoadYaml(LocationYaml("https://x/${RM_TEST_UNSET_A2}"));

            // Assert — no configuration and an error issue naming the variable
            Assert.Null(result.Configuration);
            Assert.Contains(result.Issues, i => i.Severity == LintSeverity.Error && i.Description.Contains("RM_TEST_UNSET_A2"));
        });
    }

    /// <summary>
    ///     Test that an empty variable is an error.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceLocation_EmptyVariable_Throws()
    {
        // Arrange — the variable is set to an empty string
        WithEnv("RM_TEST_EMPTY_A1", "", () =>
        {
            // Act
            var ex = Assert.Throws<ArgumentException>(() =>
                ReviewMarkConfiguration.Parse(LocationYaml("https://x/${RM_TEST_EMPTY_A1}")));

            // Assert — the message names the variable
            Assert.Contains("RM_TEST_EMPTY_A1", ex.Message);
        });
    }

    /// <summary>
    ///     Test that <c>$${</c> yields a literal <c>${</c>.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceLocation_EscapedDollar_YieldsLiteral()
    {
        // Arrange
        var yaml = LocationYaml("https://x/$${NOT_A_VAR}");

        // Act
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Assert — the escape yields a literal '${' with no lookup
        Assert.Equal("https://x/${NOT_A_VAR}", config.EvidenceSource.Location);
    }

    /// <summary>
    ///     Test that percent-encoding, lone dollars, and other syntaxes pass through.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceLocation_PercentAndLoneDollar_PassThrough()
    {
        // Arrange
        const string location = "https://x/a%20b/$/$VAR/%VAR%/$$";

        // Act
        var config = ReviewMarkConfiguration.Parse(LocationYaml(location));

        // Assert — the location is unchanged
        Assert.Equal(location, config.EvidenceSource.Location);
    }

    /// <summary>
    ///     Test that a value containing a token is not re-expanded.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceLocation_ValueContainingToken_NotReExpanded()
    {
        // Arrange — one variable's value is itself a reference to another set variable
        WithEnv("RM_TEST_OUTER_A1", "${RM_TEST_INNER_A1}", () =>
        {
            WithEnv("RM_TEST_INNER_A1", "inner", () =>
            {
                // Act
                var config = ReviewMarkConfiguration.Parse(LocationYaml("https://x/${RM_TEST_OUTER_A1}"));

                // Assert — the substituted value is not expanded again
                Assert.Equal("https://x/${RM_TEST_INNER_A1}", config.EvidenceSource.Location);
            });
        });
    }

    /// <summary>
    ///     Test that a Windows path value is preserved.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceLocation_WindowsPath_Preserved()
    {
        // Arrange — the variable holds a Windows path
        WithEnv("RM_TEST_WIN_A1", @"C:\Shares\Evidence", () =>
        {
            // Act
            var config = ReviewMarkConfiguration.Parse(LocationYaml(@"${RM_TEST_WIN_A1}\index.json", "fileshare"));

            // Assert — backslashes are preserved
            Assert.Equal(@"C:\Shares\Evidence\index.json", config.EvidenceSource.Location);
        });
    }

    /// <summary>
    ///     Test that expansion happens before relative-path resolution in Load.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_EvidenceLocation_ExpansionBeforeRelativeResolution_ResolvesExpanded()
    {
        // Arrange — the variable holds a relative directory
        WithEnv("RM_TEST_REL_A1", "sub", () =>
        {
            // Act
            var result = LoadYaml(LocationYaml("${RM_TEST_REL_A1}/index.json", "fileshare"));

            // Assert — the expanded value is resolved against the configuration directory
            Assert.NotNull(result.Configuration);
            Assert.Equal(
                Path.GetFullPath(Path.Combine("sub", "index.json"), _testDirectory),
                Path.GetFullPath(result.Configuration.EvidenceSource.Location));
            Assert.DoesNotContain("${", result.Configuration.EvidenceSource.Location);
        });
    }

    /// <summary>
    ///     Test that an unclosed reference is malformed.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceLocation_MalformedUnclosed_Throws()
    {
        // Arrange
        var yaml = LocationYaml("https://x/${UNCLOSED");

        // Act
        var ex = Assert.Throws<ArgumentException>(() => ReviewMarkConfiguration.Parse(yaml));

        // Assert — the message flags the malformed reference and quotes it
        Assert.Contains("malformed", ex.Message);
        Assert.Contains("${UNCLOSED", ex.Message);
    }

    /// <summary>
    ///     Test that an invalid variable name is malformed (Load reports a lint error).
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_EvidenceLocation_MalformedInvalidName_ReturnsErrorIssue()
    {
        // Arrange
        var yaml = LocationYaml("https://x/${1BAD}");

        // Act
        var result = LoadYaml(yaml);

        // Assert — an error issue flags and quotes the malformed reference
        Assert.Null(result.Configuration);
        Assert.Contains(result.Issues, i => i.Severity == LintSeverity.Error && i.Description.Contains("malformed") && i.Description.Contains("${1BAD}"));
    }

    /// <summary>
    ///     Test that error messages never contain the variable value.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceLocation_ErrorMessage_DoesNotContainValue()
    {
        // Arrange — one variable holds a secret and a later one is missing
        WithEnv("RM_TEST_SECRET_A1", "s3cr3t-value", () =>
        WithEnv("RM_TEST_MISSING_A1", null, () =>
        {
            // Act
            var ex = Assert.Throws<ArgumentException>(() =>
                ReviewMarkConfiguration.Parse(LocationYaml("https://x/${RM_TEST_SECRET_A1}/${RM_TEST_MISSING_A1}")));

            // Assert — the secret value is not in the message
            Assert.DoesNotContain("s3cr3t-value", ex.Message);
        }));
    }

    /// <summary>
    ///     Test that Load issues never contain the variable value.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_EvidenceLocation_ErrorIssue_DoesNotContainValue()
    {
        // Arrange — one variable holds a secret and a later one is missing
        WithEnv("RM_TEST_SECRET_A2", "s3cr3t-value", () =>
        WithEnv("RM_TEST_MISSING_A2", null, () =>
        {
            // Act
            var result = LoadYaml(LocationYaml("https://x/${RM_TEST_SECRET_A2}/${RM_TEST_MISSING_A2}"));

            // Assert — an error is reported but the secret value is in no issue
            Assert.Contains(result.Issues, i => i.Severity == LintSeverity.Error);
            Assert.DoesNotContain(result.Issues, i => i.Description.Contains("s3cr3t-value"));
        }));
    }

    /// <summary>
    ///     Test that a variable holding only whitespace is rejected like a blank literal location.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_EvidenceLocation_WhitespaceOnlyVariable_IsError()
    {
        // Arrange — the variable is set to whitespace
        WithEnv("RM_TEST_BLANK_A1", "   ", () =>
        {
            // Act
            var ex = Assert.Throws<ArgumentException>(() =>
                ReviewMarkConfiguration.Parse(LocationYaml("${RM_TEST_BLANK_A1}")));
            var result = LoadYaml(LocationYaml("${RM_TEST_BLANK_A1}"));

            // Assert — Parse throws and Load reports an Error issue
            Assert.Contains("RM_TEST_BLANK_A1", ex.Message);
            Assert.Contains("whitespace", ex.Message);
            Assert.Null(result.Configuration);
            Assert.Contains(result.Issues, i => i.Severity == LintSeverity.Error && i.Description.Contains("RM_TEST_BLANK_A1"));
        });
    }

    /// <summary>
    ///     Test that the location of a <c>none</c> source is ignored and never expanded.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceLocation_NoneSource_NotExpanded()
    {
        // Arrange — an unset variable in the ignored location of a 'none' source
        WithEnv("RM_TEST_NONE_A1", null, () =>
        {
            // Act
            var config = ReviewMarkConfiguration.Parse(LocationYaml("${RM_TEST_NONE_A1}", "none"));

            // Assert — parsing succeeds
            Assert.Equal("none", config.EvidenceSource.Type);
        });
    }

    /// <summary>
    ///     Test that Load reports no expansion issue for a <c>none</c> source.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_EvidenceLocation_NoneSource_NoIssue()
    {
        // Arrange — an unset variable and a malformed reference in the ignored location
        WithEnv("RM_TEST_NONE_A2", null, () =>
        {
            // Act
            var result = LoadYaml(LocationYaml("${RM_TEST_NONE_A2}/${1BAD", "none"));

            // Assert — the configuration loads with no error issues
            Assert.NotNull(result.Configuration);
            Assert.DoesNotContain(result.Issues, i => i.Severity == LintSeverity.Error);
        });
    }

    /// <summary>
    ///     Test that review-set paths containing tokens are not expanded.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_EvidenceLocation_ReviewSetPathsUnchanged()
    {
        // Arrange
        var yaml = LocationYaml("https://x/", reviewPath: "src/${NOT_EXPANDED}/*.cs");

        // Act
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Assert — the review-set path is left as written
        Assert.Equal("src/${NOT_EXPANDED}/*.cs", config.Reviews[0].Paths[0]);
    }

    /// <summary>
    ///     Test that an evidence-source with type <c>none</c> is parsed correctly
    ///     and produces an empty <see cref="EvidenceSource.Location" />.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_NoneEvidenceSource_ParsedCorrectly()
    {
        // Arrange
        var yaml = """
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
            """;

        // Act
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Assert — type is 'none' and location is empty
        Assert.Equal("none", config.EvidenceSource.Type);
        Assert.Equal(string.Empty, config.EvidenceSource.Location);
    }

    /// <summary>
    ///     Test that an evidence-source with type <c>none</c> does not require a
    ///     <c>location</c> field.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_NoneEvidenceSource_NoLocationRequired()
    {
        // Arrange — YAML with a none source and no location field
        var yaml = """
            evidence-source:
              type: none
            """;

        // Act & Assert — parsing must succeed without throwing
        var config = ReviewMarkConfiguration.Parse(yaml);
        Assert.Equal("none", config.EvidenceSource.Type);
    }

    /// <summary>
    ///     Test that Load does not report an issue when the evidence-source type is <c>none</c>
    ///     and no <c>location</c> field is present.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_NoneEvidenceSource_NoIssues()
    {
        // Arrange — write a valid config with a none evidence source
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, """
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
            """);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert — no issues and configuration is non-null for a valid none source
        Assert.NotNull(result.Configuration);
        Assert.Empty(result.Issues);
    }

    // -------------------------------------------------------------------------
    // PublishReviewPlan tests
    // -------------------------------------------------------------------------

    /// <summary>
    ///     Test that PublishReviewPlan returns no issues and a table row when all
    ///     needs-review files are covered by a review set.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewPlan_AllCovered_NoIssues()
    {
        // Arrange — config whose review set covers every .cs file; create one .cs file
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");

        // Act
        var result = config.PublishReviewPlan(_testDirectory);

        // Assert — no uncovered files means no issues; the coverage table is present
        Assert.False(result.HasIssues);
        Assert.Contains("# Review Coverage", result.Markdown);
        Assert.Contains("| Core-Logic |", result.Markdown);
        Assert.Contains("All files requiring review are covered by a review-set.", result.Markdown);
        Assert.DoesNotContain("⚠", result.Markdown);
    }

    /// <summary>
    ///     Test that PublishReviewPlan sets HasIssues and lists uncovered files
    ///     when at least one needs-review file is not matched by any review set.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewPlan_UncoveredFiles_HasIssues()
    {
        // Arrange — config covers only src/**/*.cs; Uncovered.cs at the root is not covered
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(_testDirectory, "Uncovered.cs"), "class Uncovered {}");

        // Act
        var result = config.PublishReviewPlan(_testDirectory);

        // Assert — the uncovered file triggers HasIssues and appears in the Markdown
        Assert.True(result.HasIssues, "HasIssues should be true when uncovered files exist");
        Assert.Contains("Coverage", result.Markdown);
        Assert.Contains("`Uncovered.cs`", result.Markdown);
    }

    /// <summary>
    ///     Test that a file listed only in context: is still reported as uncovered by
    ///     PublishReviewPlan when it matches the needs-review pattern.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewPlan_ContextOnlyFile_StillReportedAsUncovered()
    {
        // Arrange — src/MyFile.cs matches needs-review; it appears in context: but NOT in paths:
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "MyFile.cs"), "class MyFile {}");

        var yaml = """
            needs-review:
              - "**/*.cs"
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                context:
                  - "src/**/*.cs"
                paths:
                  - "other/**/*.cs"
            """;
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Act
        var result = config.PublishReviewPlan(_testDirectory);

        // Assert — the context-only file is not covered, so HasIssues must be true
        Assert.True(result.HasIssues, "HasIssues should be true when a needs-review file appears only in context:");
        Assert.Contains("Coverage", result.Markdown);
        Assert.Contains("`src/MyFile.cs`", result.Markdown);
    }

    /// <summary>
    ///     Test that PublishReviewPlan honors the markdownDepth parameter when
    ///     building heading levels, including subheadings for uncovered files.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewPlan_MarkdownDepth_UsedForHeadings()
    {
        // Arrange — depth 2; create an uncovered file so the subheading also appears
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(_testDirectory, "Uncovered.cs"), "class Uncovered {}");

        // Act
        var result = config.PublishReviewPlan(_testDirectory, markdownDepth: 2);

        // Assert — main heading is at depth 2; subheading for coverage is at depth 3
        Assert.StartsWith("## Review Coverage", result.Markdown);
        Assert.Contains("### Coverage", result.Markdown);
    }

    // -------------------------------------------------------------------------
    // PublishReviewReport tests
    // -------------------------------------------------------------------------

    /// <summary>
    ///     Test that PublishReviewReport returns no issues and marks the review as
    ///     current when the index fingerprint matches the computed fingerprint.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewReport_CurrentReview_NoIssues()
    {
        // Arrange — create the source file so the fingerprint can be computed
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");

        // Compute the actual fingerprint so the index entry matches
        var fingerprint = config.Reviews[0].GetFingerprint(_testDirectory);

        // Write a JSON index file with the correct fingerprint
        var indexPath = PathHelpers.SafePathCombine(_testDirectory, "index.json");
        File.WriteAllText(indexPath, $$"""
            {
              "reviews": [
                {
                  "id": "Core-Logic",
                  "fingerprint": "{{fingerprint}}",
                  "date": "2026-02-14",
                  "result": "pass",
                  "file": "CR-2026-014.pdf"
                }
              ]
            }
            """);
        var index = ReviewIndex.Load(new EvidenceSource("fileshare", indexPath, null, null));

        // Act
        var result = config.PublishReviewReport(index, _testDirectory);

        // Assert — matching fingerprint means "Current"; no issues
        Assert.False(result.HasIssues, "HasIssues should be false when all reviews are current");
        Assert.Contains("# Review Status", result.Markdown);
        Assert.Contains("\u2705 Current", result.Markdown);
        Assert.Contains("Referenced Documents", result.Markdown);
        Assert.Contains("CR-2026-014.pdf", result.Markdown);
    }

    /// <summary>
    ///     Test that PublishReviewReport sets HasIssues and marks the review as
    ///     stale when the index fingerprint does not match the current fingerprint.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewReport_StaleReview_HasIssues()
    {
        // Arrange — create the source file; write an index with an outdated fingerprint
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");

        var indexPath = PathHelpers.SafePathCombine(_testDirectory, "index.json");
        File.WriteAllText(indexPath, """
            {
              "reviews": [
                {
                  "id": "Core-Logic",
                  "fingerprint": "old-fingerprint",
                  "date": "2025-11-03",
                  "result": "pass",
                  "file": "CR-2025-089.pdf"
                }
              ]
            }
            """);
        var index = ReviewIndex.Load(new EvidenceSource("fileshare", indexPath, null, null));

        // Act
        var result = config.PublishReviewReport(index, _testDirectory);

        // Assert — mismatched fingerprint means "Stale"; HasIssues is true
        Assert.True(result.HasIssues, "HasIssues should be true when a review is stale");
        Assert.Contains("\u26a0 Stale", result.Markdown);
        Assert.Contains("CR-2025-089.pdf", result.Markdown);
    }

    /// <summary>
    ///     Test that PublishReviewReport sets HasIssues and marks the review as
    ///     failed when the index has a matching fingerprint but a non-passing result.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewReport_FailedReview_HasIssues()
    {
        // Arrange — create the source file so the fingerprint can be computed
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");

        // Compute the actual fingerprint so the index entry matches the current code
        var fingerprint = config.Reviews[0].GetFingerprint(_testDirectory);

        // Write a JSON index file with a matching fingerprint but a failing result
        var indexPath = PathHelpers.SafePathCombine(_testDirectory, "index.json");
        File.WriteAllText(indexPath, $$"""
            {
              "reviews": [
                {
                  "id": "Core-Logic",
                  "fingerprint": "{{fingerprint}}",
                  "date": "2026-02-14",
                  "result": "fail",
                  "file": "CR-2026-014.pdf"
                }
              ]
            }
            """);
        var index = ReviewIndex.Load(new EvidenceSource("fileshare", indexPath, null, null));

        // Act
        var result = config.PublishReviewReport(index, _testDirectory);

        // Assert — matching fingerprint with a failing result means "Failed"; HasIssues is true
        Assert.True(result.HasIssues, "HasIssues should be true when a review has failed");
        Assert.Contains("\u274c Failed", result.Markdown);
        Assert.Contains("CR-2026-014.pdf", result.Markdown);
    }

    /// <summary>
    ///     Test that PublishReviewReport sets HasIssues and marks the review as
    ///     missing when the index contains no entry for a review set.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewReport_MissingReview_HasIssues()
    {
        // Arrange — config with one review set; empty index has no evidence
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        var index = ReviewIndex.Empty();

        // Act
        var result = config.PublishReviewReport(index, _testDirectory);

        // Assert — no evidence in the index means "Missing"; HasIssues is true
        Assert.True(result.HasIssues, "HasIssues should be true when a review has no evidence");
        Assert.Contains("\u274c Missing", result.Markdown);
    }

    /// <summary>
    ///     Test that PublishReviewReport honors the markdownDepth parameter when
    ///     building heading levels.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewReport_MarkdownDepth_UsedForHeadings()
    {
        // Arrange — depth 2 should produce "## Review Status"
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        var index = ReviewIndex.Empty();

        // Act
        var result = config.PublishReviewReport(index, _testDirectory, markdownDepth: 2);

        // Assert — heading is at depth 2
        Assert.StartsWith("## Review Status", result.Markdown);
    }

    /// <summary>
    ///     Test that PublishReviewPlan throws when markdownDepth exceeds 5,
    ///     since subheadings at depth+1 would exceed the maximum Markdown heading level of 6.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewPlan_MarkdownDepthAbove5_Throws()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");

        // Act & Assert — depth 6 should throw because subheadings would require level 7
        Assert.Throws<ArgumentOutOfRangeException>(
            () => config.PublishReviewPlan(_testDirectory, markdownDepth: 6));
    }

    /// <summary>
    ///     Test that PublishReviewReport throws when markdownDepth exceeds 5,
    ///     since subheadings at depth+1 would exceed the maximum Markdown heading level of 6.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewReport_MarkdownDepthAbove5_Throws()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        var index = ReviewIndex.Empty();

        // Act & Assert — depth 6 should throw because subheadings would require level 7
        Assert.Throws<ArgumentOutOfRangeException>(
            () => config.PublishReviewReport(index, _testDirectory, markdownDepth: 6));
    }

    // -------------------------------------------------------------------------
    // ElaborateReviewSet tests
    // -------------------------------------------------------------------------

    /// <summary>
    ///     Test that ElaborateReviewSet returns the review ID, fingerprint, and file list
    ///     when given a valid review-set ID.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_ValidId_ReturnsElaboration()
    {
        // Arrange — create a source file so files and fingerprint can be computed
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");

        // Act
        var result = config.ElaborateReviewSet("Core-Logic", _testDirectory);

        // Assert — result contains the review ID, title, a Fingerprint field, and the file listing
        Assert.NotNull(result);
        Assert.Contains("# Core-Logic", result.Markdown);
        Assert.Contains("| ID | Core-Logic |", result.Markdown);
        Assert.Contains("| Title | Review of core business logic |", result.Markdown);
        Assert.Contains("| Fingerprint |", result.Markdown);
        Assert.Contains("## Files", result.Markdown);
        Assert.Contains("`src/A.cs`", result.Markdown);
    }

    /// <summary>
    ///     Test that ElaborateReviewSet throws ArgumentException when the
    ///     review-set ID does not exist in the configuration.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_UnknownId_ThrowsArgumentException()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");

        // Act & Assert — an unknown review-set ID should throw ArgumentException
        Assert.Throws<ArgumentException>(() =>
            config.ElaborateReviewSet("NonExistent", _testDirectory));
    }

    /// <summary>
    ///     Test that ElaborateReviewSet throws ArgumentException when the
    ///     review-set ID is null or whitespace.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_NullId_ThrowsArgumentNullException()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);

        // Act & Assert — null review-set ID should throw
#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type — intentional
        Assert.Throws<ArgumentNullException>(() =>
            config.ElaborateReviewSet(null!, _testDirectory));
#pragma warning restore CS8625
    }

    /// <summary>
    ///     Test that ElaborateReviewSet throws ArgumentException when the
    ///     review-set ID is whitespace-only.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_WhitespaceId_ThrowsArgumentException()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);

        // Act & Assert — whitespace-only review-set ID should throw
        Assert.Throws<ArgumentException>(() =>
            config.ElaborateReviewSet("   ", _testDirectory));
    }

    /// <summary>
    ///     Test that ElaborateReviewSet honors the markdownDepth parameter for
    ///     both the main heading and the Files subheading.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_MarkdownDepth_UsedForHeadings()
    {
        // Arrange — depth 2; create a source file
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");

        // Act
        var result = config.ElaborateReviewSet("Core-Logic", _testDirectory, markdownDepth: 2);

        // Assert — main heading at depth 2; files subheading at depth 3
        Assert.StartsWith("## Core-Logic", result.Markdown);
        Assert.Contains("### Files", result.Markdown);
    }

    /// <summary>
    ///     Test that ElaborateReviewSet throws when markdownDepth exceeds 5.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_MarkdownDepthAbove5_Throws()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");

        // Act & Assert — depth 6 should throw
        Assert.Throws<ArgumentOutOfRangeException>(
            () => config.ElaborateReviewSet("Core-Logic", _testDirectory, markdownDepth: 6));
    }

    /// <summary>
    ///     Test that ElaborateReviewSet includes the full (non-abbreviated) fingerprint.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_ContainsFullFingerprint()
    {
        // Arrange — create a source file so the fingerprint can be computed
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");

        // Compute the expected fingerprint independently
        var expectedFingerprint = config.Reviews[0].GetFingerprint(_testDirectory);

        // Act
        var result = config.ElaborateReviewSet("Core-Logic", _testDirectory);

        // Assert — the full 64-character hex fingerprint appears in the Markdown (not abbreviated)
        Assert.Contains(expectedFingerprint, result.Markdown);
        Assert.Equal(64, expectedFingerprint.Length);
    }

    /// <summary>
    ///     Test that Load on a valid file returns configuration and no issues.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_ValidFile_ReturnsConfigurationAndNoIssues()
    {
        // Arrange — write a valid configuration file
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, MinimalYaml);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert — configuration is non-null and no issues are reported
        Assert.NotNull(result.Configuration);
        Assert.Empty(result.Issues);
    }

    /// <summary>
    ///     Test that ReportIssues routes errors to WriteError and warnings to WriteLine via Context.
    /// </summary>
    [Fact]
    public void ReviewMarkLoadResult_ReportIssues_RoutesIssuesToContext()
    {
        // Arrange — a result with one warning and one error; capture output via a log file
        var logFile = PathHelpers.SafePathCombine(_testDirectory, "report.log");
        var issues = new List<LintIssue>
        {
            new("file.yaml", LintSeverity.Warning, "A warning message"),
            new("file.yaml", LintSeverity.Error, "An error message")
        };
        var result = new ReviewMarkLoadResult(null, issues);

        // Act — dispose context before reading log to release the file handle on Windows
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            result.ReportIssues(context);
            exitCode = context.ExitCode;
        }

        // Assert — error sets exit code; both messages appear in the log
        Assert.Equal(1, exitCode);
        var log = File.ReadAllText(logFile);
        Assert.Contains("warning", log);
        Assert.Contains("A warning message", log);
        Assert.Contains("error", log);
        Assert.Contains("An error message", log);
    }

    /// <summary>
    ///     Test that ReportIssues with includeWarnings false suppresses warnings but still reports errors.
    /// </summary>
    [Fact]
    public void ReviewMarkLoadResult_ReportIssues_WarningsSuppressed_ReportsErrorsOnly()
    {
        // Arrange
        var logFile = PathHelpers.SafePathCombine(_testDirectory, "report-suppressed.log");
        var issues = new List<LintIssue>
        {
            new("file.yaml", LintSeverity.Warning, "A warning message"),
            new("file.yaml", LintSeverity.Error, "An error message")
        };
        var result = new ReviewMarkLoadResult(null, issues);

        // Act
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            result.ReportIssues(context, includeWarnings: false);
            exitCode = context.ExitCode;
        }

        // Assert
        Assert.Equal(1, exitCode);
        var log = File.ReadAllText(logFile);
        Assert.DoesNotContain("A warning message", log);
        Assert.Contains("An error message", log);
    }

    /// <summary>
    ///     Test that ReportIssues with alwaysWriteErrors writes errors to stderr even in silent mode.
    /// </summary>
    [Fact]
    public void ReviewMarkLoadResult_ReportIssues_AlwaysWriteErrors_Silent_WritesStderr()
    {
        // Arrange
        var issues = new List<LintIssue>
        {
            new("file.yaml", LintSeverity.Error, "An error message")
        };
        var result = new ReviewMarkLoadResult(null, issues);
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create(["--silent"]);

            // Act
            result.ReportIssues(context, includeWarnings: false, alwaysWriteErrors: true);

            // Assert
            Assert.Contains("An error message", errWriter.ToString());
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that an empty needs-review list makes every path unreviewed when it is in no review set.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_GetAffectedReviewSets_EmptyNeedsReview_AllUnmatchedAreUnreviewed()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse("""
            evidence-source:
              type: none
            reviews:
              - id: A
                title: A
                paths:
                  - "src/**/*.cs"
            """);

        // Act
        var result = config.GetAffectedReviewSets(["src/X.cs", "other/y.txt"]);

        // Assert
        Assert.Single(result.ReviewSets);
        Assert.Equal(["other/y.txt"], result.Unreviewed);
    }

    /// <summary>
    ///     Test that paths outside the base directory are neither affected nor unreviewed,
    ///     with or without a needs-review list.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_GetAffectedReviewSets_OutsidePaths_NeitherAffectedNorUnreviewed()
    {
        // Arrange
        var config = ReviewMarkConfiguration.Parse("""
            evidence-source:
              type: none
            reviews:
              - id: A
                title: A
                paths:
                  - "**/*.cs"
            """);
        string[] outside = ["/x/a.cs", "C:/x/a.cs", "../a.cs", "src/../../outside.cs", "src/.."];

        // Act
        var result = config.GetAffectedReviewSets(outside);

        // Assert
        Assert.Empty(result.ReviewSets);
        Assert.Empty(result.Unreviewed);
    }

    /// <summary>
    ///     Test that Load returns a lint error when a review set has only whitespace entries in its paths list.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_WhitespaceOnlyPaths_ReturnsLintError()
    {
        // Arrange — write a config with a review set whose paths list contains only a whitespace string
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, """
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "   "
            """);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert — whitespace-only paths list should produce a lint error naming the review set
        Assert.Null(result.Configuration);
        Assert.Single(result.Issues);
        Assert.Equal(LintSeverity.Error, result.Issues[0].Severity);
        Assert.Contains("paths", result.Issues[0].Description);
    }

    // -------------------------------------------------------------------------
    // Context file tests
    // -------------------------------------------------------------------------

    /// <summary>
    ///     Test that Load returns a lint warning when a review set has whitespace-only context entries.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_WhitespaceOnlyContextEntries_ReturnsLintWarning()
    {
        // Arrange — write a config with a review set whose context list contains a whitespace-only string
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, """
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
                context:
                  - "   "
            """);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert — whitespace-only context entry should produce a lint warning; configuration is still returned
        Assert.NotNull(result.Configuration);
        Assert.Single(result.Issues);
        Assert.Equal(LintSeverity.Warning, result.Issues[0].Severity);
        Assert.Contains("context", result.Issues[0].Description);
    }

    /// <summary>
    ///     Test that a top-level context: list is parsed into GlobalContext.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_GlobalContext_ParsedCorrectly()
    {
        // Arrange
        var yaml = """
            context:
              - "docs/design/introduction.md"
              - "docs/design/system.md"
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
            """;

        // Act
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Assert — both global context entries are present and in order
        Assert.Equal(2, config.GlobalContext.Count);
        Assert.Equal("docs/design/introduction.md", config.GlobalContext[0]);
        Assert.Equal("docs/design/system.md", config.GlobalContext[1]);
    }

    /// <summary>
    ///     Test that a per-review-set context: list is parsed into ReviewSet.Context.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_ReviewSetContext_ParsedCorrectly()
    {
        // Arrange
        var yaml = """
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
                context:
                  - "docs/design/core.md"
                  - "docs/design/core-api.md"
            """;

        // Act
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Assert — both per-review-set context entries are present and in order
        Assert.Single(config.Reviews);
        Assert.Equal(2, config.Reviews[0].Context.Count);
        Assert.Equal("docs/design/core.md", config.Reviews[0].Context[0]);
        Assert.Equal("docs/design/core-api.md", config.Reviews[0].Context[1]);
    }

    /// <summary>
    ///     Test that omitting context: in YAML results in empty GlobalContext and ReviewSet.Context.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Parse_NoContext_DefaultsToEmpty()
    {
        // Arrange — uses MinimalYaml constant which has no context: entries

        // Act
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);

        // Assert — both GlobalContext and the review set's Context are empty
        Assert.Empty(config.GlobalContext);
        Assert.Single(config.Reviews);
        Assert.Empty(config.Reviews[0].Context);
    }

    /// <summary>
    ///     Test that context patterns do not affect the review set fingerprint.
    /// </summary>
    [Fact]
    public void ReviewSet_GetFingerprint_ContextNotIncluded()
    {
        // Arrange — one source file; two review sets with identical paths but different context
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");

        var reviewSetNoContext = new ReviewSet("Test", "Test Review", ["src/**/*.cs"], []);
        var reviewSetWithContext = new ReviewSet("Test", "Test Review", ["src/**/*.cs"], ["docs/**/*.md"]);

        // Act
        var fp1 = reviewSetNoContext.GetFingerprint(_testDirectory);
        var fp2 = reviewSetWithContext.GetFingerprint(_testDirectory);

        // Assert — different context patterns must not change the fingerprint
        Assert.Equal(fp1, fp2);
    }

    /// <summary>
    ///     Test that GetFiles with a constraint excludes files outside the constraint set.
    /// </summary>
    [Fact]
    public void ReviewSet_GetFiles_WithConstraint_ExcludesFilesOutsideConstraint()
    {
        // Arrange — source file in src/ and a generated file in src/bin/; only src/ file is in needs-review
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        var binDir = PathHelpers.SafePathCombine(srcDir, "bin");
        Directory.CreateDirectory(srcDir);
        Directory.CreateDirectory(binDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(binDir, "Generated.cs"), "// generated");

        var reviewSet = new ReviewSet("Test", "Test Review", ["src/**/*.cs"], []);
        var constraint = new HashSet<string>(["src/A.cs"], StringComparer.Ordinal);

        // Act
        var files = reviewSet.GetFiles(_testDirectory, constraint);

        // Assert — only the file in the constraint set is returned; the generated file is excluded
        Assert.Single(files);
        Assert.Contains("src/A.cs", files);
        Assert.DoesNotContain("src/bin/Generated.cs", files);
    }

    /// <summary>
    ///     Test that GetFiles without a constraint returns all matched files including those outside needs-review.
    /// </summary>
    [Fact]
    public void ReviewSet_GetFiles_WithoutConstraint_ReturnsAllMatchedFiles()
    {
        // Arrange — source file in src/ and a generated file in src/bin/
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        var binDir = PathHelpers.SafePathCombine(srcDir, "bin");
        Directory.CreateDirectory(srcDir);
        Directory.CreateDirectory(binDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(binDir, "Generated.cs"), "// generated");

        var reviewSet = new ReviewSet("Test", "Test Review", ["src/**/*.cs"], []);

        // Act
        var files = reviewSet.GetFiles(_testDirectory);

        // Assert — both files are returned when no constraint is applied
        Assert.Equal(2, files.Count);
        Assert.Contains("src/A.cs", files);
        Assert.Contains("src/bin/Generated.cs", files);
    }

    /// <summary>
    ///     Test that GetFingerprint with a constraint excludes files outside the constraint
    ///     from the hash so that build artifacts do not affect the fingerprint.
    /// </summary>
    [Fact]
    public void ReviewSet_GetFingerprint_WithConstraint_ExcludesBuildArtifacts()
    {
        // Arrange — two directories: one with source only, one with source + generated file
        var dirClean = PathHelpers.SafePathCombine(_testDirectory, "clean");
        var dirBuilt = PathHelpers.SafePathCombine(_testDirectory, "built");
        var dirCleanSrc = PathHelpers.SafePathCombine(dirClean, "src");
        var dirBuiltSrc = PathHelpers.SafePathCombine(dirBuilt, "src");
        var binDir = PathHelpers.SafePathCombine(dirBuiltSrc, "bin");
        Directory.CreateDirectory(dirCleanSrc);
        Directory.CreateDirectory(binDir);
        File.WriteAllText(PathHelpers.SafePathCombine(dirCleanSrc, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(dirBuiltSrc, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(binDir, "Generated.cs"), "// generated");

        var reviewSet = new ReviewSet("Test", "Test Review", ["src/**/*.cs"], []);

        // The constraint mirrors needs-review: all *.cs files except bin/
        var constraint = new HashSet<string>(["src/A.cs"], StringComparer.Ordinal);

        // Act
        var fpClean = reviewSet.GetFingerprint(dirClean, constraint);
        var fpBuilt = reviewSet.GetFingerprint(dirBuilt, constraint);

        // Assert — the generated file is excluded by the constraint; fingerprints are equal
        Assert.Equal(fpClean, fpBuilt);
    }

    /// <summary>
    ///     Test that PublishReviewPlan excludes build-artifact files from review set coverage
    ///     when needs-review patterns exclude build output directories.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewPlan_ReviewSetExcludesBuildArtifacts()
    {
        // Arrange — source file in src/ and a generated file in src/bin/
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        var binDir = PathHelpers.SafePathCombine(srcDir, "bin");
        Directory.CreateDirectory(srcDir);
        Directory.CreateDirectory(binDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(binDir, "Generated.cs"), "// generated");

        // needs-review includes *.cs but excludes bin/; review set uses a broad pattern
        var yaml = """
            needs-review:
              - "**/*.cs"
              - "!**/bin/**"
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
            """;
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Act
        var result = config.PublishReviewPlan(_testDirectory);

        // Assert — review set reports 1 file (not 2), and the generated file is not listed as covered
        Assert.Contains("| Core-Logic |", result.Markdown);
        Assert.Contains("| Core-Logic | Review of core business logic | 1 |", result.Markdown);
        Assert.False(result.HasIssues, "The one needs-review file should be covered");
    }

    /// <summary>
    ///     Test that PublishReviewReport computes a fingerprint consistent with PublishReviewPlan
    ///     when needs-review excludes build output directories.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_PublishReviewReport_FingerprintConsistentWithPlan()
    {
        // Arrange — source file in src/ and a generated file in src/bin/
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        var binDir = PathHelpers.SafePathCombine(srcDir, "bin");
        Directory.CreateDirectory(srcDir);
        Directory.CreateDirectory(binDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(binDir, "Generated.cs"), "// generated");

        var yaml = """
            needs-review:
              - "**/*.cs"
              - "!**/bin/**"
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
            """;
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Compute the fingerprint the same way PublishReviewReport will: via the constraint
        var needsReviewConstraint = new HashSet<string>(
            config.GetNeedsReviewFiles(_testDirectory), StringComparer.Ordinal);
        var expectedFingerprint = config.Reviews[0].GetFingerprint(_testDirectory, needsReviewConstraint);

        // Write an index entry using that fingerprint
        var indexPath = PathHelpers.SafePathCombine(_testDirectory, "index.json");
        File.WriteAllText(indexPath, $$"""
            {
              "reviews": [
                {
                  "id": "Core-Logic",
                  "fingerprint": "{{expectedFingerprint}}",
                  "date": "2026-06-23",
                  "result": "pass",
                  "file": "CR-2026-001.pdf"
                }
              ]
            }
            """);
        var index = ReviewIndex.Load(new EvidenceSource("fileshare", indexPath, null, null));

        // Act
        var result = config.PublishReviewReport(index, _testDirectory);

        // Assert — fingerprint matches (build artifact excluded); review is current
        Assert.False(result.HasIssues);
        Assert.Contains("\u2705 Current", result.Markdown);
    }

    /// <summary>
    ///     Test that ElaborateReviewSet includes a Context subsection with plain file paths
    ///     when global context files resolve.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_GlobalContext_AppearsInOutput()
    {
        // Arrange — create a source file and a context file; configure global context
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        var docsDir = PathHelpers.SafePathCombine(_testDirectory, "docs");
        Directory.CreateDirectory(srcDir);
        Directory.CreateDirectory(docsDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(docsDir, "design.md"), "# Design");

        var yaml = """
            context:
              - "docs/**/*.md"
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
            """;
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Act
        var result = config.ElaborateReviewSet("Core-Logic", _testDirectory);

        // Assert — context subsection is present, file is a plain-path list item, no scope labels
        Assert.Contains("## Context", result.Markdown);
        Assert.Contains("- `docs/design.md`", result.Markdown);
        Assert.DoesNotContain("[global]", result.Markdown);
        Assert.DoesNotContain("[local]", result.Markdown);
    }

    /// <summary>
    ///     Test that ElaborateReviewSet includes a Context subsection with plain file paths
    ///     when per-review-set context files resolve.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_LocalContext_AppearsInOutput()
    {
        // Arrange — create a source file and a context file; configure per-review-set context
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        var docsDir = PathHelpers.SafePathCombine(_testDirectory, "docs");
        Directory.CreateDirectory(srcDir);
        Directory.CreateDirectory(docsDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(docsDir, "design.md"), "# Design");

        var yaml = """
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
                context:
                  - "docs/**/*.md"
            """;
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Act
        var result = config.ElaborateReviewSet("Core-Logic", _testDirectory);

        // Assert — context subsection is present, file is a plain-path list item, no scope labels
        Assert.Contains("## Context", result.Markdown);
        Assert.Contains("- `docs/design.md`", result.Markdown);
        Assert.DoesNotContain("[global]", result.Markdown);
        Assert.DoesNotContain("[local]", result.Markdown);
    }

    /// <summary>
    ///     Test that ElaborateReviewSet includes both global and per-review-set context files in the
    ///     Context subsection, regardless of which source contributed each file.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_BothGlobalAndLocalContextAppear()
    {
        // Arrange — create a global context file (zzz/ sorts after aaa/ so lexicographic order
        // would list aaa/ first; this ensures the test is not accidentally passing due to
        // source-ordering coinciding with alphabetic ordering)
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        var zzzDir = PathHelpers.SafePathCombine(_testDirectory, "zzz");
        var aaaDir = PathHelpers.SafePathCombine(_testDirectory, "aaa");
        Directory.CreateDirectory(srcDir);
        Directory.CreateDirectory(zzzDir);
        Directory.CreateDirectory(aaaDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(zzzDir, "global.md"), "# Global");
        File.WriteAllText(PathHelpers.SafePathCombine(aaaDir, "local.md"), "# Local");

        var yaml = """
            context:
              - "zzz/**/*.md"
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
                context:
                  - "aaa/**/*.md"
            """;
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Act
        var result = config.ElaborateReviewSet("Core-Logic", _testDirectory);

        // Assert — both files appear as plain-path list items (order-agnostic)
        Assert.Contains("- `zzz/global.md`", result.Markdown);
        Assert.Contains("- `aaa/local.md`", result.Markdown);
    }

    /// <summary>
    ///     Test that ElaborateReviewSet omits the Context subsection when no context files resolve.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_NoContext_ContextSectionOmitted()
    {
        // Arrange — config with no context entries; one source file present
        var config = ReviewMarkConfiguration.Parse(MinimalYaml);
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        Directory.CreateDirectory(srcDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");

        // Act
        var result = config.ElaborateReviewSet("Core-Logic", _testDirectory);

        // Assert — the Context heading must not appear when there are no context files
        Assert.DoesNotContain("## Context", result.Markdown);
    }

    /// <summary>
    ///     Test that context files do not appear in the Files subsection of ElaborateReviewSet output.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_ContextNotUnderReview()
    {
        // Arrange — source file in src/, context file in docs/; context not in paths:
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        var docsDir = PathHelpers.SafePathCombine(_testDirectory, "docs");
        Directory.CreateDirectory(srcDir);
        Directory.CreateDirectory(docsDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(docsDir, "design.md"), "# Design");

        var yaml = """
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
                context:
                  - "docs/**/*.md"
            """;
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Act
        var result = config.ElaborateReviewSet("Core-Logic", _testDirectory);

        // Assert — Files subsection contains only the source file, not the context file
        Assert.Contains("## Files", result.Markdown);
        Assert.Contains("`src/A.cs`", result.Markdown);

        // Extract just the Files section content to verify the context file is absent there
        var filesIndex = result.Markdown.IndexOf("## Files", StringComparison.Ordinal);
        var filesSection = result.Markdown[filesIndex..];
        Assert.DoesNotContain("`docs/design.md`", filesSection);
    }

    /// <summary>
    ///     Test that ElaborateReviewSet suppresses a context file from the Context subsection
    ///     when that same file also appears in the review set's paths: list.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_FileInBothContextAndPaths_SuppressedFromContext()
    {
        // Arrange — context file in docs/ and source file in src/; global context matches docs/,
        // and paths: matches both docs/ and src/
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        var docsDir = PathHelpers.SafePathCombine(_testDirectory, "docs");
        Directory.CreateDirectory(srcDir);
        Directory.CreateDirectory(docsDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(docsDir, "introduction.md"), "# Introduction");

        var yaml = """
            context:
              - "docs/**/*.md"
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "docs/**/*.md"
                  - "src/**/*.cs"
            """;
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Act
        var result = config.ElaborateReviewSet("Core-Logic", _testDirectory);

        // Assert — docs/introduction.md is present in the Files subsection
        var filesIndex = result.Markdown.IndexOf("## Files", StringComparison.Ordinal);
        var filesSection = result.Markdown[filesIndex..];
        Assert.Contains("- `docs/introduction.md`", filesSection);

        // Assert — docs/introduction.md is absent from the Context subsection
        var contextIndex = result.Markdown.IndexOf("## Context", StringComparison.Ordinal);
        if (contextIndex >= 0)
        {
            var contextSection = result.Markdown[contextIndex..filesIndex];
            Assert.DoesNotContain("`docs/introduction.md`", contextSection);
        }

        // Assert — the path appears exactly once as a list item (in Files only)
        var occurrences = result.Markdown.Split("- `docs/introduction.md`").Length - 1;
        Assert.Equal(1, occurrences);
    }

    /// <summary>
    ///     Test that ElaborateReviewSet does not suppress a context file from the Context
    ///     subsection when that file does not appear in the review set's paths: list.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_ContextFileNotInPaths_NotSuppressed()
    {
        // Arrange — context file in docs/ and source file in src/; global context matches docs/,
        // but paths: matches only src/
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        var docsDir = PathHelpers.SafePathCombine(_testDirectory, "docs");
        Directory.CreateDirectory(srcDir);
        Directory.CreateDirectory(docsDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "B.cs"), "class B {}");
        File.WriteAllText(PathHelpers.SafePathCombine(docsDir, "context.md"), "# Context");

        var yaml = """
            context:
              - "docs/**/*.md"
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
            """;
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Act
        var result = config.ElaborateReviewSet("Core-Logic", _testDirectory);

        // Assert — docs/context.md appears in the Context subsection
        Assert.Contains("## Context", result.Markdown);
        var contextIndex = result.Markdown.IndexOf("## Context", StringComparison.Ordinal);
        var filesIndex = result.Markdown.IndexOf("## Files", StringComparison.Ordinal);
        var contextSection = result.Markdown[contextIndex..filesIndex];
        Assert.Contains("`docs/context.md`", contextSection);

        // Assert — docs/context.md does NOT appear in the Files subsection
        var filesSection = result.Markdown[filesIndex..];
        Assert.DoesNotContain("`docs/context.md`", filesSection);
    }

    /// <summary>
    ///     Test that Load returns a lint warning when a top-level needs-review list contains
    ///     a whitespace-only entry, and that the valid pattern is still present in the configuration.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_WhitespaceOnlyNeedsReviewEntry_ReturnsLintWarning()
    {
        // Arrange — write a config with one valid and one whitespace-only needs-review pattern
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, """
            needs-review:
              - "**/*.cs"
              - "   "
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
            """);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert — warning issued for the whitespace-only entry; configuration is still returned
        // with the valid pattern retained and the whitespace entry silently dropped
        Assert.NotNull(result.Configuration);
        Assert.Single(result.Issues);
        Assert.Equal(LintSeverity.Warning, result.Issues[0].Severity);
        Assert.Contains("needs-review", result.Issues[0].Description);
        Assert.Single(result.Configuration.NeedsReviewPatterns);
        Assert.Equal("**/*.cs", result.Configuration.NeedsReviewPatterns[0]);
    }

    /// <summary>
    ///     Test that Load returns a lint warning when the top-level context list contains
    ///     a whitespace-only entry.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_WhitespaceOnlyGlobalContextEntry_ReturnsLintWarning()
    {
        // Arrange — write a config with a valid and a whitespace-only global context entry
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, """
            context:
              - "docs/**/*.md"
              - "   "
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
            """);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert — a warning is issued for the whitespace-only entry; configuration is still returned
        Assert.NotNull(result.Configuration);
        Assert.Single(result.Issues);
        Assert.Equal(LintSeverity.Warning, result.Issues[0].Severity);
        Assert.Contains("context", result.Issues[0].Description);
    }

    /// <summary>
    ///     Test that Load returns a lint warning when a per-review-set paths list contains
    ///     a whitespace-only entry alongside at least one valid entry, and that the valid
    ///     pattern is still present in the review set.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_Load_WhitespaceOnlyPathsEntry_ReturnsLintWarning()
    {
        // Arrange — write a config with one valid and one whitespace-only paths entry in a review set
        var configPath = PathHelpers.SafePathCombine(_testDirectory, ".reviewmark.yaml");
        File.WriteAllText(configPath, """
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
                  - "   "
            """);

        // Act
        var result = ReviewMarkConfiguration.Load(configPath);

        // Assert — warning issued for the whitespace-only entry; configuration is still returned
        // with the valid pattern retained and the whitespace entry silently dropped
        Assert.NotNull(result.Configuration);
        Assert.Single(result.Issues);
        Assert.Equal(LintSeverity.Warning, result.Issues[0].Severity);
        Assert.Contains("paths", result.Issues[0].Description);
        Assert.Single(result.Configuration.Reviews[0].Paths);
        Assert.Equal("src/**/*.cs", result.Configuration.Reviews[0].Paths[0]);
    }

    // -------------------------------------------------------------------------
    // Context exclusion pattern tests
    // -------------------------------------------------------------------------

    /// <summary>
    ///     Test that a per-review-set exclusion pattern (! prefix) suppresses a file that was
    ///     added by the global context, so the excluded file does not appear anywhere in the output.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_PerSetContextExcludesGlobalFile()
    {
        // Arrange — create docs/intro.md, docs/design.md, and src/A.cs on disk
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        var docsDir = PathHelpers.SafePathCombine(_testDirectory, "docs");
        Directory.CreateDirectory(srcDir);
        Directory.CreateDirectory(docsDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(docsDir, "intro.md"), "# Introduction");
        File.WriteAllText(PathHelpers.SafePathCombine(docsDir, "design.md"), "# Design");

        // Global context matches both docs/*.md files; per-review-set context excludes intro.md
        var yaml = """
            context:
              - "docs/**/*.md"
            evidence-source:
              type: none
            reviews:
              - id: Core-Logic
                title: Review of core business logic
                paths:
                  - "src/**/*.cs"
                context:
                  - "!docs/intro.md"
            """;
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Act
        var result = config.ElaborateReviewSet("Core-Logic", _testDirectory);

        // Assert — docs/design.md is in the Context subsection (not excluded)
        Assert.Contains("## Context", result.Markdown);
        Assert.Contains("- `docs/design.md`", result.Markdown);

        // Assert — docs/intro.md does NOT appear anywhere in the output (excluded by per-set pattern)
        Assert.DoesNotContain("docs/intro.md", result.Markdown);
    }

    /// <summary>
    ///     Test that a per-review-set context exclusion only affects that review set and does not
    ///     suppress the excluded file from another review set that does not carry the exclusion.
    /// </summary>
    [Fact]
    public void ReviewMarkConfiguration_ElaborateReviewSet_ExclusionDoesNotAffectOtherReviewSets()
    {
        // Arrange — create docs/intro.md, src/A.cs, and src/B.cs on disk
        var srcDir = PathHelpers.SafePathCombine(_testDirectory, "src");
        var docsDir = PathHelpers.SafePathCombine(_testDirectory, "docs");
        Directory.CreateDirectory(srcDir);
        Directory.CreateDirectory(docsDir);
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "A.cs"), "class A {}");
        File.WriteAllText(PathHelpers.SafePathCombine(srcDir, "B.cs"), "class B {}");
        File.WriteAllText(PathHelpers.SafePathCombine(docsDir, "intro.md"), "# Introduction");

        // Global context matches docs/intro.md; ReviewSet-A excludes it, ReviewSet-B does not
        var yaml = """
            context:
              - "docs/**/*.md"
            evidence-source:
              type: none
            reviews:
              - id: ReviewSet-A
                title: Review set A
                paths:
                  - "src/A.cs"
                context:
                  - "!docs/intro.md"
              - id: ReviewSet-B
                title: Review set B
                paths:
                  - "src/B.cs"
            """;
        var config = ReviewMarkConfiguration.Parse(yaml);

        // Act
        var resultA = config.ElaborateReviewSet("ReviewSet-A", _testDirectory);
        var resultB = config.ElaborateReviewSet("ReviewSet-B", _testDirectory);

        // Assert — ReviewSet-A does NOT contain docs/intro.md (exclusion applied)
        Assert.DoesNotContain("docs/intro.md", resultA.Markdown);

        // Assert — ReviewSet-B DOES contain docs/intro.md (exclusion is per-set only)
        Assert.Contains("## Context", resultB.Markdown);
        Assert.Contains("- `docs/intro.md`", resultB.Markdown);
    }
}
