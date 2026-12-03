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
using System.Text.Json;
using DemaConsulting.ReviewMark.Cli;
using DemaConsulting.ReviewMark.Configuration;
using DemaConsulting.ReviewMark.Indexing;
using DemaConsulting.ReviewMark.SelfTest;
using YamlDotNet.Core;

namespace DemaConsulting.ReviewMark;

/// <summary>
///     Main program entry point for ReviewMark.
/// </summary>
internal static class Program
{
    /// <summary>
    ///     Gets the application version string.
    /// </summary>
    /// <value>
    ///     A semantic version string (e.g., <c>1.2.3</c>); may include a git
    ///     hash suffix when build metadata is present
    ///     (e.g., <c>1.2.3+abc1234</c>).
    /// </value>
    /// <remarks>
    ///     Resolves the version through a fallback chain: tries
    ///     <see cref="AssemblyInformationalVersionAttribute"/> first
    ///     (InformationalVersion, which may include a git hash suffix), then
    ///     falls back to <see cref="System.Reflection.AssemblyName.Version"/>
    ///     (AssemblyVersionAttribute), and finally falls back to
    ///     <c>"0.0.0"</c> when neither attribute is present.  The property is
    ///     stateless and thread-safe.
    /// </remarks>
    public static string Version
    {
        get
        {
            // Get the assembly containing this program
            var assembly = typeof(Program).Assembly;

            // Try to get version from assembly attributes, fallback to AssemblyVersion, or default to 0.0.0
            return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                   ?? assembly.GetName().Version?.ToString()
                   ?? "0.0.0";
        }
    }

    /// <summary>
    ///     Main entry point for ReviewMark.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///     The <c>help</c> command is answered first, by <see cref="HelpCommand"/>, before the
    ///     command-line options are parsed: <c>help</c> is a command and not an option, so
    ///     <see cref="Context.Create"/> would reject it. Its exit code is returned as is.
    ///     </para>
    ///     <para>
    ///     Expected failures (see <see cref="IsExpectedError"/>) have their messages written to
    ///     stderr as <c>Error: {message}</c>, and exit code 1 is returned without a stack trace.
    ///     Any other exception is written to <see cref="Console.Error"/> as
    ///     <c>Unexpected error: {message}</c> and then rethrown, so that the process exits with a
    ///     non-zero code and the full stack trace is preserved for diagnostics.
    ///     </para>
    /// </remarks>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>Exit code: 0 for success, non-zero for failure.</returns>
    /// <exception cref="Exception">Thrown when an unexpected error occurs in any subsystem; the exception message is written to Console.Error before rethrowing.</exception>
    internal static int Main(string[] args)
    {
        try
        {
            // Answer the help command before the options are parsed
            if (HelpCommand.Default.TryRun(args, out var helpExitCode))
            {
                return helpExitCode;
            }

            // Create context from command-line arguments
            using var context = Context.Create(args);

            // Run the program logic
            Run(context);

            // Return the exit code from the context
            return context.ExitCode;
        }
        catch (Exception ex) when (IsExpectedError(ex))
        {
            // Print expected failures (bad arguments, file or data problems) and return error code
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            // Print unexpected exceptions and re-throw to generate event logs
            Console.Error.WriteLine($"Unexpected error: {ex.Message}");
            throw;
        }
    }

    /// <summary>
    ///     Determines whether an exception is an expected failure that is reported as a plain error.
    /// </summary>
    /// <param name="ex">The exception that reached <see cref="Main"/>. Must not be null.</param>
    /// <returns>
    ///     <see langword="true"/> for argument and operation errors, file-system errors
    ///     (<see cref="IOException"/> and its subclasses, <see cref="UnauthorizedAccessException"/>),
    ///     bad-data errors (<see cref="FormatException"/>, <see cref="InvalidDataException"/>), and the
    ///     errors of the parsers and network access ReviewMark uses (<see cref="YamlException"/>,
    ///     <see cref="JsonException"/>, <see cref="HttpRequestException"/>); otherwise
    ///     <see langword="false"/>.
    /// </returns>
    /// <remarks>
    ///     These failures come from what the user supplied (arguments, files, definition, evidence
    ///     index), so a one-line <c>Error:</c> message and exit code 1 serve the user better than a
    ///     stack trace and a runtime crash code. Stateless and thread-safe.
    /// </remarks>
    internal static bool IsExpectedError(Exception ex) =>
        ex is ArgumentException
            or InvalidOperationException
            or IOException
            or UnauthorizedAccessException
            or FormatException
            or InvalidDataException
            or YamlException
            or JsonException
            or HttpRequestException;

