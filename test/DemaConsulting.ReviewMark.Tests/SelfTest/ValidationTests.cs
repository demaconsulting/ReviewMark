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
using DemaConsulting.ReviewMark.SelfTest;

namespace DemaConsulting.ReviewMark.Tests.SelfTest;

/// <summary>
///     Unit tests for the <see cref="Validation" /> class.
/// </summary>
[Collection("ConsoleTests")]
public class ValidationTests
{
    /// <summary>
    ///     Test that Run throws ArgumentNullException when context is null.
    /// </summary>
    [Fact]
    public void Validation_Run_NullContext_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => Validation.Run(null!));
    }

    /// <summary>
    ///     Test that Run writes a validation header containing system information.
    /// </summary>
    [Fact]
    public void Validation_Run_WritesValidationHeader()
    {
        // Arrange
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--validate"]);

            // Act
            Validation.Run(context);

            // Assert — output contains the markdown header and table headings
            var output = outWriter.ToString();
            Assert.Contains("DEMA Consulting ReviewMark", output);
            Assert.Contains("Tool Version", output);
            Assert.Contains("Machine Name", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run writes a summary with a total test count.
    /// </summary>
    [Fact]
    public void Validation_Run_WritesSummaryWithTotalTests()
    {
        // Arrange
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--validate"]);

            // Act
            Validation.Run(context);

            // Assert — output contains the summary section
            var output = outWriter.ToString();
            Assert.Contains("Total Tests:", output);
            Assert.Contains("Passed:", output);
            Assert.Contains("Failed:", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run returns a zero exit code when all tests pass.
    /// </summary>
    [Fact]
    public void Validation_Run_AllTestsPass_ExitCodeIsZero()
    {
        // Arrange
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--validate"]);

            // Act
            Validation.Run(context);

            // Assert — exit code is zero (no errors)
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run writes results to a TRX file when --results is provided with a .trx extension.
    /// </summary>
    [Fact]
    public void Validation_Run_WithTrxResultsFile_WritesFile()
    {
        // Arrange
        var resultsFile = Path.Combine(Path.GetTempPath(), $"reviewmark-validation-{Guid.NewGuid()}.trx");
        try
        {
            var originalOut = Console.Out;
            try
            {
                using var outWriter = new StringWriter();
                Console.SetOut(outWriter);
                using var context = Context.Create(["--validate", "--results", resultsFile]);

                // Act
                Validation.Run(context);

                // Assert — results file exists and has content
                Assert.True(File.Exists(resultsFile), "TRX results file was not created");
                var content = File.ReadAllText(resultsFile);
                Assert.False(string.IsNullOrWhiteSpace(content), "TRX results file is empty");
                Assert.Contains("TestRun", content);
            }
            finally
            {
                Console.SetOut(originalOut);
            }
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run writes results to a JUnit XML file when --results is provided with a .xml extension.
    /// </summary>
    [Fact]
    public void Validation_Run_WithXmlResultsFile_WritesFile()
    {
        // Arrange
        var resultsFile = Path.Combine(Path.GetTempPath(), $"reviewmark-validation-{Guid.NewGuid()}.xml");
        try
        {
            var originalOut = Console.Out;
            try
            {
                using var outWriter = new StringWriter();
                Console.SetOut(outWriter);
                using var context = Context.Create(["--validate", "--results", resultsFile]);

                // Act
                Validation.Run(context);

                // Assert — results file exists and has content
                Assert.True(File.Exists(resultsFile), "XML results file was not created");
                var content = File.ReadAllText(resultsFile);
                Assert.False(string.IsNullOrWhiteSpace(content), "XML results file is empty");
                Assert.Contains("testsuites", content);
            }
            finally
            {
                Console.SetOut(originalOut);
            }
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run creates the parent directory when --results specifies a path with a non-existent parent.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFileInNewDirectory_CreatesDirectory()
    {
        // Arrange — use TestDirectory as the root; the 'output' subdirectory does not exist yet
        using var tempDir = new TestDirectory();
        var subDir = Path.Combine(tempDir.DirectoryPath, "output");
        var resultsFile = Path.Combine(subDir, "results.trx");

        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--validate", "--results", resultsFile]);

            // Act
            Validation.Run(context);

            // Assert — directory and results file were created
            Assert.True(Directory.Exists(subDir), "Parent directory was not created");
            Assert.True(File.Exists(resultsFile), "TRX results file was not created in new directory");
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that the header, separator, and every row of the validation information table have the same width.
    /// </summary>
    [Fact]
    public void Validation_Run_InformationTable_AllRowsHaveSameWidth()
    {
        // Arrange — a log file to capture the silent context output
        using var tempDir = new TestDirectory();
        var logFile = Path.Combine(tempDir.DirectoryPath, "validation.log");
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            // Act — run validation, which writes the information table
            Validation.Run(context);
        }

        // Assert — the header, separator, and all five value rows have one width
        var rows = File.ReadAllLines(logFile)
            .TakeWhile(line => !line.StartsWith("Total Tests:", StringComparison.Ordinal))
            .Where(line => line.StartsWith("| ", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(7, rows.Count);
        Assert.All(rows, row => Assert.Equal(rows[0].Length, row.Length));
        Assert.Contains(rows, row => row.StartsWith("| Time Stamp", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that Run reports an error and sets exit code 1 when the results folder cannot be created.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFolderBlockedByFile_ReportsError()
    {
        // Arrange — a file that stands where the folder of the results file must be, and a log to capture errors
        using var tempDir = new TestDirectory();
        var blockingFile = Path.Combine(tempDir.DirectoryPath, "blocking.txt");
        var logFile = Path.Combine(tempDir.DirectoryPath, "validation.log");
        File.WriteAllText(blockingFile, "not a folder");
        var trxFile = Path.Combine(blockingFile, "validation.trx");
        using (var context = Context.Create(["--silent", "--log", logFile, "--results", trxFile]))
        {
            // Act — run validation with the results file below the blocking file
            Validation.Run(context);

            // Assert — the error sets exit code 1
            Assert.Equal(1, context.ExitCode);
        }

        // Assert — the error is reported in the usual form
        Assert.Contains("Error: Failed to write results file:", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that Run calls WriteError and does not create a file when the results
    ///     file has an unsupported extension.
    /// </summary>
    [Fact]
    public void Validation_Run_WithUnsupportedResultsFileExtension_WritesError()
    {
        // Arrange — use a .csv extension which is not supported
        using var tempDir = new TestDirectory();
        var resultsFile = Path.Combine(tempDir.DirectoryPath, "results.csv");

        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            using var context = Context.Create(["--validate", "--results", resultsFile]);

            // Act
            Validation.Run(context);

            // Assert — no results file is created and the context received a write-error call
            Assert.False(File.Exists(resultsFile), "Results file should not be created for unsupported extension");
            Assert.NotEqual(0, context.ExitCode);
            Assert.False(string.IsNullOrWhiteSpace(errWriter.ToString()), "Error output should contain a message for unsupported extension");
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }
}
