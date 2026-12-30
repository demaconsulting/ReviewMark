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

using System.Reflection;
using System.Text;
using SharpYaml;
using SharpYaml.Events;
using SharpYaml.Model;

namespace OtsSoftwareTests;

/// <summary>
///     OTS software tests for the SharpYaml library, proving the behaviors that ReviewMark relies on to read
///     <c>.reviewmark.yaml</c> files, which may come from untrusted authors.
/// </summary>
/// <remarks>
///     ReviewMark reads YAML only through its configuration reader: the parsing events (with a nesting limit) for the
///     whole-text checks, and the bounded node-tree deserializer for the values. These tests record, directly against
///     the library, the behaviors that ReviewMark's own tests cannot show on their own: the fixed limits, the
///     lenient places that ReviewMark guards itself (aliases as keys, later documents, unknown tags) and the
///     zero-based marks. They use only the public API of the package with explicit limits, and never the unbounded
///     model loader, so that a SharpYaml upgrade that changes one of them fails here first, whichever version the
///     build resolves.
/// </remarks>
public sealed class SharpYamlTests
{
    /// <summary>
    ///     The nesting limit of ReviewMark, written out so that the tests do not depend on the library default.
    /// </summary>
    private const int MaxDepth = 64;

    /// <summary>
    ///     The options of the configuration reader: the Core schema and the fixed limits.
    /// </summary>
    private static readonly YamlSerializerOptions Options = new()
    {
        MaxDepth = MaxDepth,
        MaxAliasExpansion = 100_000,
        Schema = YamlSchemaKind.Core
    };

    /// <summary>
    ///     Reads every parsing event of a text with the nesting limit of ReviewMark.
    /// </summary>
    /// <param name="text">The YAML text.</param>
    /// <returns>The events in order.</returns>
    private static List<ParsingEvent> Events(string text)
    {
        using var reader = new StringReader(text);
        var parser = Parser.CreateParser(reader, MaxDepth);
        var events = new List<ParsingEvent>();
        while (parser.MoveNext())
        {
            events.Add(parser.Current!);
        }

        return events;
    }

    /// <summary>
    ///     Builds a document whose aliases expand to far more nodes than the fixed bound (nine aliases per level, six
    ///     levels: more than half a million nodes from a few hundred bytes).
    /// </summary>
    /// <returns>The text of the document.</returns>
    private static string AliasFanOut()
    {
        var text = new StringBuilder("l0: &l0 [x]\n");
        for (var level = 1; level <= 6; level++)
        {
            var items = string.Join(", ", Enumerable.Repeat($"*l{level - 1}", 9));
            text.Append($"l{level}: &l{level} [{items}]\n");
        }

        return text.ToString();
    }

    /// <summary>
    ///     Proves that the assembly is the SharpYaml package. The behavior tests that follow prove that the resolved
    ///     version meets the requirements, so this check names no particular version.
    /// </summary>
    [Fact]
    public void SharpYaml_Assembly_IsTheExpectedPackage()
    {
        // Arrange: the assembly of the library
        var assembly = typeof(YamlSerializer).Assembly;

        // Act: read its name and informational version
        var name = assembly.GetName().Name;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        // Assert: the package is SharpYaml and reports a version
        Assert.Equal("SharpYaml", name);
        Assert.False(string.IsNullOrWhiteSpace(version));
    }

    /// <summary>
    ///     Proves that a document is read into a node tree of mappings, sequences, and scalars, whose positions count
    ///     from zero and whose keys keep their hyphens.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_NodeTree_HasScalarSequenceMappingAndZeroBasedMarks()
    {
        // Act: read a mapping that holds a hyphenated key whose mapping holds a sequence
        var root = YamlSerializer.Deserialize<YamlElement>("evidence-source:\n  paths: [a, b]\n", Options);

        // Assert: the key is at line 0 and column 0, the inner sequence at line 1 and column 9
        var mapping = Assert.IsType<YamlMapping>(root);
        var (key, value) = mapping[0];
        var inner = Assert.IsType<YamlMapping>(value);
        var list = Assert.IsType<YamlSequence>(inner[0].Value);
        var keyMark = Assert.IsType<YamlValue>(key).Scalar.Start;
        Assert.Equal("evidence-source", ((YamlValue)key).Value);
        Assert.Equal((0, 0), (keyMark.Line, keyMark.Column));
        Assert.Equal((1, 9), (list.SequenceStart.Start.Line, list.SequenceStart.Start.Column));
        Assert.Equal(["a", "b"], list.Select(item => Assert.IsType<YamlValue>(item).Value).ToArray());
    }