    /// <summary>
    ///     Determines whether an exception from writing an output document is an expected failure.
    /// </summary>
    /// <param name="ex">The exception thrown while creating the folder of the file or writing it. Must not be null.</param>
    /// <returns>
    ///     <see langword="true"/> for file-system errors (<see cref="IOException"/> and its subclasses, such as
    ///     <see cref="PathTooLongException"/>), <see cref="UnauthorizedAccessException"/>, and a malformed path
    ///     (<see cref="ArgumentException"/>, <see cref="NotSupportedException"/>); otherwise <see langword="false"/>.
    /// </returns>
    /// <remarks>
    ///     The callers wrap these in <see cref="InvalidOperationException"/> naming the file, so a bad
    ///     <c>--plan</c> or <c>--report</c> path is reported as <c>Error:</c> with exit code 1. Stateless and
    ///     thread-safe.
    /// </remarks>
    private static bool IsOutputWriteError(Exception ex) =>
        ex is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException;

    /// <summary>
    ///     Runs the program logic based on the provided context.
    /// </summary>
    /// <remarks>
    ///     Implements a priority-ordered dispatch so that diagnostic flags
    ///     (<c>--version</c>, <c>--help</c>, <c>--validate</c>, <c>--lint</c>)
    ///     are always evaluated before any output-generating actions, preventing
    ///     unintended side effects when flags are combined.  The application
    ///     banner is printed between priority-1 (<c>--version</c>) and
    ///     priority-3 (<c>--help</c>) so it appears for every interactive
    ///     invocation but is suppressed for <c>--lint</c> to keep that output
    ///     clean for CI pipelines.  The banner is likewise suppressed for
    ///     <c>--affected</c> when affected mode actually runs (not with <c>--help</c> or <c>--validate</c>)
    ///     so its output can be parsed or piped directly.
    /// </remarks>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when a file write operation fails; propagated from
    ///     <see cref="RunDefinitionLogic"/> (plan or report file) or
    ///     <see cref="RunIndexLogic"/> (index file).
    /// </exception>
    public static void Run(Context context)
    {
        // Priority 1: Version query
        if (context.Version)
        {
            context.WriteLine(Version);
            return;
        }

        // Print application banner (suppressed for --lint, and for --affected only when affected mode
        // actually runs, i.e. not combined with --help or --validate, to keep output parseable)
        var affectedModeRuns = context.AffectedFile != null && !context.Help && !context.Validate;
        if (!context.Lint && !affectedModeRuns)
        {
            PrintBanner(context);
        }

        // Priority 2: Help
        if (context.Help)
        {
            PrintHelp(context);
            return;
        }

        // Priority 3: Self-Validation
        if (context.Validate)
        {
            Validation.Run(context);
            return;
        }

        // Priority 4: Lint
        if (context.Lint)
        {
            RunLintLogic(context);
            return;
        }

        // Priority 5: Main tool functionality
        RunToolLogic(context);
    }

    /// <summary>
    ///     Prints the application banner to the context output.
    /// </summary>
    /// <remarks>
    ///     The banner is printed on every invocation except <c>--version</c>
    ///     and <c>--lint</c>.  Suppressing it for <c>--lint</c> keeps the
    ///     output parseable by linting scripts and CI pipelines (signal, no
    ///     noise).  Suppressing it for <c>--version</c> ensures the output
    ///     contains only the bare version string, which tooling can capture
    ///     directly.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    private static void PrintBanner(Context context)
    {
        context.WriteLine($"ReviewMark version {Version}");
        context.WriteLine("Copyright (c) DEMA Consulting");
        context.WriteLine("");
    }

