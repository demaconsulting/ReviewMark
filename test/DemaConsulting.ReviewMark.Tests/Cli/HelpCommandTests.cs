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

using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Testing;
using DemaConsulting.ReviewMark.Cli;

namespace DemaConsulting.ReviewMark.Tests.Cli;

/// <summary>
///     Unit tests for the HelpCommand class.
/// </summary>
public class HelpCommandTests
{
    /// <summary>
    ///     The widest line a printed help card may have.
    /// </summary>
    private const int MaxLineWidth = 120;

    /// <summary>
    ///     The terminal width at which the prose of every printed card must fit.
    /// </summary>
    private const int TerminalWidth = 80;

    /// <summary>
    ///     The version the width test prints for the <c>{{version}}</c> token: a long prerelease version
    ///     with a commit hash, fixed so that the measured width does not depend on how the build stamps the
    ///     tool (a local build prints <c>0.0.0+hash</c>, a CI build <c>0.0.0-run.N+hash</c>).
    /// </summary>
    private const string RepresentativeVersion = "10.0.0-preview.123+0123456789abcdef0123456789abcdef01234567";

    /// <summary>
    ///     Test that the help verb alone prints the topic index and exits with code 0.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero()
    {
        // Arrange: a help command that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act: run the help verb
        var answered = command.TryRun(["help"], out var exitCode);

        // Assert: the command answered, succeeded, showed how to ask for a topic, and the rows of the topic
        // table are exactly the root topics in order, each with a summary (a topic mentioned only in the
        // preamble does not count)
        Assert.True(answered);
        Assert.Equal(0, exitCode);
        Assert.Contains($"{HelpCommand.ToolName} help <topic>", output.ToString());
        var rows = ParseTopicRows(output.ToString());
        Assert.Equal(HelpCommand.RootCardIds, rows.Select(row => row.Topic));
        Assert.All(rows, row => Assert.False(string.IsNullOrWhiteSpace(row.Summary), $"Topic '{row.Topic}' has no summary."));
    }

    /// <summary>
    ///     Parses the rows of the topic table that follows the "Help topics" heading of the help index.
    ///     A row is an unindented topic id followed by at least two spaces and its summary; indented lines
    ///     continue the summary of the previous row, and the table ends at the first blank line.
    /// </summary>
    /// <param name="output">The text written by the bare help verb.</param>
    /// <returns>The topic id and the whitespace-normalized summary of each row, in listed order.</returns>
    internal static IReadOnlyList<(string Topic, string Summary)> ParseTopicRows(string output)
    {
        var rows = new List<(string Topic, string Summary)>();
        var inTable = false;
        foreach (var line in output.Split('\n').Select(l => l.TrimEnd('\r')))
        {
            if (!inTable)
            {
                inTable = line.StartsWith("Help topics", StringComparison.Ordinal);
                continue;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                break;
            }

            if (char.IsWhiteSpace(line[0]) && rows.Count > 0)
            {
                rows[^1] = (rows[^1].Topic, $"{rows[^1].Summary} {line.Trim()}");
                continue;
            }

            var match = System.Text.RegularExpressions.Regex.Match(line, @"^(\S+)\s{2,}(\S.*)$");
            Assert.True(match.Success, $"Unexpected line in the help topic table: '{line}'");
            rows.Add((match.Groups[1].Value, match.Groups[2].Value.Trim()));
        }

        return rows;
    }

    /// <summary>
    ///     Test that the shipped catalog passes validation with warnings treated as errors; the
    ///     validation covers the expected topics, the purpose tags, and the command examples.
    /// </summary>
    [Fact]
    public void HelpCommand_CreateOptions_ShippedCatalog_PassesValidation()
    {
        // Arrange: validate exactly the composition the tool ships, with warnings as errors
        var configuration = HelpCommand.CreateOptions().GetCatalogConfiguration();
        var options = new HelpValidationOptions { WarningsAreErrors = true };

        // Act: validate the catalog; the validator throws an exception that lists every defect
        var exception = Record.Exception(() => HelpCardValidator.AssertValid(configuration, options));

        // Assert: no defect was found
        Assert.Null(exception);
    }

