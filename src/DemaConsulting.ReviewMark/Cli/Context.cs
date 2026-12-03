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

using DemaConsulting.ReviewMark.Indexing;

namespace DemaConsulting.ReviewMark.Cli;

/// <summary>
///     Context class that handles command-line arguments and program output.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Context" /> is the primary configuration carrier passed to all processing
///         subsystems. It encapsulates the parsed command-line options and provides unified output
///         and error-logging channels that respect the <c>--silent</c> flag and optional
///         <c>--log</c> file.
///     </para>
///     <para>
///         The class implements <see cref="IDisposable" /> to manage the lifecycle of the log file
///         stream. Callers must dispose the <see cref="Context" /> after use (typically via a
///         <c>using</c> statement) to ensure the log file is flushed and closed.
///     </para>
///     <para>
///         <see cref="Context" /> is not thread-safe. It is intended to be created once in
///         <c>Program.Main</c> and passed sequentially through the processing pipeline.
///     </para>
/// </remarks>
internal sealed class Context : IDisposable
{
    /// <summary>
    ///     Description used in error messages when a filename argument is required.
    /// </summary>
    private const string FilenameArgument = "a filename argument";

    /// <summary>
    ///     Log file stream writer (if logging is enabled).
    /// </summary>
    private StreamWriter? _logWriter;

    /// <summary>
    ///     Indicates whether errors have been reported.
    /// </summary>
    private bool _hasErrors;