    /// <summary>
    ///     Prints usage information to the context output, ending with a pointer to the built-in help topics.
    /// </summary>
    /// <remarks>
    ///     Called only when <c>--help</c> is set.  All available flags and
    ///     arguments are listed so users can discover the full CLI surface
    ///     without consulting external documentation.  The application banner
    ///     has already been printed before this method is reached, so it is
    ///     not repeated here.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    private static void PrintHelp(Context context)
    {
        context.WriteLine($"Usage: {HelpCommand.ToolName} [options]");
        context.WriteLine($"       {HelpCommand.ToolName} help [topic]");
        context.WriteLine("");
        context.WriteLine("Options:");
        context.WriteLine("  -v, --version              Display version information");
        context.WriteLine("  -?, -h, --help             Display this help message");
        context.WriteLine("  --silent                   Suppress console output");
        context.WriteLine("  --validate                 Run self-validation");
        context.WriteLine("  --lint                     Lint the definition file and report issues");
        context.WriteLine("  --results <file>           Write validation results to file (.trx or .xml)");
        context.WriteLine("  --log <file>               Write output to log file");
        context.WriteLine("  --depth <#>                Set the default heading depth for all generated documents (default: 1)");
        context.WriteLine("  --definition <file>        Specify the definition YAML file (default: .reviewmark.yaml)");
        context.WriteLine("  --plan <file>              Write review plan to the specified Markdown file");
        context.WriteLine("  --plan-depth <#>           Set the heading depth for the review plan (default: --depth or 1)");
        context.WriteLine("  --report <file>            Write review report to the specified Markdown file");
        context.WriteLine("  --report-depth <#>         Set the heading depth for the review report (default: --depth or 1)");
        context.WriteLine("  --index <glob-path>        Index PDF evidence files matching the glob path");
        context.WriteLine("  --dir <directory>          Set the working directory (used for default paths and glob scanning)");
        context.WriteLine("                             Note: explicit paths given to --definition/--plan/--report are used as-is");
        context.WriteLine("  --enforce                  Exit with non-zero code if there are review issues");
        context.WriteLine("  --elaborate <id>           Print a Markdown elaboration of the specified review set");
        context.WriteLine("  --affected <file|->        List review sets affected by the changed files listed in <file> (or stdin if -)");
        context.WriteLine("");
        context.WriteLine(HelpCommand.Default.Footer);
    }

    /// <summary>
    ///     Runs the lint logic to validate the definition file and report issues.
    /// </summary>
    /// <remarks>
    ///     Designed for machine-readable output: no banner, no summary message.
    ///     Silence means the definition file is valid, which keeps the output
    ///     clean for integration with linting scripts and CI pipelines.
    ///     Issue messages are emitted via <see cref="Context.WriteError"/> for
    ///     errors (which also sets the exit code to 1) and
    ///     <see cref="Context.WriteLine"/> for warnings, so the caller can
    ///     distinguish severity without parsing message content.
    /// </remarks>
    /// <param name="context">The context containing command line arguments and program state.</param>
    private static void RunLintLogic(Context context)
    {
        // Determine the definition file path (explicit or default)
        var directory = context.WorkingDirectory ?? Directory.GetCurrentDirectory();
        var definitionFile = context.DefinitionFile ?? PathHelpers.SafePathCombine(directory, ".reviewmark.yaml");

        // Load and lint the file in one pass, collecting all detectable issues.
        var result = ReviewMarkConfiguration.Load(definitionFile);
        result.ReportIssues(context);
    }

    /// <summary>
    ///     Runs the main tool logic.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <remarks>
    ///     Path resolution convention: <c>--dir</c> sets the working directory used for operations
    ///     that do not have an explicit path argument.  Paths that the user explicitly provides via
    ///     <c>--definition</c>, <c>--plan</c>, or <c>--report</c> are used exactly as given and are
    ///     NOT re-rooted under <c>--dir</c>.  This keeps each argument independent — specifying one
    ///     argument's path cannot inadvertently change the resolution of another argument's path.
    /// </remarks>
    private static void RunToolLogic(Context context)
    {
        // The working directory is used for operations without an explicit path argument:
        //   - the default definition file (.reviewmark.yaml) when --definition is omitted
        //   - glob scanning root and index.json output for --index
        //   - file scanning root for plan/report generation
        // Explicit paths provided via --definition, --plan, and --report are used as-is.
        var directory = context.WorkingDirectory ?? Directory.GetCurrentDirectory();

        // Handle --index: scan PDF evidence files and write index.json
        if (context.IndexPaths.Count > 0)
        {
            RunIndexLogic(context, directory);
        }

        // Handle definition-based actions (--plan, --report, or explicit --definition).
        // Use .reviewmark.yaml as the default when --definition is not specified,
        // resolved under the working directory.
        if (context.PlanFile != null || context.ReportFile != null || context.DefinitionFile != null || context.ElaborateId != null || context.AffectedFile != null)
        {
            var definitionFile = context.DefinitionFile ?? PathHelpers.SafePathCombine(directory, ".reviewmark.yaml");
            RunDefinitionLogic(context, directory, definitionFile);
            return;
        }

        // If neither index nor definition actions are specified, show usage hint
        if (context.IndexPaths.Count == 0)
        {
            context.WriteLine("ReviewMark - File Review Evidence Management");
            context.WriteLine("ReviewMark automates file-review evidence management.");
            context.WriteLine("");
            context.WriteLine("Use --help to see available options.");
        }
    }