    /// <summary>
    ///     Test that every card printed as text at a terminal width of 80 columns keeps its prose, outside
    ///     fenced blocks, within 80 columns, so that links and tokens re-wrap instead of running past the edge.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_EveryCardAtWidth80_ProseFitsWidth()
    {
        // Arrange: the cards the tool ships
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());

        // Act: print every card as text at width 80 with a fixed version, and collect its prose lines that
        // are wider than 80 columns; fence lines and the lines between them are not prose
        var results = catalog.Cards.Select(card =>
        {
            var (answered, exitCode, text) = RunHelpWithRepresentativeVersion(["help", card.Id, "--width", "80"]);
            var wideLines = new List<string>();
            string? fence = null;
            foreach (var line in text.Split('\n').Select(line => line.TrimEnd('\r')))
            {
                var trimmed = line.TrimStart();
                if (fence != null)
                {
                    if (trimmed.StartsWith(fence, StringComparison.Ordinal) && trimmed.Trim().All(c => c == fence[0]))
                    {
                        fence = null;
                    }

                    continue;
                }

                if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
                {
                    fence = new string(trimmed[0], trimmed.TakeWhile(c => c == trimmed[0]).Count());
                    continue;
                }

                if (line.Length > TerminalWidth)
                {
                    wideLines.Add(line);
                }
            }

            return (card.Id, Answered: answered, ExitCode: exitCode, WideLines: wideLines);
        }).ToList();

        // Assert: every card was answered with exit code 0, and no prose line is wider than 80 columns
        Assert.NotEmpty(results);
        Assert.All(results, result =>
        {
            Assert.True(result.Answered, $"Card '{result.Id}' was not answered.");
            Assert.Equal(0, result.ExitCode);
            Assert.True(
                result.WideLines.Count == 0,
                $"Card '{result.Id}' has prose lines wider than {TerminalWidth} columns:\n{string.Join('\n', result.WideLines)}");
        });
    }

    /// <summary>
    ///     Runs the help command with the shipped options but the fixed <see cref="RepresentativeVersion"/>.
    /// </summary>
    /// <param name="args">The command-line arguments, starting with <c>help</c>.</param>
    /// <returns>Whether the command answered, its exit code, and its standard output.</returns>
    private static (bool Answered, int ExitCode, string Output) RunHelpWithRepresentativeVersion(string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var shipped = HelpCommand.CreateOptions(output, error);
        var cli = HelpCli.Create(new HelpCliOptions
        {
            ToolName = shipped.ToolName,
            Version = RepresentativeVersion,
            ConfigureCatalog = shipped.ConfigureCatalog,
            CommandTemplate = shipped.CommandTemplate,
            DefaultWidth = shipped.DefaultWidth,
            Output = output,
            Error = error
        });
        var answered = cli.TryRun(args, out var exitCode);
        return (answered, exitCode, output.ToString());
    }

    /// <summary>
    ///     Test that every card prints in lines no wider than the maximum line width.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_EveryCard_FitsMaximumLineWidth()
    {
        // Arrange: the cards the tool ships
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());

        // Act: print every card with the shipped options but a fixed version, with its links and tokens
        // expanded, and measure its widest line
        var widths = catalog.Cards.Select(card =>
        {
            var (answered, exitCode, text) = RunHelpWithRepresentativeVersion(["help", card.Id]);
            return (card.Id, Answered: answered, ExitCode: exitCode, Width: text.Split('\n').Max(line => line.TrimEnd('\r').Length));
        }).ToList();

        // Assert: every card was answered with exit code 0, and none has a line wider than the maximum
        Assert.NotEmpty(widths);
        Assert.All(widths, width =>
        {
            Assert.True(width.Answered, $"Card '{width.Id}' was not answered.");
            Assert.Equal(0, width.ExitCode);
            Assert.True(
                width.Width <= MaxLineWidth,
                $"Card '{width.Id}' has a line of {width.Width} characters; the maximum is {MaxLineWidth}.");
        });
    }
}
