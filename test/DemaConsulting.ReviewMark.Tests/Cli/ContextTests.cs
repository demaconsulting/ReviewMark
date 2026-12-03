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

namespace DemaConsulting.ReviewMark.Tests.Cli;

/// <summary>
///     Unit tests for the Context class.
/// </summary>
[Collection("ConsoleTests")]
public class ContextTests
{
    /// <summary>
    ///     Test creating a context with no arguments.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_ReturnsDefaultContext()
    {
        // Act
        using var context = Context.Create([]);

        // Assert — default context has all flags false and exit code is zero
        Assert.False(context.Version);
        Assert.False(context.Help);
        Assert.False(context.Silent);
        Assert.False(context.Validate);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the version flag.
    /// </summary>
    [Fact]
    public void Context_Create_VersionFlag_SetsVersionTrue()
    {
        // Act
        using var context = Context.Create(["--version"]);

        // Assert — Version is true, Help remains false, and exit code is zero
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short version flag.
    /// </summary>
    [Fact]
    public void Context_Create_ShortVersionFlag_SetsVersionTrue()
    {
        // Act
        using var context = Context.Create(["-v"]);

        // Assert — short flag also sets Version to true, Help remains false, and exit code is zero
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the help flag.
    /// </summary>
    [Fact]
    public void Context_Create_HelpFlag_SetsHelpTrue()
    {
        // Act
        using var context = Context.Create(["--help"]);

        // Assert — Help is true, Version remains false, and exit code is zero
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short help flag -h.
    /// </summary>
    [Fact]
    public void Context_Create_ShortHelpFlag_H_SetsHelpTrue()
    {
        // Act
        using var context = Context.Create(["-h"]);

        // Assert — -h flag sets Help to true, Version remains false, and exit code is zero
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short help flag -?.
    /// </summary>
    [Fact]
    public void Context_Create_ShortHelpFlag_Question_SetsHelpTrue()
    {
        // Act
        using var context = Context.Create(["-?"]);

        // Assert — -? flag sets Help to true, Version remains false, and exit code is zero
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the silent flag.
    /// </summary>
    [Fact]
    public void Context_Create_SilentFlag_SetsSilentTrue()
    {
        // Act
        using var context = Context.Create(["--silent"]);

        // Assert — Silent is true and exit code is zero
        Assert.True(context.Silent);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the validate flag.
    /// </summary>
    [Fact]
    public void Context_Create_ValidateFlag_SetsValidateTrue()
    {
        // Act
        using var context = Context.Create(["--validate"]);

        // Assert — Validate is true and exit code is zero
        Assert.True(context.Validate);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the results flag.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_SetsResultsFile()
    {
        // Act
        using var context = Context.Create(["--results", "test.trx"]);

        // Assert — ResultsFile is set to the provided path and exit code is zero
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the log flag.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_OpensLogFile()
    {
        // Arrange
        var logFile = Path.GetTempFileName();
        try
        {
            // Act
            using (var context = Context.Create(["--log", logFile]))
            {
                context.WriteLine("Test message");
                Assert.Equal(0, context.ExitCode);
            }

            // Assert — log file exists and contains the written message
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Test message", logContent);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test creating a context with an unknown argument throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgument_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--unknown"]));
        Assert.Contains("Unknown argument", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --log flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log"]));
        Assert.Contains("--log", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --results flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--results"]));
        Assert.Contains("--results", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the --result alias sets the results file.
    /// </summary>
    [Fact]
    public void Context_Create_ResultAlias_SetsResultsFile()
    {
        // Act
        using var context = Context.Create(["--result", "test.trx"]);

        // Assert — ResultsFile is set to the provided path and exit code is zero
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --result alias but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultAlias_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--result"]));
        Assert.Contains("--result", exception.Message);
    }

    /// <summary>
    ///     Test WriteLine writes to console output when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_NotSilent_WritesToConsole()
    {
        // Arrange
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create([]);

            // Act
            context.WriteLine("Test message");

            // Assert — the message appears in console output when not silent
            var output = outWriter.ToString();
            Assert.Contains("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteLine does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_Silent_DoesNotWriteToConsole()
    {
        // Arrange
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--silent"]);

            // Act
            context.WriteLine("Test message");

            // Assert — the message is suppressed from console output when silent
            var output = outWriter.ToString();
            Assert.DoesNotContain("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteError does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_Silent_DoesNotWriteToConsole()
    {
        // Arrange
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create(["--silent"]);

            // Act
            context.WriteError("Test error message");

            // Assert — error output should be suppressed in silent mode
            var output = errWriter.ToString();
            Assert.DoesNotContain("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError sets exit code to 1.
    /// </summary>
    [Fact]
    public void Context_WriteError_SetsErrorExitCode()
    {
        // Arrange
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act
            context.WriteError("Test error message");

            // Assert — exit code is set to 1 after writing an error
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to console when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_NotSilent_WritesToConsole()
    {
        // Arrange
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act
            context.WriteError("Test error message");

            // Assert — the error message appears in stderr when not silent
            var output = errWriter.ToString();
            Assert.Contains("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to log file when logging is enabled.
    /// </summary>
    [Fact]
    public void Context_WriteError_WritesToLogFile()
    {
        // Arrange
        var logFile = Path.GetTempFileName();
        try
        {
            // Act - use silent to avoid console output; verify the error still goes to the log
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                context.WriteError("Test error in log");
                Assert.Equal(1, context.ExitCode);
            }

            // Assert — log file should contain the error message
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Test error in log", logContent);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that --definition sets DefinitionFile to the provided path.
    /// </summary>
    [Fact]
    public void Context_Create_DefinitionFlag_SetsDefinitionFile()
    {
        // Act - create context specifying a definition YAML file
        using var context = Context.Create(["--definition", "spec.yaml"]);

        // Assert — DefinitionFile is set to the provided path and exit code is 0
        Assert.Equal("spec.yaml", context.DefinitionFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that --definition without a value throws ArgumentException containing "--definition".
    /// </summary>
    [Fact]
    public void Context_Create_DefinitionFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert - --definition with no following value should throw and include the flag name in the message
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--definition"]));
        Assert.Contains("--definition", exception.Message);
    }

    /// <summary>
    ///     Test that --plan sets PlanFile to the provided path.
    /// </summary>
    [Fact]
    public void Context_Create_PlanFlag_SetsPlanFile()
    {
        // Act - create context specifying a plan output file
        using var context = Context.Create(["--plan", "plan.yaml"]);

        // Assert — PlanFile is set to the provided path and exit code is 0
        Assert.Equal("plan.yaml", context.PlanFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that --plan-depth sets PlanDepth to the provided integer value.
    /// </summary>
    [Fact]
    public void Context_Create_PlanDepthFlag_SetsPlanDepth()
    {
        // Act - create context specifying a heading depth of 3
        using var context = Context.Create(["--plan-depth", "3"]);

        // Assert — PlanDepth is set to the parsed integer value and exit code is 0
        Assert.Equal(3, context.PlanDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that --plan-depth with a non-numeric value throws ArgumentException because
    ///     the flag requires a positive integer argument.
    /// </summary>
    [Fact]
    public void Context_Create_PlanDepthFlag_WithInvalidValue_ThrowsArgumentException()
    {
        // Act & Assert - --plan-depth with a non-numeric value should throw
        Assert.Throws<ArgumentException>(() => Context.Create(["--plan-depth", "not-a-number"]));
    }

    /// <summary>
    ///     Test that --plan-depth with zero throws ArgumentException because the flag requires
    ///     a positive integer argument (value must be >= 1).
    /// </summary>
    [Fact]
    public void Context_Create_PlanDepthFlag_WithZeroValue_ThrowsArgumentException()
    {
        // Act & Assert - --plan-depth requires a positive integer; zero is not valid
        Assert.Throws<ArgumentException>(() => Context.Create(["--plan-depth", "0"]));
    }

    /// <summary>
    ///     Test that --report sets ReportFile to the provided path.
    /// </summary>
    [Fact]
    public void Context_Create_ReportFlag_SetsReportFile()
    {
        // Act - create context specifying a report output file
        using var context = Context.Create(["--report", "report.md"]);

        // Assert — ReportFile is set to the provided path and exit code is 0
        Assert.Equal("report.md", context.ReportFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that --report-depth sets ReportDepth to the provided integer value.
    /// </summary>
    [Fact]
    public void Context_Create_ReportDepthFlag_SetsReportDepth()
    {
        // Act - create context specifying a heading depth of 2
        using var context = Context.Create(["--report-depth", "2"]);

        // Assert — ReportDepth is set to the parsed integer value and exit code is 0
        Assert.Equal(2, context.ReportDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that --report-depth with a non-numeric value throws an ArgumentException.
    /// </summary>
    [Fact]
    public void Context_Create_ReportDepthFlag_NonNumeric_ThrowsArgumentException()
    {
        // Act & Assert - creating a context with a non-numeric report depth should fail validation
        Assert.Throws<ArgumentException>(() => Context.Create(["--report-depth", "abc"]));
    }

    /// <summary>
    ///     Test that --report-depth with a value of 0 throws an ArgumentException.
    /// </summary>
    [Fact]
    public void Context_Create_ReportDepthFlag_Zero_ThrowsArgumentException()
    {
        // Act & Assert - creating a context with a report depth of 0 should fail validation
        Assert.Throws<ArgumentException>(() => Context.Create(["--report-depth", "0"]));
    }

    /// <summary>
    ///     Test that --report-depth with a missing value throws an ArgumentException.
    /// </summary>
    [Fact]
    public void Context_Create_ReportDepthFlag_MissingValue_ThrowsArgumentException()
    {
        // Act & Assert - creating a context with --report-depth but no value should fail validation
        Assert.Throws<ArgumentException>(() => Context.Create(["--report-depth"]));
    }

    /// <summary>
    ///     Test that --index adds the provided glob path to IndexPaths.
    /// </summary>
    [Fact]
    public void Context_Create_IndexFlag_AddsIndexPath()
    {
        // Act - create context specifying one glob pattern for PDF evidence files
        using var context = Context.Create(["--index", "*.pdf"]);

        // Assert — IndexPaths contains the provided glob pattern and exit code is 0
        Assert.Single(context.IndexPaths);
        Assert.Equal("*.pdf", context.IndexPaths[0]);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that multiple --index flags accumulate all provided paths in IndexPaths.
    /// </summary>
    [Fact]
    public void Context_Create_IndexFlag_MultipleTimes_AddsAllPaths()
    {
        // Act - create context with two different --index glob patterns
        using var context = Context.Create(["--index", "*.pdf", "--index", "docs/**/*.md"]);

        // Assert — IndexPaths contains both patterns and exit code is 0
        Assert.Equal(2, context.IndexPaths.Count());
        Assert.Contains("*.pdf", context.IndexPaths);
        Assert.Contains("docs/**/*.md", context.IndexPaths);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that the default IndexPaths collection is empty when no --index flags are provided.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_IndexPathsEmpty()
    {
        // Act - create context with no arguments
        using var context = Context.Create([]);

        // Assert — IndexPaths is empty when no --index flags are provided
        Assert.Empty(context.IndexPaths);
    }

    /// <summary>
    ///     Test that the default PlanDepth is 1 when no --plan-depth flag is provided.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_PlanDepthDefaultsToOne()
    {
        // Act - create context with no arguments
        using var context = Context.Create([]);

        // Assert — PlanDepth defaults to 1
        Assert.Equal(1, context.PlanDepth);
    }

    /// <summary>
    ///     Test that the default ReportDepth is 1 when no --report-depth flag is provided.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_ReportDepthDefaultsToOne()
    {
        // Act - create context with no arguments
        using var context = Context.Create([]);

        // Assert — ReportDepth defaults to 1
        Assert.Equal(1, context.ReportDepth);
    }

    /// <summary>
    ///     Test that --enforce sets Enforce to true.
    /// </summary>
    [Fact]
    public void Context_Create_EnforceFlag_SetsEnforceTrue()
    {
        // Act - create context with the --enforce flag
        using var context = Context.Create(["--enforce"]);

        // Assert — Enforce is set to true and exit code is 0
        Assert.True(context.Enforce);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that the default Enforce is false when no --enforce flag is provided.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_EnforceFalse()
    {
        // Act - create context with no arguments
        using var context = Context.Create([]);

        // Assert — Enforce defaults to false
        Assert.False(context.Enforce);
    }

    /// <summary>
    ///     Test that --plan-depth with a value greater than 5 throws ArgumentException.
    /// </summary>
    [Fact]
    public void Context_Create_PlanDepthFlag_WithValueGreaterThanFive_ThrowsArgumentException()
    {
        // Act & Assert - --plan-depth cannot exceed 5 (max heading depth supported)
        Assert.Throws<ArgumentException>(() => Context.Create(["--plan-depth", "6"]));
    }

    /// <summary>
    ///     Test that --report-depth with a value greater than 5 throws ArgumentException.
    /// </summary>
    [Fact]
    public void Context_Create_ReportDepthFlag_WithValueGreaterThanFive_ThrowsArgumentException()
    {
        // Act & Assert - --report-depth cannot exceed 5 (max heading depth supported)
        Assert.Throws<ArgumentException>(() => Context.Create(["--report-depth", "6"]));
    }

    /// <summary>
    ///     Test that --dir sets WorkingDirectory to the provided path.
    /// </summary>
    [Fact]
    public void Context_Create_DirFlag_SetsWorkingDirectory()
    {
        // Act - create context specifying a working directory
        using var context = Context.Create(["--dir", "/evidence"]);

        // Assert — WorkingDirectory is set to the provided path and exit code is 0
        Assert.Equal("/evidence", context.WorkingDirectory);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that WorkingDirectory is null when no --dir flag is provided.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_WorkingDirectoryIsNull()
    {
        // Act - create context with no arguments
        using var context = Context.Create([]);

        // Assert — WorkingDirectory is null when --dir is not specified
        Assert.Null(context.WorkingDirectory);
    }

    /// <summary>
    ///     Test that --dir with a missing value throws ArgumentException.
    /// </summary>
    [Fact]
    public void Context_Create_DirFlag_MissingValue_ThrowsArgumentException()
    {
        // Act & Assert - --dir without a path value should throw
        Assert.Throws<ArgumentException>(() => Context.Create(["--dir"]));
    }

    /// <summary>
    ///     Test that --elaborate flag sets ElaborateId to the provided review-set ID.
    /// </summary>
    [Fact]
    public void Context_Create_ElaborateFlag_SetsElaborateId()
    {
        // Act
        using var context = Context.Create(["--elaborate", "Core-Logic"]);

        // Assert — ElaborateId is set to the provided review-set ID
        Assert.Equal("Core-Logic", context.ElaborateId);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that ElaborateId is null when --elaborate is not specified.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_ElaborateIdIsNull()
    {
        // Act
        using var context = Context.Create([]);

        // Assert — ElaborateId is null when --elaborate is not specified
        Assert.Null(context.ElaborateId);
    }

    /// <summary>
    ///     Test that --elaborate without a value throws ArgumentException.
    /// </summary>
    [Fact]
    public void Context_Create_ElaborateFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert - --elaborate without an ID argument should throw
        Assert.Throws<ArgumentException>(() => Context.Create(["--elaborate"]));
    }

    /// <summary>
    ///     Test that --affected sets AffectedFile to the supplied path.
    /// </summary>
    [Fact]
    public void Context_Create_AffectedFlag_SetsAffectedFile()
    {
        // Arrange
        string[] args = ["--affected", "changed.txt"];

        // Act
        using var context = Context.Create(args);

        // Assert
        Assert.Equal("changed.txt", context.AffectedFile);
    }

    /// <summary>
    ///     Test that --affected rejects empty, whitespace-only and option-like values.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("--lint")]
    [InlineData("--plan")]
    [InlineData("--")]
    public void Context_Create_AffectedFlag_InvalidValue_ThrowsArgumentException(string value)
    {
        // Arrange
        string[] args = ["--affected", value];

        // Act
        var ex = Assert.Throws<ArgumentException>(() => Context.Create(args));

        // Assert
        Assert.Contains("--affected requires", ex.Message);
    }

    /// <summary>
    ///     Test that --affected accepts single-dash values (file names, or '-' for stdin).
    /// </summary>
    [Theory]
    [InlineData("-x")]
    [InlineData("-")]
    public void Context_Create_AffectedFlag_SingleDashPrefixedValue_Accepted(string value)
    {
        // Arrange
        string[] args = ["--affected", value];

        // Act
        using var context = Context.Create(args);

        // Assert
        Assert.Equal(value, context.AffectedFile);
    }

    /// <summary>
    ///     Test that WriteError with alwaysWriteToConsole writes to stderr in silent mode and sets the exit code.
    /// </summary>
    [Fact]
    public void Context_WriteError_AlwaysWriteToConsole_Silent_WritesStderrAndSetsExitCode()
    {
        // Arrange
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create(["--silent"]);

            // Act
            context.WriteError("Forced error message", alwaysWriteToConsole: true);

            // Assert
            Assert.Contains("Forced error message", errWriter.ToString());
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that --affected accepts - (standard input).
    /// </summary>
    [Fact]
    public void Context_Create_AffectedFlag_Dash_SetsAffectedFileToDash()
    {
        // Arrange
        string[] args = ["--affected", "-"];

        // Act
        using var context = Context.Create(args);

        // Assert
        Assert.Equal("-", context.AffectedFile);
    }

    /// <summary>
    ///     Test that AffectedFile is null when --affected is not specified.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_AffectedFileIsNull()
    {
        // Arrange
        string[] args = [];

        // Act
        using var context = Context.Create(args);

        // Assert
        Assert.Null(context.AffectedFile);
    }

    /// <summary>
    ///     Test that --affected without a value throws ArgumentException.
    /// </summary>
    [Fact]
    public void Context_Create_AffectedFlag_WithoutValue_ThrowsArgumentException()
    {
        // Arrange
        string[] args = ["--affected"];

        // Act
        var ex = Assert.Throws<ArgumentException>(() => Context.Create(args));

        // Assert
        Assert.Contains("--affected requires", ex.Message);
    }

    /// <summary>
    ///     Test that --affected combined with an exclusive operation throws ArgumentException.
    /// </summary>
    [Theory]
    [InlineData("--plan", "plan.md")]
    [InlineData("--report", "report.md")]
    [InlineData("--elaborate", "Some-Id")]
    [InlineData("--index", "*.pdf")]
    [InlineData("--lint", null)]
    public void Context_Create_AffectedWithExclusiveOperation_ThrowsArgumentException(string option, string? value)
    {
        // Arrange
        var args = value == null ? new[] { "--affected", "-", option } : ["--affected", "-", option, value];

        // Act
        var ex = Assert.Throws<ArgumentException>(() => Context.Create(args));

        // Assert
        Assert.Contains("--affected cannot be combined", ex.Message);
    }

    /// <summary>
    ///     Test that --affected may be combined with --definition, --dir, --silent and --log.
    /// </summary>
    [Fact]
    public void Context_Create_AffectedWithDefinitionDirSilent_Succeeds()
    {
        // Arrange
        var logFile = Path.Combine(Path.GetTempPath(), Path.ChangeExtension(Path.GetRandomFileName(), ".log"));
        try
        {
            // Act
            using var context = Context.Create(
                ["--affected", "-", "--definition", "d.yaml", "--dir", ".", "--silent", "--log", logFile]);

            // Assert
            Assert.Equal("-", context.AffectedFile);
            Assert.Equal("d.yaml", context.DefinitionFile);
        }
        finally
        {
            File.Delete(logFile);
        }
    }

    /// <summary>
    ///     Test that --lint flag sets Lint to true.
    /// </summary>
    [Fact]
    public void Context_Create_LintFlag_SetsLintTrue()
    {
        // Act
        using var context = Context.Create(["--lint"]);

        // Assert — Lint is true, other flags remain false, and exit code is zero
        Assert.True(context.Lint);
        Assert.False(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that Lint is false when --lint is not specified.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_LintIsFalse()
    {
        // Act
        using var context = Context.Create([]);

        // Assert — Lint is false when --lint is not specified
        Assert.False(context.Lint);
    }

    /// <summary>
    ///     Test that --depth sets Depth, PlanDepth, and ReportDepth to the provided value.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_SetsDepth()
    {
        // Act - create context specifying a default heading depth of 3
        using var context = Context.Create(["--depth", "3"]);

        // Assert — Depth, PlanDepth, and ReportDepth are all set to 3 and exit code is 0
        Assert.Equal(3, context.Depth);
        Assert.Equal(3, context.PlanDepth);
        Assert.Equal(3, context.ReportDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that --depth sets the default but --plan-depth overrides only PlanDepth.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_PlanDepthOverride()
    {
        // Act - create context with --depth 2 and --plan-depth 4
        using var context = Context.Create(["--depth", "2", "--plan-depth", "4"]);

        // Assert — Depth is 2, PlanDepth is 4 (overridden), ReportDepth is 2 (from --depth)
        Assert.Equal(2, context.Depth);
        Assert.Equal(4, context.PlanDepth);
        Assert.Equal(2, context.ReportDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that --depth with a non-numeric value throws ArgumentException.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_WithInvalidValue_ThrowsArgumentException()
    {
        // Act & Assert - --depth with a non-numeric value should throw with a message referencing --depth
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "not-a-number"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test that --depth with a value of 0 throws ArgumentException.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_WithZeroValue_ThrowsArgumentException()
    {
        // Act & Assert - --depth requires a positive integer; zero is not valid
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "0"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test that --depth with a value greater than 5 throws ArgumentException.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_WithValueGreaterThanFive_ThrowsArgumentException()
    {
        // Act & Assert - --depth cannot exceed 5
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "6"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test that --depth without a value throws ArgumentException.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_MissingValue_ThrowsArgumentException()
    {
        // Act & Assert - --depth with no following value should throw and include the flag name in the message
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test that --depth sets the default but --report-depth overrides only ReportDepth.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_ReportDepthOverride()
    {
        // Act - create context with --depth 2 and --report-depth 4
        using var context = Context.Create(["--depth", "2", "--report-depth", "4"]);

        // Assert — Depth is 2, PlanDepth is 2 (from --depth), ReportDepth is 4 (overridden)
        Assert.Equal(2, context.Depth);
        Assert.Equal(2, context.PlanDepth);
        Assert.Equal(4, context.ReportDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that Context.Create throws InvalidOperationException when the log file path
    ///     cannot be opened because its folder cannot be created (an existing file has the folder's name).
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException()
    {
        // Arrange — a file that stands where the folder of the log file must be
        using var tempDir = new TestDirectory();
        var blockingFile = Path.Combine(tempDir.DirectoryPath, "blocking.txt");
        File.WriteAllText(blockingFile, "not a folder");
        var invalidLogPath = Path.Combine(blockingFile, "reviewmark.log");

        // Act & Assert — Context.Create should throw InvalidOperationException when the
        // folder of the log file cannot be created
        var exception = Assert.Throws<InvalidOperationException>(() => Context.Create(["--log", invalidLogPath]));
        Assert.StartsWith("Failed to open log file", exception.Message);
    }

    /// <summary>
    ///     Test that --log creates the folder of the log file when it does not exist.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_MissingFolder_CreatesLogFile()
    {
        // Arrange — a log file path below a folder that does not exist
        using var tempDir = new TestDirectory();
        var logFile = Path.Combine(tempDir.DirectoryPath, "missing", "output.log");

        // Act — open the log and write to it
        using (var context = Context.Create(["--log", logFile]))
        {
            context.WriteLine("Test message");
        }

        // Assert — the folder and the log file were created
        Assert.Contains("Test message", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that an argument error message is exactly the intended text, with no parameter-name suffix.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_AboveMaximum_MessageHasNoParameterName()
    {
        // Act — give a depth above the maximum
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "6"]));

        // Assert — the message is the intended text only, as Program prints it to the user
        Assert.Equal("--depth cannot be greater than 5", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --log value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act — give another option of the tool where the log file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log", "--silent"]));

        // Assert — the usual missing-value error is reported instead of taking '--silent' as the file name
        Assert.Equal("--log requires a filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --plan value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_PlanFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act — give another option of the tool where the plan file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--plan", "--report", "report.md"]));

        // Assert — the usual missing-value error is reported
        Assert.Equal("--plan requires a filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that a value starting with '-' that is not an option of the tool is still accepted.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile()
    {
        // Act — give a file name that starts with '-' but is not an option name
        using var context = Context.Create(["--results", "-results.trx"]);

        // Assert — the value is taken as the file name
        Assert.Equal("-results.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that --plan without a value throws ArgumentException containing "--plan".
    /// </summary>
    [Fact]
    public void Context_Create_PlanFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert - --plan with no following value should throw and include the flag name in the message
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--plan"]));
        Assert.Contains("--plan", exception.Message);
    }

    /// <summary>
    ///     Test that --report without a value throws ArgumentException containing "--report".
    /// </summary>
    [Fact]
    public void Context_Create_ReportFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert - --report with no following value should throw and include the flag name in the message
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--report"]));
        Assert.Contains("--report", exception.Message);
    }

    /// <summary>
    ///     Test that --index without a value throws ArgumentException containing "--index".
    /// </summary>
    [Fact]
    public void Context_Create_IndexFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert - --index with no following value should throw and include the flag name in the message
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--index"]));
        Assert.Contains("--index", exception.Message);
    }
}