    /// <summary>
    ///     Gets a value indicating whether the version flag was specified.
    /// </summary>
    public bool Version { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the help flag was specified.
    /// </summary>
    public bool Help { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the silent flag was specified.
    /// </summary>
    public bool Silent { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the validate flag was specified.
    /// </summary>
    public bool Validate { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the lint flag was specified.
    /// </summary>
    public bool Lint { get; private init; }

    /// <summary>
    ///     Gets the validation results file path.
    /// </summary>
    public string? ResultsFile { get; private init; }

    /// <summary>
    ///     Gets the definition file path.
    /// </summary>
    public string? DefinitionFile { get; private init; }

    /// <summary>
    ///     Gets the plan file path.
    /// </summary>
    public string? PlanFile { get; private init; }

    /// <summary>
    ///     Gets the default heading depth for all generated documents.
    /// </summary>
    public int Depth { get; private init; } = 1;

    /// <summary>
    ///     Gets the heading depth for the review plan.
    /// </summary>
    public int PlanDepth { get; private init; } = 1;

    /// <summary>
    ///     Gets the report file path.
    /// </summary>
    public string? ReportFile { get; private init; }

    /// <summary>
    ///     Gets the heading depth for the review report.
    /// </summary>
    public int ReportDepth { get; private init; } = 1;

    /// <summary>
    ///     Gets the glob paths for PDF evidence files to index.
    /// </summary>
    public IReadOnlyList<string> IndexPaths { get; private init; } = [];

    /// <summary>
    ///     Gets the working directory path override, or null to use the current directory.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         When specified via <c>--dir</c>, this directory is used as the root for operations
    ///         that do not have an explicit path provided by another argument:
    ///     </para>
    ///     <list type="bullet">
    ///         <item>The default definition file (<c>.reviewmark.yaml</c>) is resolved under this directory.</item>
    ///         <item>Glob patterns supplied via <c>--index</c> are rooted here, and <c>index.json</c> is written here.</item>
    ///         <item>File scanning for plan/report generation is rooted here.</item>
    ///     </list>
    ///     <para>
    ///         Paths that are explicitly specified via other arguments (<c>--definition</c>, <c>--plan</c>,
    ///         <c>--report</c>) are used exactly as provided and are not resolved relative to this directory.
    ///         This ensures that an explicit path passed to one argument is never silently re-rooted by
    ///         a different argument.
    ///     </para>
    /// </remarks>
    public string? WorkingDirectory { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the enforce flag was specified.
    /// </summary>
    public bool Enforce { get; private init; }

    /// <summary>
    ///     Gets the review-set ID to elaborate, or null if --elaborate was not specified.
    /// </summary>
    public string? ElaborateId { get; private init; }

    /// <summary>
    ///     Gets the changed-file list source for --affected: a file path, or <c>-</c> for standard input;
    ///     null if --affected was not specified.
    /// </summary>
    public string? AffectedFile { get; private init; }

    /// <summary>
    ///     Gets the proposed exit code for the application (0 for success, 1 for errors).
    /// </summary>
    public int ExitCode => _hasErrors ? 1 : 0;

    /// <summary>
    ///     Private constructor - use Create factory method instead.
    /// </summary>
    private Context()
    {
    }

    /// <summary>
    ///     Creates a Context instance from command-line arguments.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>A new Context instance.</returns>
    /// <exception cref="ArgumentException">Thrown when arguments are invalid.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the log file specified by <c>--log</c> cannot be opened (e.g., its folder cannot be created or access is denied).</exception>
    public static Context Create(string[] args)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(args);

        var parser = new ArgumentParser();
        parser.ParseArguments(args);

        var result = new Context
        {
            Version = parser.Version,
            Help = parser.Help,
            Silent = parser.Silent,
            Validate = parser.Validate,
            Lint = parser.Lint,
            ResultsFile = parser.ResultsFile,
            DefinitionFile = parser.DefinitionFile,
            PlanFile = parser.PlanFile,
            Depth = parser.Depth,
            PlanDepth = parser.PlanDepth ?? parser.Depth,
            ReportFile = parser.ReportFile,
            ReportDepth = parser.ReportDepth ?? parser.Depth,
            IndexPaths = parser.IndexPaths.AsReadOnly(),
            WorkingDirectory = parser.WorkingDirectory,
            Enforce = parser.Enforce,
            ElaborateId = parser.ElaborateId,
            AffectedFile = parser.AffectedFile
        };

        // Open log file if specified
        if (parser.LogFile != null)
        {
            result.OpenLogFile(parser.LogFile);
        }

        return result;
    }

    /// <summary>
    ///     Opens the log file for writing
    /// </summary>
    /// <param name="logFile">Log file path</param>
    /// <remarks>
    ///     The folder of the log file is created when it does not exist.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the folder cannot be created or the log file cannot be opened due to a file-system error.
    /// </exception>
    private void OpenLogFile(string logFile)
    {
        try
        {
            // Create the folder of the log file when it does not exist
            PathHelpers.CreateParentDirectory(logFile);

            // Open with AutoFlush enabled so log entries are immediately written to disk
            // even if the application terminates unexpectedly before Dispose is called
            _logWriter = new StreamWriter(logFile, append: false) { AutoFlush = true };
        }
        // Generic catch is justified here to wrap any file system exception with context.
        // Expected exceptions include IOException, UnauthorizedAccessException, ArgumentException,
        // NotSupportedException, and other file system-related exceptions.
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to open log file '{logFile}': {ex.Message}", ex);
        }
    }

    /// <summary>
    ///     Helper class for parsing command-line arguments
    /// </summary>
    private sealed class ArgumentParser
    {
        /// <summary>
        ///     Every option name the parser accepts; keep in step with <see cref="ParseArgument"/>.
        /// </summary>
        /// <remarks>
        ///     An option that takes a value must not swallow another option of the tool as that value
        ///     (for example <c>--log --silent</c>), so the next token is checked against this exact list.
        ///     Other values that start with <c>-</c> are still accepted.
        /// </remarks>
        private static readonly HashSet<string> KnownOptions = new(StringComparer.Ordinal)
        {
            "-v", "--version",
            "-?", "-h", "--help",
            "--silent",
            "--validate",
            "--lint",
            "--log",
            "--depth",
            "--result", "--results",
            "--definition",
            "--plan", "--plan-depth",
            "--report", "--report-depth",
            "--index",
            "--dir",
            "--enforce",
            "--elaborate",
            "--affected"
        };

        /// <summary>
        ///     Gets a value indicating whether the version flag was specified.
        /// </summary>
        public bool Version { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the help flag was specified.
        /// </summary>
        public bool Help { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the silent flag was specified.
        /// </summary>
        public bool Silent { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the validate flag was specified.
        /// </summary>
        public bool Validate { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the lint flag was specified.
        /// </summary>
        public bool Lint { get; private set; }

        /// <summary>
        ///     Gets the log file path.
        /// </summary>
        public string? LogFile { get; private set; }

        /// <summary>
        ///     Gets the validation results file path.
        /// </summary>
        public string? ResultsFile { get; private set; }

        /// <summary>
        ///     Gets the definition file path.
        /// </summary>
        public string? DefinitionFile { get; private set; }

        /// <summary>
        ///     Gets the plan file path.
        /// </summary>
        public string? PlanFile { get; private set; }

        /// <summary>
        ///     Gets the default heading depth for all generated documents.
        /// </summary>
        public int Depth { get; private set; } = 1;

        /// <summary>
        ///     Gets the heading depth for the review plan.
        /// </summary>
        public int? PlanDepth { get; private set; }

        /// <summary>
        ///     Gets the report file path.
        /// </summary>
        public string? ReportFile { get; private set; }

        /// <summary>
        ///     Gets the heading depth for the review report.
        /// </summary>
        public int? ReportDepth { get; private set; }

        /// <summary>
        ///     Gets the glob paths for PDF evidence files to index.
        /// </summary>
        public List<string> IndexPaths { get; } = [];

        /// <summary>
        ///     Gets the working directory path override.
        /// </summary>
        public string? WorkingDirectory { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the enforce flag was specified.
        /// </summary>
        public bool Enforce { get; private set; }

        /// <summary>
        ///     Gets the review-set ID to elaborate.
        /// </summary>
        public string? ElaborateId { get; private set; }

        /// <summary>
        ///     Gets the changed-file list source for --affected.
        /// </summary>
        public string? AffectedFile { get; private set; }

        /// <summary>
        ///     Parses command-line arguments
        /// </summary>
        /// <param name="args">Command-line arguments.</param>
        public void ParseArguments(string[] args)
        {
            // Validate input
            ArgumentNullException.ThrowIfNull(args);

            int i = 0;
            while (i < args.Length)
            {
                var arg = args[i++];
                i = ParseArgument(arg, args, i);
            }

            // --affected is an exclusive operation
            if (AffectedFile != null
                && (PlanFile != null || ReportFile != null || ElaborateId != null || IndexPaths.Count > 0 || Lint))
            {
                throw new ArgumentException(
                    "--affected cannot be combined with --plan, --report, --elaborate, --index, or --lint");
            }
        }

        /// <summary>
        ///     Parses a single argument
        /// </summary>
        /// <param name="arg">Argument to parse</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>Updated index</returns>
        private int ParseArgument(string arg, string[] args, int index)
        {
            switch (arg)
            {
                case "-v":
                case "--version":
                    Version = true;
                    return index;

                case "-?":
                case "-h":
                case "--help":
                    Help = true;
                    return index;

                case "--silent":
                    Silent = true;
                    return index;

                case "--validate":
                    Validate = true;
                    return index;

                case "--lint":
                    Lint = true;
                    return index;

                case "--log":
                    LogFile = GetRequiredStringArgument(arg, args, index, FilenameArgument);
                    return index + 1;

                case "--depth":
                    Depth = GetRequiredIntArgument(arg, args, index);
                    if (Depth > 5)
                    {
                        throw new ArgumentException($"{arg} cannot be greater than 5");
                    }

                    return index + 1;

                case "--result":
                case "--results":
                    ResultsFile = GetRequiredStringArgument(arg, args, index, "a results filename argument");
                    return index + 1;

                case "--definition":
                    DefinitionFile = GetRequiredStringArgument(arg, args, index, FilenameArgument);
                    return index + 1;

                case "--plan":
                    PlanFile = GetRequiredStringArgument(arg, args, index, FilenameArgument);
                    return index + 1;

                case "--plan-depth":
                    PlanDepth = GetRequiredIntArgument(arg, args, index);
                    if (PlanDepth > 5)
                    {
                        throw new ArgumentException($"{arg} cannot be greater than 5");
                    }

                    return index + 1;

                case "--report":
                    ReportFile = GetRequiredStringArgument(arg, args, index, FilenameArgument);
                    return index + 1;

                case "--report-depth":
                    ReportDepth = GetRequiredIntArgument(arg, args, index);
                    if (ReportDepth > 5)
                    {
                        throw new ArgumentException($"{arg} cannot be greater than 5");
                    }

                    return index + 1;

                case "--index":
                    IndexPaths.Add(GetRequiredStringArgument(arg, args, index, "a glob path argument"));
                    return index + 1;

                case "--dir":
                    WorkingDirectory = GetRequiredStringArgument(arg, args, index, "a directory path argument");
                    return index + 1;

                case "--enforce":
                    Enforce = true;
                    return index;

                case "--elaborate":
                    ElaborateId = GetRequiredStringArgument(arg, args, index, "a review-set ID argument");
                    return index + 1;

                case "--affected":
                    AffectedFile = GetRequiredAffectedArgument(arg, args, index);
                    return index + 1;

                default:
                    throw new ArgumentException($"Unknown argument '{arg}'");
            }
        }

        /// <summary>
        ///     Gets a required string argument value
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <param name="description">Description of what's required</param>
        /// <returns>Argument value</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when the value is missing or is one of the tool's own option names.
        /// </exception>
        private static string GetRequiredStringArgument(string arg, string[] args, int index, string description)
        {
            // A missing value, or another option of the tool in its place, is a missing value
            if (index >= args.Length || KnownOptions.Contains(args[index]))
            {
                throw new ArgumentException($"{arg} requires {description}");
            }

            return args[index];
        }

        /// <summary>
        ///     Gets the required <c>--affected</c> value: a changed-files filename or <c>-</c>.
        ///     Empty, whitespace-only, and <c>--</c>-prefixed (option-like) values are rejected.
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>Argument value</returns>
        private static string GetRequiredAffectedArgument(string arg, string[] args, int index)
        {
            const string description = "a changed-files filename or '-' argument";
            var value = GetRequiredStringArgument(arg, args, index, description);
            if (string.IsNullOrWhiteSpace(value) || value.StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"{arg} requires {description}");
            }

            return value;
        }

        /// <summary>
        ///     Gets a required integer argument value
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>Integer argument value</returns>
        private static int GetRequiredIntArgument(string arg, string[] args, int index)
        {
            var value = GetRequiredStringArgument(arg, args, index, "a positive integer argument");
            if (!int.TryParse(value, out var intValue) || intValue < 1)
            {
                throw new ArgumentException($"{arg} requires a positive integer argument");
            }

            return intValue;
        }
    }

    /// <summary>
    ///     Writes a line of output to the console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The message to write.</param>
    public void WriteLine(string message)
    {
        // Write to console unless silent mode is enabled
        if (!Silent)
        {
            Console.WriteLine(message);
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Writes an error message to the error console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The error message to write.</param>
    /// <param name="alwaysWriteToConsole">
    ///     When <see langword="true" />, the message is written to the error console even when
    ///     silent mode is enabled.
    /// </param>
    /// <remarks>
    /// Calling this method permanently sets an internal error flag, causing
    /// <see cref="ExitCode"/> to return 1 for the remainder of the process lifetime.
    /// </remarks>
    public void WriteError(string message, bool alwaysWriteToConsole = false)
    {
        // Mark that we have encountered errors
        _hasErrors = true;

        // Write to error console unless silent mode is enabled (unless forced)
        if (alwaysWriteToConsole || !Silent)
        {
            var previousColor = Console.ForegroundColor;
            try
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.Error.WriteLine(message);
            }
            finally
            {
                Console.ForegroundColor = previousColor;
            }
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Disposes resources used by the Context.
    /// </summary>
    public void Dispose()
    {
        // Close and dispose the log file writer if it exists
        _logWriter?.Dispose();
        _logWriter = null;
    }
}
