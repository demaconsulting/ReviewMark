package ReviewMark_GlobMatcher {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    part def GlobMatcher {
        doc /* File pattern matching using glob syntax. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.ReviewMark/Configuration/GlobMatcher.cs");
            testFiles = ("test/DemaConsulting.ReviewMark.Tests/Configuration/GlobMatcherTests.cs");
            designFiles = ("docs/design/review-mark/configuration/glob-matcher.md");
            verificationFiles = ("docs/verification/review-mark/configuration/glob-matcher.md");
            requirementFiles = ("docs/reqstream/review-mark/configuration/glob-matcher.yaml");
        }
    }

    // Matches include and exclude glob patterns against the repository file tree.
    dependency GlobMatcher to OtsDependencies::FileSystemGlobbing;
}
