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

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.ReviewMark.Cli;
using DemaConsulting.ReviewMark.Indexing;
using SharpYaml;
using SharpYaml.Events;
using YamlElement = SharpYaml.Model.YamlElement;
using YamlMapping = SharpYaml.Model.YamlMapping;
using YamlSequence = SharpYaml.Model.YamlSequence;
using YamlValue = SharpYaml.Model.YamlValue;

namespace DemaConsulting.ReviewMark.Configuration;

// ---------------------------------------------------------------------------
// Internal YAML deserialization models
// These private classes mirror the raw YAML structure and are not part of the
// public API. ReviewMarkYamlReader populates them from the kebab-case YAML key
// of each property (for example, NeedsReview from needs-review).
// ---------------------------------------------------------------------------

/// <summary>
///     Raw YAML deserialization model for the top-level .reviewmark.yaml document.
/// </summary>
file sealed class ReviewMarkYaml
{
    /// <summary>
    ///     Gets or sets the list of glob patterns that identify files requiring review.
    /// </summary>
    public List<string>? NeedsReview { get; set; }

    /// <summary>
    ///     Gets or sets the evidence-source configuration block.
    /// </summary>
    public EvidenceSourceYaml? EvidenceSource { get; set; }

    /// <summary>
    ///     Gets or sets the list of review set definitions.
    /// </summary>
    public List<ReviewSetYaml>? Reviews { get; set; }

    /// <summary>
    ///     Gets or sets the list of glob patterns that identify context files for all review sets.
    ///     Context files are reference material a reviewer must read; they are not subject to
    ///     coverage enforcement or fingerprint computation.
    /// </summary>
    public List<string>? Context { get; set; }
}

/// <summary>
///     Raw YAML deserialization model for the <c>evidence-source</c> block.
/// </summary>
file sealed class EvidenceSourceYaml
{
    /// <summary>
    ///     Gets or sets the source type (e.g. <c>url</c> or <c>fileshare</c>).
    /// </summary>
    public string? Type { get; set; }

    /// <summary>
    ///     Gets or sets the location URL or path for the evidence source.
    /// </summary>
    public string? Location { get; set; }

    /// <summary>
    ///     Gets or sets the optional credentials block.
    /// </summary>
    public EvidenceCredentialsYaml? Credentials { get; set; }
}

/// <summary>
///     Raw YAML deserialization model for the <c>credentials</c> block inside
///     <c>evidence-source</c>.
/// </summary>
file sealed class EvidenceCredentialsYaml
{
    /// <summary>
    ///     Gets or sets the environment-variable name that holds the username.
    /// </summary>
    public string? UsernameEnv { get; set; }

    /// <summary>
    ///     Gets or sets the environment-variable name that holds the password.
    /// </summary>
    public string? PasswordEnv { get; set; }
}

/// <summary>
///     Raw YAML deserialization model for an individual entry under <c>reviews</c>.
/// </summary>
file sealed class ReviewSetYaml
{
    /// <summary>
    ///     Gets or sets the unique identifier for the review set.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    ///     Gets or sets the human-readable title of the review set.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    ///     Gets or sets the list of glob patterns that make up this review set.
    /// </summary>
    public List<string>? Paths { get; set; }

    /// <summary>
    ///     Gets or sets the list of glob patterns that identify context files specific to this
    ///     review set.  Context files are reference material a reviewer must read; they are not
    ///     subject to coverage enforcement or fingerprint computation.
    /// </summary>
    public List<string>? Context { get; set; }
}

// ---------------------------------------------------------------------------
// File-local YAML reader — loads the YAML text and fills the models above
// ---------------------------------------------------------------------------