    /// <summary>
    ///     Runs the index scanning logic to build an evidence index from PDF files.
    /// </summary>
    /// <remarks>
    ///     Scans all PDFs matched by <c>context.IndexPaths</c> under
    ///     <paramref name="directory"/>, extracts review-evidence metadata from
    ///     each file's PDF Keywords field, and writes the resulting index to
    ///     <c>index.json</c> in the working directory.  Per-file scan failures
    ///     are forwarded as warnings via <c>context.WriteLine</c> so a single
    ///     unreadable PDF does not abort the entire scan.  I/O failures when
    ///     writing <c>index.json</c> are propagated as
    ///     <see cref="InvalidOperationException"/> to <c>Main()</c>, which
    ///     prints the message and returns exit code 1.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="directory">The working directory used as the scan root and index output location.</param>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the index file cannot be written to disk; propagated from
    ///     <see cref="ReviewIndex.Save(string)"/>.
    /// </exception>
    private static void RunIndexLogic(Context context, string directory)
    {
        // Scan PDF evidence files and save the resulting index
        context.WriteLine("Scanning PDF evidence files...");
        var index = ReviewIndex.Scan(directory, context.IndexPaths, onWarning: context.WriteLine);
        var indexFile = PathHelpers.SafePathCombine(directory, "index.json");
        index.Save(indexFile);
        context.WriteLine($"Index written to {indexFile}");
    }

    /// <summary>
    ///     Runs the definition-based logic (plan and/or report generation).
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="directory">The working directory.</param>
    /// <param name="definitionFile">The path to the definition YAML file.</param>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when a plan or report file cannot be written to disk due to an
    ///     I/O failure (e.g., <see cref="IOException"/>,
    ///     <see cref="UnauthorizedAccessException"/>, or
    ///     <see cref="DirectoryNotFoundException"/>).
    /// </exception>
    private static void RunDefinitionLogic(Context context, string directory, string definitionFile)
    {
        // Load the configuration with integrated linting
        var loadResult = ReviewMarkConfiguration.Load(definitionFile);

        // Report lint issues found during loading; in --affected mode warnings are suppressed
        // so the record stream on stdout stays machine-readable (errors still go to stderr)
        loadResult.ReportIssues(
            context,
            includeWarnings: context.AffectedFile == null,
            alwaysWriteErrors: context.AffectedFile != null);

        // If the configuration could not be loaded, stop here
        if (loadResult.Configuration == null)
        {
            return;
        }

        var config = loadResult.Configuration;

        // Handle --plan: generate and write the review plan
        if (context.PlanFile != null)
        {
            var planResult = config.PublishReviewPlan(directory, context.PlanDepth);
            try
            {
                // Create the folder of the plan file when it does not exist, then write the file
                PathHelpers.CreateParentDirectory(context.PlanFile);
                File.WriteAllText(context.PlanFile, planResult.Markdown);
            }
            catch (Exception ex) when (IsOutputWriteError(ex))
            {
                throw new InvalidOperationException($"Failed to write review plan to '{context.PlanFile}': {ex.Message}", ex);
            }

            context.WriteLine($"Review plan written to {context.PlanFile}");
            HandleIssues(context, planResult.HasIssues, "Review plan has coverage issues.");
        }

        // Handle --report: load index and generate the review report
        if (context.ReportFile != null)
        {
            var index = ReviewIndex.Load(config.EvidenceSource);
            var reportResult = config.PublishReviewReport(index, directory, context.ReportDepth);
            try
            {
                // Create the folder of the report file when it does not exist, then write the file
                PathHelpers.CreateParentDirectory(context.ReportFile);
                File.WriteAllText(context.ReportFile, reportResult.Markdown);
            }
            catch (Exception ex) when (IsOutputWriteError(ex))
            {
                throw new InvalidOperationException($"Failed to write review report to '{context.ReportFile}': {ex.Message}", ex);
            }

            context.WriteLine($"Review report written to {context.ReportFile}");
            HandleIssues(context, reportResult.HasIssues, "Review report has review issues.");
        }

        // Handle --elaborate
        if (context.ElaborateId != null)
        {
            try
            {
                var elaborateResult = config.ElaborateReviewSet(context.ElaborateId, directory);
                context.WriteLine(elaborateResult.Markdown);
            }
            catch (ArgumentException ex)
            {
                context.WriteError($"Error: {ex.Message}");
            }
        }

        // Handle --affected
        if (context.AffectedFile != null)
        {
            RunAffectedLogic(context, config, directory);
        }
    }