    /// <summary>
    ///     Proves that a number, a boolean word, and a quoted null are exposed as the text that was written, with the
    ///     style that tells a quoted value from a plain one.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_ScalarText_IsKeptAsWritten()
    {
        // Act: a number with a leading zero, a YAML 1.1 boolean word, a tilde, and a quoted null
        var root = Assert.IsType<YamlMapping>(
            YamlSerializer.Deserialize<YamlElement>("a: 010\nb: yes\nc: ~\nd: 'null'\n", Options));
        var values = root.Select(pair => Assert.IsType<YamlValue>(pair.Value)).ToList();

        // Assert: the text as written, and the quoted null is not a plain scalar
        Assert.Equal(["010", "yes", "~", "null"], values.Select(v => v.Value).ToArray());
        Assert.Equal(ScalarStyle.Plain, values[2].Scalar.Style);
        Assert.Equal(ScalarStyle.SingleQuoted, values[3].Scalar.Style);
    }

    /// <summary>
    ///     Proves that a key with no value loads as an empty plain scalar and a quoted empty string as an empty
    ///     scalar of another style, so that a missing value can be told from an empty string.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_KeyWithNoValue_IsEmptyPlainScalar()
    {
        // Act: a bare key and a quoted empty string
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>("a:\nb: ''\n", Options));
        var bare = Assert.IsType<YamlValue>(root[0].Value);
        var quoted = Assert.IsType<YamlValue>(root[1].Value);

