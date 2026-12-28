using LotusECMLogger.Services;

namespace LotusECMLogger.Tests
{
    /// <summary>
    /// Where the Logging Config editor saves a configuration. Installed under Program Files the shipped ones cannot be
    /// written, so saving one writes a copy of the same name to the user's folder, which then replaces it.
    /// </summary>
    public sealed class LoggingConfigSavePathTests
    {
        private static readonly string Root = Path.Combine(Path.GetTempPath(), "LotusECMLogger.Tests", "save-path");
        private static readonly string UserDirectory = Path.Combine(Root, "Documents", "LotusECMLogger", "config", "obdLogger");
        private static readonly string ShippedDirectory = Path.Combine(Root, "Program Files", "LotusECMLogger", "config", "obdLogger");

        [Fact]
        public void ShippedConfigurationIsSavedAsACopyInTheUserFolder()
        {
            string shipped = Path.Combine(ShippedDirectory, "lotus-ecm-fast.json");

            Assert.Equal(Path.Combine(UserDirectory, "lotus-ecm-fast.json"),
                LoggingConfigFileService.GetSavePath(shipped, UserDirectory));
        }

        [Fact]
        public void SavedConfigurationIsSavedInPlace()
        {
            string saved = Path.Combine(UserDirectory, "my-config.json");

            Assert.Equal(saved, LoggingConfigFileService.GetSavePath(saved, UserDirectory));
        }

        [Fact]
        public void FolderComparisonIgnoresCaseAndATrailingSeparator()
        {
            string saved = Path.Combine(UserDirectory.ToUpperInvariant(), "my-config.json");

            Assert.Equal(Path.GetFullPath(saved),
                LoggingConfigFileService.GetSavePath(saved, UserDirectory + Path.DirectorySeparatorChar));
        }

        [Fact]
        public void ConfigurationInASubfolderOfTheUserFolderIsSavedInPlace()
        {
            string nested = Path.Combine(UserDirectory, "track", "my-config.json");

            Assert.Equal(nested, LoggingConfigFileService.GetSavePath(nested, UserDirectory));
        }

        [Fact]
        public void FolderNamedLikeTheUserFolderIsNotInsideIt()
        {
            string sibling = Path.Combine(UserDirectory + "-old", "my-config.json");

            Assert.Equal(Path.Combine(UserDirectory, "my-config.json"),
                LoggingConfigFileService.GetSavePath(sibling, UserDirectory));
        }
    }
}