    /// <summary>
    ///     Runs the <c>--affected</c> logic: maps changed paths onto the review sets they affect.
    /// </summary>
    /// <remarks>
    ///     Output lines are tab-delimited because review-set IDs and paths may contain spaces:
    ///     <c>affected&lt;TAB&gt;id&lt;TAB&gt;path</c> and <c>unreviewed&lt;TAB&gt;path</c>.  The id and path
    ///     fields are escaped with <see cref="PathHelpers.EscapeRecordField"/> (backslash, TAB, LF and CR).
    ///     When no review set is affected the single line <c>No affected review-sets</c> is written first
    ///     (it is not a record).  Lint warnings are suppressed in this mode.  No file system access is
    ///     performed for the changed paths.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="config">The loaded configuration.</param>
    /// <param name="directory">The working directory used to relativize absolute paths.</param>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the changed-file list cannot be read (I/O failure, access denied, invalid path,
    ///     or security failure).
    /// </exception>
    private static void RunAffectedLogic(Context context, ReviewMarkConfiguration config, string directory)
    {
        // Read the changed-file list from stdin or the named file
        var isStdin = context.AffectedFile == "-";
        var source = isStdin ? "standard input" : context.AffectedFile!;
        string text;
        try
        {
            text = isStdin ? Console.In.ReadToEnd() : File.ReadAllText(context.AffectedFile!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
                                       or ObjectDisposedException or ArgumentException
                                       or System.Security.SecurityException)
        {
            throw new InvalidOperationException($"Failed to read changed-files list '{source}': {ex.Message}", ex);
        }

        // Map the changed paths onto review sets and report
        var result = config.GetAffectedReviewSets(PathHelpers.ParseChangedPaths(text, directory));
        if (result.ReviewSets.Count == 0)
        {
            context.WriteLine("No affected review-sets");
        }

        foreach (var reviewSet in result.ReviewSets)
        {
            foreach (var file in reviewSet.Files)
            {
                context.WriteLine($"affected\t{PathHelpers.EscapeRecordField(reviewSet.Id)}\t{PathHelpers.EscapeRecordField(file)}");
            }
        }

        foreach (var file in result.Unreviewed)
        {
            context.WriteLine($"unreviewed\t{PathHelpers.EscapeRecordField(file)}");
        }
    }

    /// <summary>
    ///     Handles review issues by writing an error or warning to the context.
    /// </summary>
    /// <remarks>
    ///     This is the single exit-code decision point for review enforcement.
    ///     When <c>--enforce</c> is set, any detected issues cause
    ///     <see cref="Context.WriteError"/> to be called, which sets the internal
    ///     error flag and drives <see cref="Context.ExitCode"/> to 1.  Without
    ///     <c>--enforce</c>, issues are surfaced as non-fatal warnings so the
    ///     tool can still complete successfully.  Centralizing this logic here
    ///     ensures every plan and report operation observes the same enforcement
    ///     policy.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="hasIssues">Whether there are issues to report.</param>
    /// <param name="message">The issue message.</param>
    private static void HandleIssues(Context context, bool hasIssues, string message)
    {
        // Do nothing if there are no issues
        if (!hasIssues)
        {
            return;
        }

        // With --enforce, exit with non-zero; otherwise emit a non-fatal warning
        if (context.Enforce)
        {
            context.WriteError(message);
        }
        else
        {
            context.WriteLine($"Warning: {message}");
        }
    }
}