        // Assert: the texts and styles
        Assert.Equal(string.Empty, bare.Value);
        Assert.Equal(ScalarStyle.Plain, bare.Scalar.Style);
        Assert.Equal(string.Empty, quoted.Value);
        Assert.NotEqual(ScalarStyle.Plain, quoted.Scalar.Style);
    }

    /// <summary>
    ///     Proves that a tag is accepted by the deserializer and exposed on the node, with the spelling of the YAML 1.2
    ///     Core schema tags that ReviewMark allows, which is why the configuration reader rejects other tags itself.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_CustomTag_IsAcceptedAndExposedOnTheNode()
    {
        // Act: a Core schema tag, a custom tag on a sequence, and an untagged value
        var root = Assert.IsType<YamlMapping>(
            YamlSerializer.Deserialize<YamlElement>("a: !!str x\nb: !custom [y]\nc: plain\n", Options));
        var tags = root.Select(pair => pair.Value!.Tag).ToArray();

        // Assert: the tags as the parser resolved them; an untagged node has no tag text
        Assert.Equal("tag:yaml.org,2002:str", tags[0]);
        Assert.Equal("!custom", tags[1]);
        Assert.True(string.IsNullOrEmpty(tags[2]));
    }

    /// <summary>
    ///     Proves that a merge key is an ordinary key and is not expanded by the library, which is why ReviewMark
    ///     refuses the merge key itself, on the parsing events.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_MergeKey_IsAnOrdinaryKey()
    {
        // Act: a mapping with a merge key that names an aliased mapping
        var root = Assert.IsType<YamlMapping>(
            YamlSerializer.Deserialize<YamlElement>("base: &b {x: 1}\nd:\n  <<: *b\n", Options));
        var d = Assert.IsType<YamlMapping>(root[1].Value);

        // Assert: one key named <<, whose value is a copy of the aliased mapping
        Assert.Single(d);
        Assert.Equal("<<", Assert.IsType<YamlValue>(d[0].Key).Value);
        Assert.IsType<YamlMapping>(d[0].Value);
    }

    /// <summary>
    ///     Proves that a mapping that holds a key twice loads with both entries in document order, and that a keyed
    ///     lookup of such a mapping throws <see cref="ArgumentException"/>, which is why ReviewMark reads a mapping only
    ///     by enumeration, after it has refused a repeated key on the parsing events.
    /// </summary>
    [Fact]
    public void SharpYaml_YamlMapping_DuplicateKey_LoadsButLookupThrowsArgumentException()
    {
        // Act: a mapping with the key a twice
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>("a: 1\nb: 2\na: 3\n", Options));

        // Assert: three entries in document order, and a lookup of any key (even a missing one) throws
        Assert.Equal(3, root.Count);
        Assert.Equal(["1", "2", "3"], root.Select(pair => Assert.IsType<YamlValue>(pair.Value).Value).ToArray());
        Assert.Throws<ArgumentException>(() => root.ContainsKey("missing"));
    }

    /// <summary>
    ///     Proves that the deserializer reads the first document only and ignores a later one even when it is
    ///     malformed, which is why ReviewMark parses the whole text to events first and counts the documents.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_MalformedSecondDocument_IsIgnored()
    {
        // Act: a valid first document and a malformed second one
        var root = YamlSerializer.Deserialize<YamlElement>("a: 1\n---\nb: [unclosed\n", Options);

        // Assert: the first document is returned and no error is raised
        Assert.Single(Assert.IsType<YamlMapping>(root));
    }

    /// <summary>
    ///     Proves that an alias in the node tree is a copy of the anchored node that keeps the position of the anchor,
    ///     so that an alias used as a key cannot be told from the scalar it copies, which is why ReviewMark checks the
    ///     keys on the events.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_Alias_IsCopyThatKeepsPositionOfAnchor()
    {
        // Act: a scalar anchored on line 0, used again as a value and as a key on later lines
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>(
            "a: &x needs-review\nb: *x\n*x : 1\n", Options));
        var asValue = Assert.IsType<YamlValue>(root[1].Value);
        var asKey = Assert.IsType<YamlValue>(root[2].Key);

        // Assert: both copies hold the text and the position of the anchor, not of the alias
        Assert.Equal("needs-review", asValue.Value);
        Assert.Equal("needs-review", asKey.Value);
        Assert.Equal((0, 3), (asValue.Scalar.Start.Line, asValue.Scalar.Start.Column));
        Assert.Equal((0, 3), (asKey.Scalar.Start.Line, asKey.Scalar.Start.Column));
    }

    /// <summary>
    ///     Proves that an alias of an anchor that was never defined fails with a <see cref="YamlException"/> at the
    ///     position of the alias.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_UnknownAlias_ThrowsYamlException()
    {
        // Act: an alias with no anchor
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>("a: *missing\n", Options));

        // Assert: the reason names the alias, at its zero-based position
        Assert.Contains("*missing", failure.Reason, StringComparison.Ordinal);
        Assert.Equal((0, 3), (failure.Start.Line, failure.Start.Column));
    }

    /// <summary>
    ///     Proves that the parser exposes an alias as an <see cref="AnchorAlias"/> event that is not a
    ///     <see cref="NodeEvent"/>, with its name and zero-based position, and exposes the anchor on the anchored
    ///     node, so that ReviewMark checks aliases explicitly.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_Aliases_AreAnchorAliasEventsAndNotNodeEvents()
    {
        // Act: an anchor, an alias value, and an alias key
        var events = Events("a: &x [1]\nb: *x\n*x : 2\n");
        var aliases = events.OfType<AnchorAlias>().ToList();
        var aliasEvents = events.Where(e => e is AnchorAlias).ToList();

        // Assert: two aliases named x, neither is a node event, at their zero-based positions; the anchor is on the node
        Assert.Equal("x", Assert.Single(events.OfType<SequenceStart>()).Anchor);
        Assert.Equal(["x", "x"], aliases.Select(alias => alias.Value).ToArray());
        Assert.Equal(2, aliasEvents.Count);
        Assert.All(aliasEvents, e => Assert.False(e is NodeEvent));
        Assert.Equal([(1, 3), (2, 0)], aliases.Select(alias => (alias.Start.Line, alias.Start.Column)).ToArray());
    }

    /// <summary>
    ///     Proves that every document of a stream is visible as a document event with its position, and that a syntax
    ///     error throws a <see cref="YamlException"/> with a reason and a zero-based position.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_DocumentsAndSyntaxErrors_Reported()
    {
        // Act: two documents, and a flow sequence that is not closed
        var documents = Events("a: 1\n---\nb: 2\n").OfType<DocumentStart>().ToList();
        var error = Assert.ThrowsAny<YamlException>(() => Events("needs-review: [unclosed\n"));

        // Assert: both documents with their marks, and the error reason and position
        Assert.Equal([(0, 0), (1, 0)], documents.Select(d => (d.Start.Line, d.Start.Column)).ToArray());
        Assert.False(string.IsNullOrEmpty(error.Reason));
        Assert.Equal(1, error.Start.Line);
    }

    /// <summary>
    ///     Proves that a control character outside the YAML character set throws a <see cref="YamlException"/> at its
    ///     position, plain or quoted, while the replacement character U+FFFD loads.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_ControlCharacter_ThrowsYamlException()
    {
        // Act: a control character in a plain and in a quoted scalar, and the replacement character
        var plain = Assert.ThrowsAny<YamlException>(() => Events("a: b\u0001c\n"));
        var quoted = Assert.ThrowsAny<YamlException>(() => Events("a: \"b\u0001c\"\n"));
        var replacementCharacter = char.ConvertFromUtf32(0xFFFD);
        var replacement = Events("a: b" + replacementCharacter + "c\n").OfType<Scalar>().Last();

        // Assert: each failure is at the character (zero-based), and the replacement character is text
        Assert.Equal((0, 4), (plain.Start.Line, plain.Start.Column));
        Assert.Equal((0, 5), (quoted.Start.Line, quoted.Start.Column));
        Assert.Contains("character", plain.Reason, StringComparison.Ordinal);
        Assert.Equal("b" + replacementCharacter + "c", replacement.Value);
    }

    /// <summary>
    ///     Proves that the alias expansion limit bounds a document whose aliases fan out, so that it fails as a
    ///     <see cref="YamlException"/> instead of expanding without end.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_AliasFanOut_IsBoundedByMaxAliasExpansion()
    {
        // Act: read the alias bomb with the bounded options
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>(AliasFanOut(), Options));

        // Assert: the reason names the limit
        Assert.Contains("100000", failure.Reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the deserializer refuses a document nested beyond 64 levels with a <see cref="YamlException"/>
    ///     that names the limit, and that 64 levels still load.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_NestingBeyondSixtyFour_ThrowsYamlException()
    {
        // Act: 64 and 65 nested flow sequences
        var loaded = YamlSerializer.Deserialize<YamlElement>(new string('[', 64) + new string(']', 64), Options);
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>(new string('[', 65) + new string(']', 65), Options));

        // Assert: 64 levels load, and the 65th level fails at its position
        Assert.NotNull(loaded);
        Assert.Contains("maximum nesting depth of 64", failure.Reason, StringComparison.Ordinal);
        Assert.Equal((0, 64), (failure.Start.Line, failure.Start.Column));
    }

    /// <summary>
    ///     Proves that the deserializer refuses a document nested a hundred thousand levels with a
    ///     <see cref="YamlException"/> and does not overflow the stack, so that the nesting limit protects the process.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_NestingOneHundredThousand_FailsWithoutStackOverflow()
    {
        // Act / Assert: flow and block nesting both fail (a stack overflow would end the test process, not fail this test)
        Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>(new string('[', 100_000) + new string(']', 100_000), Options));
        Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>(string.Concat(Enumerable.Repeat("- ", 100_000)) + "x", Options));
    }

    /// <summary>
    ///     Proves that the event parser created with a nesting limit of 64 refuses the 65th level with a
    ///     <see cref="YamlException"/> at its position, and reads 64 levels.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_NestingBeyondSixtyFour_ThrowsYamlException()
    {
        // Act: 64 and 65 nested flow sequences
        var loaded = Events(new string('[', 64) + new string(']', 64));
        var failure = Assert.ThrowsAny<YamlException>(() => Events(new string('[', 65) + new string(']', 65)));

        // Assert: 64 levels give 64 sequence starts; the failure names the limit at the level that exceeds it
        Assert.Equal(64, loaded.OfType<SequenceStart>().Count());
        Assert.Contains("maximum nesting depth of 64", failure.Reason, StringComparison.Ordinal);
        Assert.Equal((0, 64), (failure.Start.Line, failure.Start.Column));
    }

    /// <summary>
    ///     Proves that the event parser refuses a text nested a hundred thousand levels with a
    ///     <see cref="YamlException"/> and does not overflow the stack.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_NestingOneHundredThousand_FailsWithoutStackOverflow()
    {
        // Act / Assert: flow and block nesting both fail (a stack overflow would end the test process, not fail this test)
        Assert.ThrowsAny<YamlException>(() => Events(new string('[', 100_000) + new string(']', 100_000)));
        Assert.ThrowsAny<YamlException>(() => Events(string.Concat(Enumerable.Repeat("- ", 100_000)) + "x"));
    }
}