/// <summary>
///     File-local static reader that loads <c>.reviewmark.yaml</c> text through SharpYaml, with its own
///     checks first, and fills the raw <see cref="ReviewMarkYaml" /> model from the node tree.
/// </summary>
/// <remarks>
///     <para>
///         Everything that depends on how SharpYaml loads text is in this class: the fixed limits, the checks
///         that the node tree does not make for itself, and the reading of the tree. The tree is built only with
///         <c>YamlSerializer.Deserialize&lt;YamlElement&gt;</c> and explicit options (a nesting limit of
///         <see cref="MaxNestingDepth" /> levels, because a deeper document would overflow the stack, and an alias
///         expansion limit of <see cref="MaxAliasExpansion" /> nodes, because of alias bombs). The unbounded model
///         loader of SharpYaml (<c>YamlStream.Load</c>) is never used, and the text is always parsed as a string.
///     </para>
///     <para>
///         The node tree holds only the first document, and an alias that is used as a mapping key is
///         indistinguishable from the scalar it copies, so the whole text is first read as parsing events (no tree
///         is built): that finds a syntax error before the end of the first document, a second document (refused as
///         soon as it starts, as it always has been), a mapping key that is an alias
///         (<c>AnchorAlias</c> is not a <c>NodeEvent</c> in SharpYaml, so it is checked explicitly) or a collection,
///         a key that a mapping repeats, and a YAML merge key (<c>&lt;&lt;</c>), which YAML 1.2 does not define.
///         The tree is then read by enumeration, in document order, and an unknown key is ignored together with
///         its value. The tag of each key and of each value that is read must be in the YAML Core schema and fit
///         the node (see <see cref="CheckTag" />), so a tag never converts a value; the value under an unknown key
///         is not read, tag included. Every failure is a
///         <see cref="YamlException" /> that carries the zero-based position SharpYaml counts from; the callers
///         convert it to the one-based line and column of a diagnostic in one place (<see cref="LineOf" /> and
///         <see cref="ColumnOf" />). The class holds no state and is thread-safe.
///     </para>
/// </remarks>
file static class ReviewMarkYamlReader
{
    /// <summary>
    ///     The fixed nesting limit, in levels of mappings and sequences.
    /// </summary>
    private const int MaxNestingDepth = 64;

    /// <summary>
    ///     The fixed limit on the number of nodes that the aliases of a document may expand to.
    /// </summary>
    private const int MaxAliasExpansion = 100_000;

    /// <summary>
    ///     The tags of the YAML Core schema (<c>!!str</c> and its siblings), the only tags a configuration may carry.
    /// </summary>
    private static readonly HashSet<string> CoreTags = new(StringComparer.Ordinal)
    {
        "tag:yaml.org,2002:null",
        "tag:yaml.org,2002:bool",
        "tag:yaml.org,2002:int",
        "tag:yaml.org,2002:float",
        "tag:yaml.org,2002:str",
        "tag:yaml.org,2002:seq",
        "tag:yaml.org,2002:map"
    };

    /// <summary>
    ///     The tag of an explicit null.
    /// </summary>
    private const string NullTag = "tag:yaml.org,2002:null";

    /// <summary>
    ///     The YAML 1.1 merge key, which YAML 1.2 does not define and which a configuration may not use.
    /// </summary>
    private const string MergeKey = "<<";

    /// <summary>
    ///     Reads the first document of the text into the raw model.
    /// </summary>
    /// <param name="yaml">The YAML text. Must not be null.</param>
    /// <returns>
    ///     The raw model, or <c>null</c> for an empty or comment-only text, a document that holds only a marker
    ///     (<c>---</c>), or a document that is a null scalar.
    /// </returns>
    /// <exception cref="YamlException">
    ///     Thrown when the text is not valid YAML, is nested beyond <see cref="MaxNestingDepth" /> levels, expands
    ///     aliases beyond <see cref="MaxAliasExpansion" /> nodes, holds more than one document, has a mapping key
    ///     that is an alias or a collection, repeats a key within a mapping, uses the merge key <c>&lt;&lt;</c>,
    ///     carries a tag outside the YAML Core schema or a Core tag that does not match its node (<c>!!int abc</c>),
    ///     or does not have the shape of the model; the exception
    ///     carries the position of the problem.
    /// </exception>
    public static ReviewMarkYaml? Read(string yaml)
    {
        // Read the whole text as events first: this finds what the tree does not check
        CheckEvents(yaml);

        // Build the tree of the first document with the bounded deserializer
        var root = LoadDocument(yaml);
        if (root is null || IsNullNode(root))
        {
            return null;
        }

        return ReadRoot(root);
    }

    /// <summary>
    ///     Gets the one-based line that a diagnostic reports for a failure.
    /// </summary>
    /// <remarks>
    ///     SharpYaml counts lines from zero; a diagnostic counts from one. This is the one place where the two
    ///     are converted.
    /// </remarks>
    /// <param name="exception">The failure. Must not be null.</param>
    /// <returns>The one-based line.</returns>
    public static int LineOf(YamlException exception) => exception.Start.Line + 1;

    /// <summary>
    ///     Gets the one-based column that a diagnostic reports for a failure.
    /// </summary>
    /// <param name="exception">The failure. Must not be null.</param>
    /// <returns>The one-based column.</returns>
    public static int ColumnOf(YamlException exception) => exception.Start.Column + 1;

    /// <summary>
    ///     Describes a YAML failure for a message shown to the user.
    /// </summary>
    /// <remarks>
    ///     The <see cref="Exception.Message" /> of a SharpYaml failure starts with its own zero-based position,
    ///     which a diagnostic reports as a one-based line and column of its own, so the message is the
    ///     <see cref="YamlException.Reason" />. An exception that has no reason is described by its message alone.
    /// </remarks>
    /// <param name="exception">The failure. Must not be null.</param>
    /// <returns>The reason for the failure.</returns>
    public static string Describe(YamlException exception) =>
        string.IsNullOrEmpty(exception.Reason) ? exception.Message : exception.Reason;

    /// <summary>
    ///     Loads the first document of the text as a node tree with the fixed limits.
    /// </summary>
    /// <param name="yaml">The YAML text.</param>
    /// <returns>The root node, or <c>null</c> for an empty or comment-only text.</returns>
    /// <exception cref="YamlException">Thrown when the text cannot be loaded within the limits.</exception>
    private static YamlElement? LoadDocument(string yaml)
    {
        var options = new YamlSerializerOptions
        {
            MaxDepth = MaxNestingDepth,
            MaxAliasExpansion = MaxAliasExpansion,
            Schema = YamlSchemaKind.Core
        };

        try
        {
            return YamlSerializer.Deserialize<YamlElement>(yaml, options);
        }
        catch (YamlException ex) when (ex.Reason?.Contains("MaxAliasExpansion", StringComparison.Ordinal) == true)
        {
            // Say it in the words of ReviewMark, not in the words of the library's option names
            throw new YamlException(
                ex.Start,
                ex.End,
                $"The aliases of the document expand to more than {MaxAliasExpansion:N0} nodes");
        }
    }

    /// <summary>
    ///     Reads the whole text as parsing events and checks everything that the tree would not.
    /// </summary>
    /// <remarks>
    ///     The checks are made in the order of the text, so the first problem found is the one reported. A second
    ///     document is refused as soon as it starts, before its content is read, as it always has been, so a
    ///     syntax error inside a second document is not the problem reported. A node
    ///     inside a mapping is alternately a key and a value; a key that is an alias or a collection is refused,
    ///     with the reason that names the event that was found where a scalar was expected. A key that is the
    ///     merge key <c>&lt;&lt;</c> is refused (YAML 1.2 does not define it), and so is a key that its mapping
    ///     already holds, at the position of the second one.
    /// </remarks>
    /// <param name="yaml">The YAML text.</param>
    /// <exception cref="YamlException">Thrown for the first problem found.</exception>
    private static void CheckEvents(string yaml)
    {
        using var reader = new StringReader(yaml);
        var parser = Parser.CreateParser(reader, MaxNestingDepth);

        // One entry per open collection: for a mapping, whether its next node is a key and the keys it holds so
        // far; null for a sequence
        var open = new Stack<MappingFrame?>();
        var documents = 0;

        while (parser.MoveNext())
        {
            var current = parser.Current;

            // Only one document is allowed
            if (current is DocumentStart start && ++documents > 1)
            {
                throw new YamlException(start.Start, start.End, "Expected 'StreamEnd', got 'DocumentStart'");
            }

            // The end of a collection closes it
            if (current is MappingEnd or SequenceEnd)
            {
                open.Pop();
                continue;
            }

            // Every other event of interest is a node: an alias, a scalar, or the start of a collection
            if (current is not (NodeEvent or AnchorAlias))
            {
                continue;
            }

            // A node inside a mapping is alternately a key and a value; a key must be a scalar
            if (open.Count > 0 && open.Peek() is { } frame)
            {
                var isKey = frame.NextIsKey;
                frame.NextIsKey = !isKey;
                if (isKey)
                {
                    CheckKey(frame, current);
                }
            }

            // A collection holds the nodes that follow it until its end
            if (current is MappingStart)
            {
                open.Push(new MappingFrame());
            }
            else if (current is SequenceStart)
            {
                open.Push(null);
            }
        }
    }

    /// <summary>
    ///     Checks a node that is the key of a mapping: it must be a scalar, it must not be the merge key, and its
    ///     mapping must not hold it already.
    /// </summary>
    /// <param name="frame">The mapping that the key belongs to.</param>
    /// <param name="key">The parsing event of the key.</param>
    /// <exception cref="YamlException">Thrown, at the position of the key, when a check fails.</exception>
    private static void CheckKey(MappingFrame frame, ParsingEvent key)
    {
        if (key is not Scalar scalar)
        {
            throw new YamlException(key.Start, key.End, $"Expected 'Scalar', got '{key.GetType().Name}'");
        }

        // The merge key belongs to YAML 1.1; YAML 1.2 does not define it, so it is refused, not ignored
        var text = scalar.Value ?? string.Empty;
        if (text == MergeKey)
        {
            throw new YamlException(
                key.Start,
                key.End,
                $"The merge key '{MergeKey}' is not supported (it is not defined in YAML 1.2)");
        }

        // A key that is given twice in one mapping is an error; the position is that of the second
        if (!frame.Keys.Add(text))
        {
            throw new YamlException(key.Start, key.End, $"Duplicate key '{text}'");
        }
    }

    /// <summary>
    ///     The state of a mapping while its parsing events are read.
    /// </summary>
    private sealed class MappingFrame
    {
        /// <summary>
        ///     Gets or sets a value indicating whether the next node of the mapping is a key.
        /// </summary>
        public bool NextIsKey { get; set; } = true;

        /// <summary>
        ///     Gets the text of the keys that the mapping holds so far.
        /// </summary>
        public HashSet<string> Keys { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>
    ///     Reads the root node of the document into the raw model.
    /// </summary>
    /// <param name="root">The root node, which is not null.</param>
    /// <returns>The raw model.</returns>
    private static ReviewMarkYaml ReadRoot(YamlElement root)
    {
        var raw = new ReviewMarkYaml();

        // No key is repeated, because CheckEvents refuses a repeated key
        foreach (var (key, value) in EntriesOf(root))
        {
            switch (key)
            {
                case "needs-review":
                    raw.NeedsReview = ReadStringList(value);
                    break;
                case "evidence-source":
                    raw.EvidenceSource = ReadEvidenceSource(value);
                    break;
                case "reviews":
                    raw.Reviews = ReadReviewSets(value);
                    break;
                case "context":
                    raw.Context = ReadStringList(value);
                    break;
            }
        }

        return raw;
    }

    /// <summary>
    ///     Reads the <c>evidence-source</c> block.
    /// </summary>
    /// <param name="node">The node of the block.</param>
    /// <returns>The block, or <c>null</c> when the node is a null scalar.</returns>
    private static EvidenceSourceYaml? ReadEvidenceSource(YamlElement node)
    {
        if (IsNullNode(node))
        {
            return null;
        }

        var source = new EvidenceSourceYaml();
        foreach (var (key, value) in EntriesOf(node))
        {
            switch (key)
            {
                case "type":
                    source.Type = ReadString(value);
                    break;
                case "location":
                    source.Location = ReadString(value);
                    break;
                case "credentials":
                    source.Credentials = ReadCredentials(value);
                    break;
            }
        }

        return source;
    }

    /// <summary>
    ///     Reads the <c>credentials</c> block.
    /// </summary>
    /// <param name="node">The node of the block.</param>
    /// <returns>The block, or <c>null</c> when the node is a null scalar.</returns>
    private static EvidenceCredentialsYaml? ReadCredentials(YamlElement node)
    {
        if (IsNullNode(node))
        {
            return null;
        }

        var credentials = new EvidenceCredentialsYaml();
        foreach (var (key, value) in EntriesOf(node))
        {
            switch (key)
            {
                case "username-env":
                    credentials.UsernameEnv = ReadString(value);
                    break;
                case "password-env":
                    credentials.PasswordEnv = ReadString(value);
                    break;
            }
        }

        return credentials;
    }

    /// <summary>
    ///     Reads the <c>reviews</c> list.
    /// </summary>
    /// <param name="node">The node of the list.</param>
    /// <returns>The review sets, or <c>null</c> when the node is a null scalar.</returns>
    private static List<ReviewSetYaml>? ReadReviewSets(YamlElement node)
    {
        if (IsNullNode(node))
        {
            return null;
        }

        var sets = new List<ReviewSetYaml>();
        foreach (var item in SequenceOf(node))
        {
            // A null entry of the list is kept as null, as it always has been
            sets.Add(ReadReviewSet(item)!);
        }

        return sets;
    }

    /// <summary>
    ///     Reads one entry of the <c>reviews</c> list.
    /// </summary>
    /// <param name="node">The node of the entry.</param>
    /// <returns>The review set, or <c>null</c> when the node is a null scalar.</returns>
    private static ReviewSetYaml? ReadReviewSet(YamlElement node)
    {
        if (IsNullNode(node))
        {
            return null;
        }

        var set = new ReviewSetYaml();
        foreach (var (key, value) in EntriesOf(node))
        {
            switch (key)
            {
                case "id":
                    set.Id = ReadString(value);
                    break;
                case "title":
                    set.Title = ReadString(value);
                    break;
                case "paths":
                    set.Paths = ReadStringList(value);
                    break;
                case "context":
                    set.Context = ReadStringList(value);
                    break;
            }
        }

        return set;
    }

    /// <summary>
    ///     Reads a list of strings.
    /// </summary>
    /// <param name="node">The node of the list.</param>
    /// <returns>The strings (an entry that is a null scalar is <c>null</c>), or <c>null</c> for a null scalar.</returns>
    private static List<string>? ReadStringList(YamlElement node)
    {
        if (IsNullNode(node))
        {
            return null;
        }

        var items = new List<string>();
        foreach (var item in SequenceOf(node))
        {
            items.Add(ReadString(item)!);
        }

        return items;
    }

    /// <summary>
    ///     Reads a string.
    /// </summary>
    /// <remarks>
    ///     The text of a scalar is taken exactly as it was written, whatever its style or type: <c>123</c>,
    ///     <c>true</c>, and <c>yes</c> are the strings of those characters, and a quoted <c>'null'</c> is a string.
    /// </remarks>
    /// <param name="node">The node of the string.</param>
    /// <returns>The text, or <c>null</c> for a null scalar.</returns>
    private static string? ReadString(YamlElement node)
    {
        if (IsNullNode(node))
        {
            return null;
        }

        return node is YamlValue scalar
            ? scalar.Scalar.Value ?? string.Empty
            : throw Expected("Scalar", node);
    }

    /// <summary>
    ///     Checks the tag of a node that is read, and tells whether the node is a null scalar.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns><c>true</c> when the node is a null scalar.</returns>
    /// <exception cref="YamlException">
    ///     Thrown when the node carries a tag outside the YAML Core schema, or a Core tag that does not match it.
    /// </exception>
    private static bool IsNullNode(YamlElement node)
    {
        CheckTag(node);
        return IsNull(node);
    }

    /// <summary>
    ///     Checks that the tag of a node, if it has one, is in the YAML Core schema and fits the node.
    /// </summary>
    /// <remarks>
    ///     A tag never converts a value: <c>!!int</c>, <c>!!bool</c>, <c>!!float</c>, and <c>!!null</c> are accepted
    ///     only on a scalar that the Core schema reads as that type (the text of the value is kept as written, as for
    ///     an untagged scalar), <c>!!seq</c> only on a sequence, <c>!!map</c> only on a mapping, and <c>!!str</c> on
    ///     any scalar. Any other tag is refused. Only the nodes that ReviewMark reads are checked: the value under
    ///     an unknown key is ignored, tag included.
    /// </remarks>
    /// <param name="node">The node.</param>
    /// <exception cref="YamlException">
    ///     Thrown, at the node, when the tag is outside the Core schema or does not match the node.
    /// </exception>
    private static void CheckTag(YamlElement node)
    {
        var tag = TagOf(node);
        if (string.IsNullOrEmpty(tag))
        {
            return;
        }

        if (!CoreTags.Contains(tag))
        {
            throw new YamlException(StartOf(node), StartOf(node), $"Encountered an unresolved tag '{tag}'");
        }

        var fits = node switch
        {
            YamlValue scalar => ScalarFitsTag(tag, scalar.Scalar.Value ?? string.Empty),
            YamlMapping => tag == "tag:yaml.org,2002:map",
            YamlSequence => tag == "tag:yaml.org,2002:seq",
            _ => true
        };

        if (!fits)
        {
            throw new YamlException(StartOf(node), StartOf(node), $"The tag '{tag}' does not match the value");
        }
    }

    /// <summary>
    ///     Tells whether the text of a scalar is a value of the type that a Core tag names.
    /// </summary>
    /// <remarks>
    ///     The patterns are those of the Core schema of YAML 1.2. A float may be written as an integer.
    /// </remarks>
    /// <param name="tag">The Core tag.</param>
    /// <param name="text">The text of the scalar.</param>
    /// <returns><c>true</c> when the tag fits the text.</returns>
    private static bool ScalarFitsTag(string tag, string text) =>
        tag switch
        {
            "tag:yaml.org,2002:str" => true,
            NullTag => CoreNullRegex.IsMatch(text),
            "tag:yaml.org,2002:bool" => CoreBoolRegex.IsMatch(text),
            "tag:yaml.org,2002:int" => CoreIntRegex.IsMatch(text),
            "tag:yaml.org,2002:float" => CoreFloatRegex.IsMatch(text),
            _ => false
        };

    /// <summary>
    ///     The time limit of the matches of the Core schema patterns, which are linear but read untrusted text.
    /// </summary>
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    ///     The Core schema text of a null.
    /// </summary>
    private static readonly Regex CoreNullRegex = new(@"^(|~|null|Null|NULL)\z", RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    ///     The Core schema text of a boolean.
    /// </summary>
    private static readonly Regex CoreBoolRegex =
        new(@"^(true|True|TRUE|false|False|FALSE)\z", RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    ///     The Core schema text of an integer: decimal, octal (<c>0o</c>), or hexadecimal (<c>0x</c>).
    /// </summary>
    private static readonly Regex CoreIntRegex =
        new(@"^([-+]?[0-9]+|0o[0-7]+|0x[0-9a-fA-F]+)\z", RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    ///     The Core schema text of a float, including infinity and not-a-number.
    /// </summary>
    private static readonly Regex CoreFloatRegex = new(
        @"^([-+]?(\.[0-9]+|[0-9]+(\.[0-9]*)?)([eE][-+]?[0-9]+)?|[-+]?\.(inf|Inf|INF)|\.(nan|NaN|NAN))\z",
        RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    ///     Tells whether a node is a null scalar: an empty value, <c>~</c>, or <c>null</c> (in any of the three
    ///     spellings of the Core schema) written plain, or any scalar tagged as null.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns><c>true</c> when the node is a null scalar.</returns>
    private static bool IsNull(YamlElement node)
    {
        if (node is not YamlValue scalar)
        {
            return false;
        }

        if (scalar.Scalar.Tag == NullTag)
        {
            return true;
        }

        return scalar.Scalar.Style == ScalarStyle.Plain
               && string.IsNullOrEmpty(scalar.Scalar.Tag)
               && scalar.Scalar.Value is null or "" or "~" or "null" or "Null" or "NULL";
    }

    /// <summary>
    ///     Gets the tag of a node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The tag, or <c>null</c> or empty when the node has none.</returns>
    private static string? TagOf(YamlElement node) =>
        node switch
        {
            YamlValue value => value.Scalar.Tag,
            YamlMapping mapping => mapping.MappingStart.Tag,
            YamlSequence sequence => sequence.SequenceStart.Tag,
            _ => null
        };

    /// <summary>
    ///     Gets the keys and values of a mapping, in document order, with each key as its text.
    /// </summary>
    /// <remarks>
    ///     SharpYaml's annotations allow a mapping to hold a null value, but loading the text never produces one:
    ///     a key with no value has an empty scalar as its value. A mapping that repeats a key throws for every
    ///     keyed lookup, so mappings are read by enumeration only. Every key is a scalar that is neither repeated
    ///     nor the merge key, because <see cref="CheckEvents" /> refuses any other.
    /// </remarks>
    /// <param name="node">The node, which must be a mapping.</param>
    /// <returns>The key text and the value node of each entry.</returns>
    /// <exception cref="YamlException">Thrown when the node is not a mapping.</exception>
    private static IEnumerable<(string Key, YamlElement Value)> EntriesOf(YamlElement node)
    {
        if (node is not YamlMapping mapping)
        {
            throw Expected("MappingStart", node);
        }

        return mapping.Select(entry =>
        {
            // The tag of a key is checked as a value's is; the value is checked when it is read
            CheckTag(entry.Key);
            return (
                entry.Key is YamlValue key ? key.Scalar.Value ?? string.Empty : throw Expected("Scalar", entry.Key),
                entry.Value!);
        });
    }

    /// <summary>
    ///     Gets the entries of a sequence.
    /// </summary>
    /// <param name="node">The node, which must be a sequence.</param>
    /// <returns>The entries.</returns>
    /// <exception cref="YamlException">Thrown when the node is not a sequence.</exception>
    private static YamlSequence SequenceOf(YamlElement node) =>
        node as YamlSequence ?? throw Expected("SequenceStart", node);

    /// <summary>
    ///     Creates the failure for a node of the wrong kind.
    /// </summary>
    /// <param name="expected">The name of the event that was expected.</param>
    /// <param name="node">The node that was found.</param>
    /// <returns>The failure, positioned at the node.</returns>
    private static YamlException Expected(string expected, YamlElement node)
    {
        var found = node switch
        {
            YamlMapping => "MappingStart",
            YamlSequence => "SequenceStart",
            _ => "Scalar"
        };

        return new YamlException(StartOf(node), StartOf(node), $"Expected '{expected}', got '{found}'");
    }

    /// <summary>
    ///     Gets the position where a node starts, as SharpYaml counts it (from zero).
    /// </summary>
    /// <remarks>
    ///     A node that an alias produced keeps the position of the anchor it copies.
    /// </remarks>
    /// <param name="node">The node.</param>
    /// <returns>The start mark; the default mark for a node of an unknown kind.</returns>
    private static Mark StartOf(YamlElement node) =>
        node switch
        {
            YamlValue value => value.Scalar.Start,
            YamlMapping mapping => mapping.MappingStart.Start,
            YamlSequence sequence => sequence.SequenceStart.Start,
            _ => default
        };
}

// ---------------------------------------------------------------------------
// File-local helpers — use file-local YAML types
// ---------------------------------------------------------------------------

/// <summary>
///     File-local static helper that encapsulates YAML deserialization and model validation
///     on behalf of <see cref="ReviewMarkConfiguration" />.  Because both this class and
///     <see cref="ReviewMarkYaml" /> are file-local, C# allows them to appear in the
///     method signatures here.
/// </summary>
file static class ReviewMarkConfigurationHelpers
{
    /// <summary>
    ///     Returns <c>true</c> when <paramref name="type" /> is a recognized evidence-source
    ///     type (<c>none</c>, <c>url</c>, or <c>fileshare</c>, case-insensitive).
    /// </summary>
    /// <param name="type">The type string to test.</param>
    /// <returns><c>true</c> if the type is supported; <c>false</c> otherwise.</returns>
    public static bool IsSupportedEvidenceSourceType(string type) =>
        string.Equals(type, "none", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(type, "url", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(type, "fileshare", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Deserializes a YAML string into the raw <see cref="ReviewMarkYaml" /> model.
    /// </summary>
    /// <param name="yaml">YAML content to parse.</param>
    /// <param name="filePath">
    ///     Optional file path used to produce actionable error messages.  When <c>null</c>,
    ///     YAML errors are thrown as <see cref="ArgumentException" /> (preserving the
    ///     <see cref="ReviewMarkConfiguration.Parse" /> contract).  When non-<c>null</c>,
    ///     they are thrown as <see cref="InvalidOperationException" /> and include the
    ///     file name, line, and column.
    /// </param>
    /// <returns>The deserialized <see cref="ReviewMarkYaml" />.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="filePath" /> is <c>null</c> and the YAML is invalid.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when <paramref name="filePath" /> is set and the YAML is invalid.
    /// </exception>
    public static ReviewMarkYaml DeserializeRaw(string yaml, string? filePath)
    {
        try
        {
            if (filePath != null)
            {
                return ReviewMarkYamlReader.Read(yaml)
                       ?? throw new InvalidOperationException(
                           $"Configuration file '{filePath}' is empty or null.");
            }

            return ReviewMarkYamlReader.Read(yaml)
                   ?? throw new ArgumentException("YAML content is empty or invalid.", nameof(yaml));
        }
        catch (YamlException ex)
        {
            var line = ReviewMarkYamlReader.LineOf(ex);
            var column = ReviewMarkYamlReader.ColumnOf(ex);
            var reason = ReviewMarkYamlReader.Describe(ex);
            if (filePath != null)
            {
                throw new InvalidOperationException(
                    $"Failed to parse '{filePath}' at line {line}, column {column}: {reason}",
                    ex);
            }

            throw new ArgumentException(
                $"Invalid YAML content: {reason} (line {line}, column {column})", nameof(yaml), ex);
        }
    }

    /// <summary>
    ///     Validates a raw <see cref="ReviewMarkYaml" /> model and builds a
    ///     <see cref="ReviewMarkConfiguration" /> from it.
    /// </summary>
    /// <param name="raw">The deserialized raw model to validate.</param>
    /// <param name="expandedLocation">
    ///     A previously expanded evidence-source location to use as is, or <c>null</c> to expand
    ///     the raw location here.
    /// </param>
    /// <returns>A validated <see cref="ReviewMarkConfiguration" />.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when required fields are absent or malformed.
    /// </exception>
    public static ReviewMarkConfiguration BuildConfiguration(ReviewMarkYaml raw, string? expandedLocation = null)
    {
        // Map needs-review patterns (default to empty list if absent), filtering null/whitespace
        var needsReviewPatterns = (IReadOnlyList<string>)(raw.NeedsReview ?? [])
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToList();

        // Map global context patterns (default to empty list if absent), filtering null/whitespace
        var globalContext = (IReadOnlyList<string>)(raw.Context ?? [])
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToList();

        // Map evidence-source (required: evidence-source block, type, and location)
        if (raw.EvidenceSource is not { } es)
        {
            throw new ArgumentException("Configuration is missing required 'evidence-source' block.");
        }

        if (string.IsNullOrWhiteSpace(es.Type))
        {
            throw new ArgumentException("Configuration 'evidence-source' is missing a required 'type' field.");
        }

        if (!IsSupportedEvidenceSourceType(es.Type))
        {
            throw new ArgumentException(
                $"Configuration 'evidence-source' type '{es.Type}' is not supported (must be 'none', 'url', or 'fileshare').");
        }

        if (string.IsNullOrWhiteSpace(es.Location) && !string.Equals(es.Type, "none", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Configuration 'evidence-source' is missing a required 'location' field.");
        }

        // Expand ${VAR} references in the location (non-empty only; ignored for 'none' sources)
        var location = es.Location ?? string.Empty;
        if (location.Length > 0 && !string.Equals(es.Type, "none", StringComparison.OrdinalIgnoreCase))
        {
            location = expandedLocation ?? ExpandEnvironmentVariables(location);
        }

        var evidenceSource = new EvidenceSource(
            Type: es.Type,
            Location: location,
            UsernameEnv: es.Credentials?.UsernameEnv,
            PasswordEnv: es.Credentials?.PasswordEnv);

        // Map review sets, requiring id, title, and paths for each entry
        var reviews = (raw.Reviews ?? [])
            .Select((r, i) =>
            {
                // Each review set must have an id
                if (string.IsNullOrWhiteSpace(r.Id))
                {
                    throw new ArgumentException($"Review set at index {i} is missing a required 'id' field.");
                }

                // Each review set must have a title
                if (string.IsNullOrWhiteSpace(r.Title))
                {
                    throw new ArgumentException($"Review set '{r.Id}' is missing a required 'title' field.");
                }

                // Each review set must have at least one non-empty path pattern
                var paths = r.Paths;
                if (paths is null || !paths.Any(p => !string.IsNullOrWhiteSpace(p)))
                {
                    throw new ArgumentException(
                        $"Review set '{r.Id}' at index {i} is missing required 'paths' entries.");
                }

                // Map per-review-set context patterns (default to empty list if absent), filtering null/whitespace
                var context = (IReadOnlyList<string>)(r.Context ?? [])
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .ToList();

                // Filter null/whitespace entries from the paths list before constructing the ReviewSet
                var filteredPaths = (IReadOnlyList<string>)paths
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .ToList();
                return new ReviewSet(r.Id, r.Title, filteredPaths, context);
            })
            .ToList();

        return new ReviewMarkConfiguration(needsReviewPatterns, evidenceSource, reviews, globalContext);
    }

    /// <summary>
    ///     Validates the evidence-source block and appends any field-level issues to the list.
    /// </summary>
    /// <param name="filePath">Path to the configuration file, used in issue locations.</param>
    /// <param name="evidenceSource">The raw evidence-source YAML node to validate, or <c>null</c> if absent.</param>
    /// <param name="issues">The list to append any detected issues to.</param>
    /// <param name="expandedLocation">
    ///     The successfully expanded location (so callers can reuse one environment snapshot), or
    ///     <c>null</c> when no expansion was performed or it failed.
    /// </param>
    internal static void ValidateEvidenceSource(
        string filePath,
        EvidenceSourceYaml? evidenceSource,
        ICollection<LintIssue> issues,
        out string? expandedLocation)
    {
        expandedLocation = null;

        // Report missing block as a single error and return early
        if (evidenceSource == null)
        {
            issues.Add(new LintIssue(
                filePath,
                LintSeverity.Error,
                "Configuration is missing required 'evidence-source' block."));
            return;
        }

        // Validate the type field
        if (string.IsNullOrWhiteSpace(evidenceSource.Type))
        {
            issues.Add(new LintIssue(
                filePath,
                LintSeverity.Error,
                "'evidence-source' is missing a required 'type' field."));
        }
        else if (!IsSupportedEvidenceSourceType(evidenceSource.Type))
        {
            issues.Add(new LintIssue(
                filePath,
                LintSeverity.Error,
                $"'evidence-source' type '{evidenceSource.Type}' is not supported (must be 'none', 'url', or 'fileshare')."));
        }

        // Validate that a location is present for non-none source types
        if (string.IsNullOrWhiteSpace(evidenceSource.Location) &&
            !string.Equals(evidenceSource.Type, "none", StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new LintIssue(
                filePath,
                LintSeverity.Error,
                "'evidence-source' is missing a required 'location' field."));
        }
        else if (!string.IsNullOrEmpty(evidenceSource.Location) &&
                 !string.Equals(evidenceSource.Type, "none", StringComparison.OrdinalIgnoreCase))
        {
            if (TryExpand(evidenceSource.Location, out var expanded, out var expansionError))
            {
                expandedLocation = expanded;
            }
            else
            {
                // Report expansion failures (variable name only, never the value)
                issues.Add(new LintIssue(
                    filePath,
                    LintSeverity.Error,
                    $"'evidence-source' location: {expansionError}"));
            }
        }
    }

    /// <summary>
    ///     Pattern matching either the <c>$${</c> escape or a <c>${NAME}</c> reference.
    /// </summary>
    private static readonly Regex ExpansionRegex =
        new(@"\$\$\{|\$\{([A-Za-z_][A-Za-z0-9_]*)\}", RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>
    ///     Expands <c>${VAR}</c> references in a location string in a single pass.
    /// </summary>
    /// <param name="location">The raw location.</param>
    /// <param name="expanded">The expanded location when successful.</param>
    /// <param name="error">An error message naming the variable (never its value) on failure.</param>
    /// <returns><c>true</c> when expansion succeeded.</returns>
    internal static bool TryExpand(string location, out string expanded, out string? error)
    {
        var sb = new StringBuilder();
        var pos = 0;
        foreach (Match m in ExpansionRegex.Matches(location))
        {
            // Any '${' in the skipped text is malformed
            var gap = location.Substring(pos, m.Index - pos);
            if (gap.Contains("${", StringComparison.Ordinal))
            {
                expanded = string.Empty;
                error = DescribeMalformed(gap);
                return false;
            }

            sb.Append(gap);
            if (m.Groups[1].Success)
            {
                var name = m.Groups[1].Value;
                var value = Environment.GetEnvironmentVariable(name);
                if (string.IsNullOrWhiteSpace(value))
                {
                    expanded = string.Empty;
                    error = $"environment variable '{name}' is not set, empty, or whitespace-only.";
                    return false;
                }

                sb.Append(value);
            }
            else
            {
                // '$${' escape yields literal '${'
                sb.Append("${");
            }

            pos = m.Index + m.Length;
        }

        var tail = location.Substring(pos);
        if (tail.Contains("${", StringComparison.Ordinal))
        {
            expanded = string.Empty;
            error = DescribeMalformed(tail);
            return false;
        }

        sb.Append(tail);
        expanded = sb.ToString();
        if (string.IsNullOrWhiteSpace(expanded))
        {
            expanded = string.Empty;
            error = "expands to an empty or whitespace-only value.";
            return false;
        }

        error = null;
        return true;
    }

    /// <summary>
    ///     Builds an error message quoting the malformed reference text from the literal configuration.
    /// </summary>
    /// <param name="segment">Literal (unexpanded) text known to contain <c>${</c>.</param>
    /// <returns>The error message; the quoted text is never a substituted value.</returns>
    private static string DescribeMalformed(string segment)
    {
        var start = segment.IndexOf("${", StringComparison.Ordinal);
        var close = segment.IndexOf('}', start);
        var token = close < 0 ? segment[start..] : segment[start..(close + 1)];
        if (token.Length > 40)
        {
            token = token[..40] + "...";
        }

        return $"contains a malformed environment variable reference '{token}'.";
    }

    /// <summary>
    ///     Expands <c>${VAR}</c> references in a location string.
    /// </summary>
    /// <param name="location">The raw location.</param>
    /// <returns>The expanded location.</returns>
    /// <exception cref="ArgumentException">Thrown when a variable is unset/empty or a reference is malformed.</exception>
    internal static string ExpandEnvironmentVariables(string location)
    {
        if (!TryExpand(location, out var expanded, out var error))
        {
            throw new ArgumentException($"Configuration 'evidence-source' location {error}");
        }

        return expanded;
    }

    /// <summary>
    ///     Validates each review-set entry for structural and uniqueness errors,
    ///     appending any issues to the list.
    /// </summary>
    /// <param name="filePath">Path to the configuration file, used in issue locations.</param>
    /// <param name="reviews">The ordered list of raw review-set YAML nodes to validate.</param>
    /// <param name="issues">The list to append any detected issues to.</param>
    /// <remarks>
    ///     Review IDs are treated as case-sensitive identifiers (Ordinal), which is intentional:
    ///     "Core-Logic" and "core-logic" are distinct IDs. Evidence-source type uses OrdinalIgnoreCase
    ///     because types like "fileshare" and "FILESHARE" are semantically identical.
    /// </remarks>
    internal static void ValidateReviews(
        string filePath,
        IReadOnlyList<ReviewSetYaml> reviews,
        ICollection<LintIssue> issues)
    {
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < reviews.Count; i++)
        {
            var r = reviews[i];

            if (string.IsNullOrWhiteSpace(r.Id))
            {
                issues.Add(new LintIssue(
                    filePath,
                    LintSeverity.Error,
                    $"Review set at index {i} is missing a required 'id' field."));
            }
            else if (!seenIds.Add(r.Id))
            {
                issues.Add(new LintIssue(
                    filePath,
                    LintSeverity.Error,
                    $"Review set has duplicate ID '{r.Id}'."));
            }

            if (string.IsNullOrWhiteSpace(r.Title))
            {
                issues.Add(new LintIssue(
                    filePath,
                    LintSeverity.Error,
                    $"Review set '{r.Id ?? $"at index {i}"}' is missing a required 'title' field."));
            }

            if (r.Paths == null || r.Paths.Count == 0 || !r.Paths.Any(p => !string.IsNullOrWhiteSpace(p)))
            {
                issues.Add(new LintIssue(
                    filePath,
                    LintSeverity.Error,
                    $"Review set '{r.Id ?? $"at index {i}"}' is missing required 'paths'."));
            }

            // Warn on individual whitespace-only path entries only when the list is otherwise valid
            // (i.e. has at least one non-whitespace entry) — the all-whitespace case is already
            // reported as an error above, so no additional warning is needed there.
            if (r.Paths != null && r.Paths.Any(p => !string.IsNullOrWhiteSpace(p)))
            {
                foreach (var _ in r.Paths.Where(p => p != null && string.IsNullOrWhiteSpace(p)))
                {
                    issues.Add(new LintIssue(
                        filePath,
                        LintSeverity.Warning,
                        $"Review set '{r.Id ?? $"at index {i}"}' has a whitespace-only 'paths' entry."));
                }
            }

            if (r.Context != null)
            {
                foreach (var _ in r.Context.Where(p => string.IsNullOrWhiteSpace(p)))
                {
                    issues.Add(new LintIssue(
                        filePath,
                        LintSeverity.Warning,
                        $"Review set '{r.Id ?? $"at index {i}"}' has a null or whitespace-only 'context' entry."));
                }
            }
        }
    }

    /// <summary>
    ///     Validates the top-level <c>needs-review</c> and <c>context</c> lists,
    ///     appending a warning for each whitespace-only entry found.
    /// </summary>
    /// <param name="filePath">Path to the configuration file, used in issue locations.</param>
    /// <param name="raw">The raw top-level YAML model to validate.</param>
    /// <param name="issues">The list to append any detected issues to.</param>
    /// <remarks>
    ///     Whitespace-only entries in these lists are silently dropped during
    ///     <see cref="BuildConfiguration" /> to prevent null patterns reaching
    ///     <c>GlobMatcher</c>.  A warning is emitted here so the user knows the entry
    ///     was ineffective and can correct the configuration file.
    /// </remarks>
    internal static void ValidateTopLevel(
        string filePath,
        ReviewMarkYaml raw,
        ICollection<LintIssue> issues)
    {
        // Warn on whitespace-only needs-review entries
        if (raw.NeedsReview != null)
        {
            foreach (var _ in raw.NeedsReview.Where(p => p != null && string.IsNullOrWhiteSpace(p)))
            {
                issues.Add(new LintIssue(filePath, LintSeverity.Warning,
                    "Top-level 'needs-review' has a whitespace-only entry."));
            }
        }

        // Warn on whitespace-only context entries
        if (raw.Context != null)
        {
            foreach (var _ in raw.Context.Where(p => p != null && string.IsNullOrWhiteSpace(p)))
            {
                issues.Add(new LintIssue(filePath, LintSeverity.Warning,
                    "Top-level 'context' has a whitespace-only entry."));
            }
        }
    }
}

// ---------------------------------------------------------------------------
// Public API — internal to the assembly
// ---------------------------------------------------------------------------

/// <summary>
///     Represents the evidence-source configuration from <c>.reviewmark.yaml</c>.
/// </summary>
/// <param name="Type">The source type, e.g. <c>none</c>, <c>url</c>, or <c>fileshare</c>.</param>
/// <param name="Location">
///     The URL or path for the evidence source; required for <c>url</c> and <c>fileshare</c> types,
///     and optional/ignored when <paramref name="Type" /> is <c>none</c>.
/// </param>
/// <param name="UsernameEnv">Optional environment-variable name that holds the username credential.</param>
/// <param name="PasswordEnv">Optional environment-variable name that holds the password credential.</param>
internal sealed record EvidenceSource(
    string Type,
    string Location,
    string? UsernameEnv,
    string? PasswordEnv);

/// <summary>
///     Represents a single review-set definition from <c>.reviewmark.yaml</c>.
/// </summary>
internal sealed class ReviewSet
{
    /// <summary>
    ///     Gets the unique identifier for this review set.
    /// </summary>
    public string Id { get; }

    /// <summary>
    ///     Gets the human-readable title of this review set.
    /// </summary>
    public string Title { get; }

    /// <summary>
    ///     Gets the ordered list of glob patterns (include and exclude) for this review set.
    /// </summary>
    public IReadOnlyList<string> Paths { get; }

    /// <summary>
    ///     Gets the ordered list of glob patterns identifying context files specific to this review
    ///     set.  Context files are reference material a reviewer must read and are excluded from
    ///     fingerprint computation and coverage enforcement.
    /// </summary>
    public IReadOnlyList<string> Context { get; }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ReviewSet" /> class.
    /// </summary>
    /// <param name="id">The unique identifier.</param>
    /// <param name="title">The human-readable title.</param>
    /// <param name="paths">The ordered list of glob patterns.</param>
    /// <param name="context">The ordered list of glob patterns for per-review-set context files.</param>
    internal ReviewSet(string id, string title, IReadOnlyList<string> paths, IReadOnlyList<string> context)
    {
        Id = id;
        Title = title;
        Paths = paths;
        Context = context;
    }

    /// <summary>
    ///     Returns all files matched by this review set's glob patterns within
    ///     <paramref name="directory" />, optionally constrained to a set of allowed paths.
    /// </summary>
    /// <param name="directory">The root directory to search.</param>
    /// <param name="constraint">
    ///     When non-<c>null</c>, only files whose relative paths appear in this set are
    ///     returned. Relative paths must use forward slashes (<c>/</c>), matching the
    ///     normalization performed by <see cref="GlobMatcher" />.
    ///     Pass the resolved needs-review file set to enforce that review-set
    ///     files are a strict subset of files declared as needing review (excluding build
    ///     artifacts and other paths that are excluded from <c>needs-review</c>).
    ///     When <c>null</c>, all glob-matched files are returned without filtering.
    /// </param>
    /// <returns>A sorted list of relative file paths.</returns>
    internal IReadOnlyList<string> GetFiles(string directory, IReadOnlySet<string>? constraint = null)
    {
        var files = GlobMatcher.GetMatchingFiles(directory, Paths);
        if (constraint == null)
        {
            return files;
        }

        return files.Where(f => constraint.Contains(f)).ToList();
    }

    /// <summary>
    ///     Computes a content-based fingerprint for this review set's matched files
    ///     within <paramref name="directory" />.
    /// </summary>
    /// <param name="directory">The root directory to search.</param>
    /// <param name="constraint">
    ///     When non-<c>null</c>, only files whose relative paths appear in this set
    ///     contribute to the fingerprint. Relative paths must use forward slashes (<c>/</c>),
    ///     matching the normalization performed by <see cref="GlobMatcher" />.
    ///     Pass the resolved needs-review file set so that build artifacts excluded from
    ///     <c>needs-review</c> do not affect the fingerprint even when the review-set paths are broad.
    ///     When <c>null</c>, all glob-matched files contribute to the fingerprint.
    /// </param>
    /// <returns>
    ///     A lowercase hex SHA-256 string that is stable across file renames but
    ///     changes when any file's content changes.
    /// </returns>
    /// <remarks>
    ///     Algorithm:
    ///     <list type="number">
    ///         <item>Resolve all files matched by the ordered include/exclude glob patterns.</item>
    ///         <item>Compute a SHA-256 hash of the content of each matched file.</item>
    ///         <item>Sort the resulting SHA-256 hashes lexicographically.</item>
    ///         <item>Concatenate the sorted hashes into a single string.</item>
    ///         <item>Compute a final SHA-256 hash of the concatenated string.</item>
    ///         <item>Return as lowercase hex string.</item>
    ///     </list>
    /// </remarks>
    internal string GetFingerprint(string directory, IReadOnlySet<string>? constraint = null)
    {
        // Resolve all matching files for this review set, constrained to the needs-review
        // set when provided so that build artifacts are not included in the fingerprint.
        var files = GetFiles(directory, constraint);

        // Compute a SHA-256 hash of each file's content and collect as hex strings
        var contentHashes = files
            .Select(relativePath =>
            {
                // Safely combine base directory with relative path to get the full file path
                var fullPath = PathHelpers.SafePathCombine(directory, relativePath);
                using var stream = File.OpenRead(fullPath);
                var hash = SHA256.HashData(stream);
                return Convert.ToHexString(hash).ToLowerInvariant();
            })
            .ToList();

        // Sort the content hashes lexicographically so that file renames don't change the fingerprint
        contentHashes.Sort(StringComparer.Ordinal);

        // Concatenate the sorted hashes and compute a final SHA-256 hash
        var concatenated = string.Concat(contentHashes);
        var finalBytes = Encoding.UTF8.GetBytes(concatenated);
        var finalHash = SHA256.HashData(finalBytes);
        return Convert.ToHexString(finalHash).ToLowerInvariant();
    }
}

/// <summary>
///     Represents the result of publishing a review plan.
/// </summary>
/// <param name="Markdown">The generated Markdown content.</param>
/// <param name="HasIssues">
///     <c>true</c> if any files requiring review are not covered by any review-set;
///     otherwise <c>false</c>.
/// </param>
internal sealed record ReviewPlanResult(string Markdown, bool HasIssues);

/// <summary>
///     Represents the result of publishing a review report.
/// </summary>
/// <param name="Markdown">The generated Markdown content.</param>
/// <param name="HasIssues">
///     <c>true</c> if any reviews are failed, stale, or missing; otherwise <c>false</c>.
/// </param>
internal sealed record ReviewReportResult(string Markdown, bool HasIssues);

/// <summary>
///     Represents the result of elaborating a review set.
/// </summary>
/// <param name="Markdown">The generated Markdown content.</param>
internal sealed record ElaborateResult(string Markdown);

/// <summary>
///     A review set affected by a set of changed files.
/// </summary>
/// <param name="Id">The review-set ID.</param>
/// <param name="Files">The changed files (in ordinal order) that matched the review set.</param>
internal sealed record AffectedReviewSet(string Id, IReadOnlyList<string> Files);

/// <summary>
///     The result of mapping changed files onto review sets.
/// </summary>
/// <param name="ReviewSets">The affected review sets, in definition order.</param>
/// <param name="Unreviewed">Changed files needing review that match no review set (in ordinal order).</param>
internal sealed record AffectedResult(
    IReadOnlyList<AffectedReviewSet> ReviewSets,
    IReadOnlyList<string> Unreviewed);

/// <summary>
///     Severity level of a lint issue.
/// </summary>
internal enum LintSeverity
{
    /// <summary>Informational warning — does not prevent configuration use.</summary>
    Warning,

    /// <summary>Fatal error — prevents configuration use.</summary>
    Error
}

/// <summary>
///     A single lint issue detected when loading or validating a <c>.reviewmark.yaml</c> file.
/// </summary>
/// <param name="Location">
///     The file path (and optionally <c>:line:column</c>) where the issue was detected.
/// </param>
/// <param name="Severity">The severity of the issue.</param>
/// <param name="Description">A human-readable description of the issue.</param>
internal sealed record LintIssue(string Location, LintSeverity Severity, string Description)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{Location}: {Severity.ToString().ToLowerInvariant()}: {Description}";
}

/// <summary>
///     The result of <see cref="ReviewMarkConfiguration.Load" />.
/// </summary>
/// <param name="Configuration">
///     The loaded configuration, or <c>null</c> if any error-level lint issues were detected.
/// </param>
/// <param name="Issues">
///     All lint issues (errors and warnings) detected during loading. May be empty when the
///     file is valid.
/// </param>
internal sealed record ReviewMarkLoadResult(
    ReviewMarkConfiguration? Configuration,
    IReadOnlyList<LintIssue> Issues)
{
    /// <summary>
    ///     Reports all lint issues to the supplied <paramref name="context" />, routing errors
    ///     to <see cref="Context.WriteError" /> and warnings to <see cref="Context.WriteLine" />.
    /// </summary>
    /// <param name="context">The context to report issues to.</param>
    /// <param name="includeWarnings">
    ///     When <see langword="false" />, warnings are suppressed and only errors are reported.
    /// </param>
    /// <param name="alwaysWriteErrors">
    ///     When <see langword="true" />, errors are written to standard error even in silent mode.
    /// </param>
    internal void ReportIssues(Context context, bool includeWarnings = true, bool alwaysWriteErrors = false)
    {
        foreach (var issue in Issues)
        {
            if (issue.Severity == LintSeverity.Error)
            {
                context.WriteError(issue.ToString(), alwaysWriteErrors);
            }
            else if (includeWarnings)
            {
                context.WriteLine(issue.ToString());
            }
        }
    }
}

/// <summary>
///     Represents the parsed contents of a <c>.reviewmark.yaml</c> configuration file.
/// </summary>
internal sealed class ReviewMarkConfiguration
{
    /// <summary>
    ///     Gets the ordered list of glob patterns identifying files that need review.
    /// </summary>
    public IReadOnlyList<string> NeedsReviewPatterns { get; }

    /// <summary>
    ///     Gets the evidence-source configuration.
    /// </summary>
    public EvidenceSource EvidenceSource { get; }

    /// <summary>
    ///     Gets the list of review set definitions.
    /// </summary>
    public IReadOnlyList<ReviewSet> Reviews { get; }

    /// <summary>
    ///     Gets the ordered list of glob patterns identifying global context files that apply to
    ///     every review set.  Context files are reference material a reviewer must read and are
    ///     excluded from fingerprint computation and coverage enforcement.
    /// </summary>
    public IReadOnlyList<string> GlobalContext { get; }

    /// <summary>
    ///     Initializes a new instance of <see cref="ReviewMarkConfiguration" />.
    /// </summary>
    /// <param name="needsReviewPatterns">Glob patterns for files requiring review.</param>
    /// <param name="evidenceSource">Evidence-source configuration.</param>
    /// <param name="reviews">Review set definitions.</param>
    /// <param name="globalContext">Global context file glob patterns.</param>
    internal ReviewMarkConfiguration(
        IReadOnlyList<string> needsReviewPatterns,
        EvidenceSource evidenceSource,
        IReadOnlyList<ReviewSet> reviews,
        IReadOnlyList<string> globalContext)
    {
        NeedsReviewPatterns = needsReviewPatterns;
        EvidenceSource = evidenceSource;
        Reviews = reviews;
        GlobalContext = globalContext;
    }

    /// <summary>
    ///     Loads and lints a <c>.reviewmark.yaml</c> file, returning both the parsed
    ///     configuration and all detected issues in a single pass.
    /// </summary>
    /// <param name="filePath">Absolute or relative path to the configuration file.</param>
    /// <returns>
    ///     A <see cref="ReviewMarkLoadResult" /> containing the configuration (or <c>null</c> if
    ///     any error-level issues were detected) and the complete list of lint issues.
    /// </returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="filePath" /> is null or empty.</exception>
    internal static ReviewMarkLoadResult Load(string filePath)
    {
        // Validate the file path argument
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path must not be null or empty.", nameof(filePath));
        }

        var issues = new List<LintIssue>();

        // Try to read the file; if this fails we cannot continue.
        string yaml;
        try
        {
            yaml = File.ReadAllText(filePath);
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            issues.Add(new LintIssue(filePath, LintSeverity.Error, ex.Message));
            return new ReviewMarkLoadResult(null, issues);
        }

        // Try to parse the raw YAML model; if this fails we cannot do semantic checks.
        // When the inner exception is a YamlException, format the location as "file:line:col"
        // to match the standard linting output convention.
        ReviewMarkYaml raw;
        try
        {
            raw = ReviewMarkConfigurationHelpers.DeserializeRaw(yaml, filePath);
        }
        catch (InvalidOperationException ex) when (ex.InnerException is YamlException yamlEx)
        {
            issues.Add(new LintIssue(
                $"{filePath}:{ReviewMarkYamlReader.LineOf(yamlEx)}:{ReviewMarkYamlReader.ColumnOf(yamlEx)}",
                LintSeverity.Error,
                $"at line {ReviewMarkYamlReader.LineOf(yamlEx)}, column {ReviewMarkYamlReader.ColumnOf(yamlEx)}: " +
                ReviewMarkYamlReader.Describe(yamlEx)));
            return new ReviewMarkLoadResult(null, issues);
        }
        catch (InvalidOperationException ex)
        {
            issues.Add(new LintIssue(filePath, LintSeverity.Error, ex.Message));
            return new ReviewMarkLoadResult(null, issues);
        }

        // Validate the top-level needs-review and context lists, and the evidence-source block and
        // each review set, collecting all field-level errors and warnings.
        ReviewMarkConfigurationHelpers.ValidateTopLevel(filePath, raw, issues);
        ReviewMarkConfigurationHelpers.ValidateEvidenceSource(
            filePath, raw.EvidenceSource, issues, out var expandedLocation);
        ReviewMarkConfigurationHelpers.ValidateReviews(filePath, raw.Reviews ?? [], issues);

        // If any error-level issues were found, return null configuration
        if (issues.Any(i => i.Severity == LintSeverity.Error))
        {
            return new ReviewMarkLoadResult(null, issues);
        }

        // Build configuration from the validated raw model, reusing the single expansion snapshot
        var config = ReviewMarkConfigurationHelpers.BuildConfiguration(raw, expandedLocation);

        // Determine the base directory for resolving relative fileshare locations.
        var baseDirectory = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (baseDirectory == null)
        {
            issues.Add(new LintIssue(
                filePath,
                LintSeverity.Error,
                $"Cannot determine base directory for configuration file '{filePath}'."));
            return new ReviewMarkLoadResult(null, issues);
        }

        // Resolve relative fileshare locations against the config file's directory so that
        // a relative location (e.g., "index.json") works correctly regardless of the process
        // working directory.
        if (string.Equals(config.EvidenceSource.Type, "fileshare", StringComparison.OrdinalIgnoreCase) &&
            !Path.IsPathRooted(config.EvidenceSource.Location))
        {
            var absoluteLocation = Path.GetFullPath(config.EvidenceSource.Location, baseDirectory);
            config = new ReviewMarkConfiguration(
                config.NeedsReviewPatterns,
                config.EvidenceSource with { Location = absoluteLocation },
                config.Reviews,
                config.GlobalContext);
        }

        return new ReviewMarkLoadResult(config, issues);
    }

    /// <summary>
    ///     Parses a YAML string into a <see cref="ReviewMarkConfiguration" />.
    /// </summary>
    /// <param name="yaml">The YAML content to parse.</param>
    /// <returns>A populated <see cref="ReviewMarkConfiguration" /> instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="yaml" /> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Thrown when the YAML is invalid or missing required fields.</exception>
    internal static ReviewMarkConfiguration Parse(string yaml)
    {
        // Validate the yaml input
        ArgumentNullException.ThrowIfNull(yaml);

        // Deserialize without a file path so YAML errors are wrapped as ArgumentException (not
        // InvalidOperationException) which is what callers of Parse (unit tests) expect.
        var raw = ReviewMarkConfigurationHelpers.DeserializeRaw(yaml, filePath: null);

        return ReviewMarkConfigurationHelpers.BuildConfiguration(raw);
    }

    /// <summary>
    ///     Returns all files within <paramref name="directory" /> that match the
    ///     <see cref="NeedsReviewPatterns" /> glob patterns.
    /// </summary>
    /// <param name="directory">The root directory to search.</param>
    /// <returns>A sorted list of relative file paths.</returns>
    internal IReadOnlyList<string> GetNeedsReviewFiles(string directory) =>
        GlobMatcher.GetMatchingFiles(directory, NeedsReviewPatterns);

    /// <summary>
    ///     Generates a Markdown "Review Coverage" section listing all review sets
    ///     and any uncovered files.
    /// </summary>
    /// <param name="directory">The root directory to search for files.</param>
    /// <param name="markdownDepth">
    ///     The heading depth for the section title (1 = <c>#</c>, 2 = <c>##</c>, etc.).
    /// </param>
    /// <returns>
    ///     A <see cref="ReviewPlanResult" /> containing the Markdown text and a flag
    ///     indicating whether any files requiring review are uncovered.
    /// </returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="directory" /> is null, empty, or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="markdownDepth" /> is less than 1 or greater than 5
    ///     (subheadings at depth+1 would exceed the maximum Markdown heading level of 6).
    /// </exception>
    internal ReviewPlanResult PublishReviewPlan(string directory, int markdownDepth = 1)
    {
        // Validate input parameters
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(markdownDepth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(markdownDepth, 5);

        // Compute needs-review files once — reused both as the constraint for review-set
        // file resolution and for the coverage gap analysis below.  When no needs-review
        // patterns are defined, no constraint is applied (null means unconstrained).
        var needsReviewFiles = GetNeedsReviewFiles(directory);
        var needsReviewConstraint = NeedsReviewPatterns.Count > 0
            ? new HashSet<string>(needsReviewFiles, StringComparer.Ordinal)
            : null;

        // Build the section heading at the requested depth
        var sb = new StringBuilder();
        var heading = new string('#', markdownDepth);
        sb.AppendLine($"{heading} Review Coverage");
        sb.AppendLine();

        // Emit the review-set coverage table
        sb.AppendLine("| Review ID | Title | Files | Fingerprint |");
        sb.AppendLine("| :--- | :--- | ---: | :--- |");

        // Collect the set of all files covered by at least one review set
        var coveredFiles = new HashSet<string>(StringComparer.Ordinal);
        foreach (var review in Reviews)
        {
            // Resolve matched files and compute the fingerprint for this review set,
            // constrained to the needs-review set so build artifacts are excluded.
            var files = review.GetFiles(directory, needsReviewConstraint);
            var fingerprint = review.GetFingerprint(directory, needsReviewConstraint);

            // Abbreviate the fingerprint to first 8 characters followed by an ellipsis
            var abbreviatedFingerprint = $"`{fingerprint[..8]}\u2026`";

            // Emit the table row for this review set
            sb.AppendLine($"| {review.Id} | {review.Title} | {files.Count} | {abbreviatedFingerprint} |");

            // Track all files as covered
            foreach (var file in files)
            {
                coveredFiles.Add(file);
            }
        }

        sb.AppendLine();

        // Identify files that require review but are not covered by any review set
        var uncoveredFiles = needsReviewFiles
            .Where(f => !coveredFiles.Contains(f))
            .ToList();

        // Always emit a "Coverage" subsection reporting whether all files are covered
        var subHeading = new string('#', markdownDepth + 1);
        sb.AppendLine($"{subHeading} Coverage");
        sb.AppendLine();

        if (uncoveredFiles.Count == 0)
        {
            // All files requiring review are covered — state it positively
            sb.AppendLine("All files requiring review are covered by a review-set.");
        }
        else
        {
            // List uncovered files as a bullet list
            sb.AppendLine($"\u26a0 {uncoveredFiles.Count} file(s) require review but are not covered by any review-set:");
            foreach (var file in uncoveredFiles)
            {
                sb.AppendLine($"- `{file}`");
            }
        }

        sb.AppendLine();

        return new ReviewPlanResult(sb.ToString(), uncoveredFiles.Count > 0);
    }

    /// <summary>
    ///     Generates a Markdown "Review Status" section reporting the currency of
    ///     review evidence for every review set.
    /// </summary>
    /// <param name="index">The loaded review-evidence index to query.</param>
    /// <param name="directory">The root directory to search for files.</param>
    /// <param name="markdownDepth">
    ///     The heading depth for the section title (1 = <c>#</c>, 2 = <c>##</c>, etc.).
    /// </param>
    /// <returns>
    ///     A <see cref="ReviewReportResult" /> containing the Markdown text and a flag
    ///     indicating whether any reviews are failed, stale, or missing.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="index" /> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="directory" /> is null, empty, or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="markdownDepth" /> is less than 1 or greater than 5
    ///     (subheadings at depth+1 would exceed the maximum Markdown heading level of 6).
    /// </exception>
    internal ReviewReportResult PublishReviewReport(ReviewIndex index, string directory, int markdownDepth = 1)
    {
        // Validate the required index argument
        ArgumentNullException.ThrowIfNull(index);

        // Validate remaining input parameters
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(markdownDepth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(markdownDepth, 5);

        // Compute the needs-review constraint once so that all fingerprints are computed
        // against the same constrained file set, keeping build artifacts out of the hashes.
        var needsReviewConstraint = NeedsReviewPatterns.Count > 0
            ? new HashSet<string>(GetNeedsReviewFiles(directory), StringComparer.Ordinal)
            : null;

        // Build the section heading at the requested depth
        var sb = new StringBuilder();
        var heading = new string('#', markdownDepth);
        sb.AppendLine($"{heading} Review Status");
        sb.AppendLine();

        // Emit the review-status table header (Evidence PDF filenames are listed separately below)
        sb.AppendLine("| Review ID | Status | Date | Result |");
        sb.AppendLine("| :--- | :--- | :--- | :--- |");

        // Track whether any reviews are failed, stale, or missing
        var hasIssues = false;

        // Collect referenced documents (review ID and file) while iterating
        var referencedDocuments = new List<(string Id, string File)>();

        foreach (var review in Reviews)
        {
            // Compute the current content fingerprint, constrained to the needs-review set
            // so that build artifacts excluded from needs-review do not affect the fingerprint.
            var fingerprint = review.GetFingerprint(directory, needsReviewConstraint);

            // Check if there is evidence with a matching fingerprint for this review set
            var currentEvidence = index.GetEvidence(review.Id, fingerprint);
            if (currentEvidence != null &&
                string.Equals(currentEvidence.Result, "pass", StringComparison.OrdinalIgnoreCase))
            {
                // Current: evidence exists with a matching fingerprint and a passing result
                sb.AppendLine(
                    $"| {review.Id} | \u2705 Current | {currentEvidence.Date} | {FormatResult(currentEvidence.Result)} |");
                referencedDocuments.Add((review.Id, currentEvidence.File));
            }
            else if (currentEvidence != null)
            {
                // Failed: evidence exists with a matching fingerprint but the result is not passing
                hasIssues = true;
                sb.AppendLine(
                    $"| {review.Id} | \u274c Failed | {currentEvidence.Date} | {FormatResult(currentEvidence.Result)} |");
                referencedDocuments.Add((review.Id, currentEvidence.File));
            }
            else if (index.HasId(review.Id))
            {
                // Stale: there is evidence for this review ID but none matches the current fingerprint
                hasIssues = true;

                // Pick the most recent evidence entry by sorting on Date descending (ISO 8601 dates sort lexicographically)
                var mostRecent = index.GetAllForId(review.Id)
                    .OrderByDescending(e => e.Date, StringComparer.Ordinal)
                    .First();

                sb.AppendLine(
                    $"| {review.Id} | \u26a0 Stale | {mostRecent.Date} | {FormatResult(mostRecent.Result)} |");
                referencedDocuments.Add((review.Id, mostRecent.File));
            }
            else
            {
                // Missing: no evidence at all for this review ID
                hasIssues = true;
                sb.AppendLine($"| {review.Id} | \u274c Missing | | |");
            }
        }

        sb.AppendLine();

        // Emit the referenced-documents subsection when any evidence was found
        if (referencedDocuments.Count > 0)
        {
            var subHeading = new string('#', markdownDepth + 1);
            sb.AppendLine($"{subHeading} Referenced Documents");
            sb.AppendLine();
            foreach (var (id, file) in referencedDocuments)
            {
                sb.AppendLine($"- {id}: {file}");
            }

            sb.AppendLine();
        }

        return new ReviewReportResult(sb.ToString(), hasIssues);
    }

    /// <summary>
    ///     Maps changed file paths onto the review sets they affect, without touching the file system.
    /// </summary>
    /// <param name="changedPaths">Normalized relative paths (forward slashes); deleted files are allowed.</param>
    /// <returns>
    ///     An <see cref="AffectedResult" /> with the affected review sets in definition order and the
    ///     changed files that need review but belong to no review set.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="changedPaths" /> is <c>null</c>.</exception>
    /// <remarks>
    ///     A file needs review when it matches <see cref="NeedsReviewPatterns" /> (or when that list is
    ///     empty). Files that do not need review are ignored. Only <c>paths</c> patterns make a review
    ///     set affected; <c>context</c> patterns do not, because context files are not fingerprinted.
    ///     Paths outside the base directory (rooted, drive-letter or containing a <c>..</c> segment) are never matched, so they
    ///     are neither affected nor unreviewed.
    /// </remarks>
    internal AffectedResult GetAffectedReviewSets(IEnumerable<string> changedPaths)
    {
        ArgumentNullException.ThrowIfNull(changedPaths);

        // Keep only files that need review, de-duplicated and sorted
        var files = changedPaths
            .Distinct(StringComparer.Ordinal)
            .Where(f => GlobMatcher.IsMatch(f, NeedsReviewPatterns.Count == 0 ? ["**"] : NeedsReviewPatterns))
            .Order(StringComparer.Ordinal)
            .ToList();

        // Match files to review sets in definition order
        var affected = new List<AffectedReviewSet>();
        var reviewed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var review in Reviews)
        {
            var matches = files.Where(f => GlobMatcher.IsMatch(f, review.Paths)).ToList();
            if (matches.Count > 0)
            {
                affected.Add(new AffectedReviewSet(review.Id, matches));
                reviewed.UnionWith(matches);
            }
        }

        var unreviewed = files.Where(f => !reviewed.Contains(f)).ToList();
        return new AffectedResult(affected, unreviewed);
    }

    /// <summary>
    ///     Generates a Markdown elaboration of a specific review set, showing its ID,
    ///     fingerprint, and the full list of files to review.
    /// </summary>
    /// <param name="reviewSetId">The ID of the review set to elaborate.</param>
    /// <param name="directory">The root directory to search for files.</param>
    /// <param name="markdownDepth">
    ///     The heading depth for the section title (1 = <c>#</c>, 2 = <c>##</c>, etc.).
    /// </param>
    /// <returns>
    ///     An <see cref="ElaborateResult" /> containing the Markdown text.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="reviewSetId" /> is <c>null</c>
    ///     or when <paramref name="directory" /> is <c>null</c>.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="reviewSetId" /> is empty or whitespace,
    ///     when <paramref name="directory" /> is empty or whitespace,
    ///     or when no review set with the specified ID exists.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="markdownDepth" /> is less than 1 or greater than 5
    ///     (subheadings at depth+1 would exceed the maximum Markdown heading level of 6).
    /// </exception>
    internal ElaborateResult ElaborateReviewSet(string reviewSetId, string directory, int markdownDepth = 1)
    {
        // Validate input parameters
        ArgumentException.ThrowIfNullOrWhiteSpace(reviewSetId);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(markdownDepth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(markdownDepth, 5);

        // Find the review set with the specified ID (case-sensitive match)
        var review = Reviews.FirstOrDefault(r =>
            string.Equals(r.Id, reviewSetId, StringComparison.Ordinal));
        if (review == null)
        {
            throw new ArgumentException($"No review set found with ID '{reviewSetId}'.");
        }

        // Compute the needs-review constraint so that build artifacts excluded from
        // needs-review are also excluded from the elaborated file list and fingerprint.
        var needsReviewConstraint = NeedsReviewPatterns.Count > 0
            ? new HashSet<string>(GetNeedsReviewFiles(directory), StringComparer.Ordinal)
            : null;

        // Build the section heading at the requested depth
        var sb = new StringBuilder();
        var heading = new string('#', markdownDepth);
        sb.AppendLine($"{heading} {review.Id}");
        sb.AppendLine();

        // Emit the review metadata table, constrained to the needs-review set
        var fingerprint = review.GetFingerprint(directory, needsReviewConstraint);
        sb.AppendLine("| Field | Value |");
        sb.AppendLine("| :--- | :--- |");
        sb.AppendLine($"| ID | {review.Id} |");
        sb.AppendLine($"| Title | {review.Title} |");
        sb.AppendLine($"| Fingerprint | `{fingerprint}` |");
        sb.AppendLine();

        // Resolve the files-under-review first so we can suppress them from context
        var files = review.GetFiles(directory, needsReviewConstraint);
        var filesUnderReview = new HashSet<string>(files, StringComparer.Ordinal);

        // Resolve context as a single ordered pattern list: global patterns first, then
        // per-review-set patterns. This allows per-review-set exclusions (! prefix) to
        // suppress files added by the global context.
        var combinedContextPatterns = GlobalContext.Concat(review.Context).ToList();
        var allContext = GlobMatcher.GetMatchingFiles(directory, combinedContextPatterns)
            .Where(f => !filesUnderReview.Contains(f))
            .ToList();

        // Emit the context subsection only when at least one context file resolves
        var subHeading = new string('#', markdownDepth + 1);
        if (allContext.Count > 0)
        {
            sb.AppendLine($"{subHeading} Context");
            sb.AppendLine();
            foreach (var entry in allContext)
            {
                sb.AppendLine($"- `{entry}`");
            }

            sb.AppendLine();
        }

        // Emit the files subsection
        sb.AppendLine($"{subHeading} Files");
        sb.AppendLine();
        foreach (var file in files)
        {
            sb.AppendLine($"- `{file}`");
        }

        sb.AppendLine();

        return new ElaborateResult(sb.ToString());
    }

    /// <summary>
    ///     Formats a result string by capitalizing its first letter.
    /// </summary>
    /// <param name="result">The raw result string (e.g. <c>"pass"</c>).</param>
    /// <returns>
    ///     The result with its first character upper-cased (e.g. <c>"Pass"</c>),
    ///     or an empty string if <paramref name="result" /> is empty.
    /// </returns>
    private static string FormatResult(string result)
    {
        // Return empty string unchanged to avoid index-out-of-range on empty input
        if (result.Length == 0)
        {
            return result;
        }

        // Capitalize just the first character and append the remainder unchanged
        return char.ToUpperInvariant(result[0]) + result[1..];
    }
}
