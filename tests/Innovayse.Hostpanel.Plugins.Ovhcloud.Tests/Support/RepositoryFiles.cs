using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

/// <summary>
/// Finds the files of the repository from the test output, so the release and manifest tests read the files that ship.
/// </summary>
internal static class RepositoryFiles
{
    /// <summary>
    /// The folder of the plugin project below <c>src</c>.
    /// </summary>
    public const string ProjectFolder = "Innovayse.Hostpanel.Plugins.Ovhcloud";

    /// <summary>
    /// Finds the repository root: the first folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The absolute path of the root.</returns>
    /// <exception cref="InvalidOperationException">No folder above the test output holds a solution file.</exception>
    public static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>
    /// Builds the path of a file below the repository root.
    /// </summary>
    /// <param name="parts">The path segments below the root.</param>
    /// <returns>The absolute path.</returns>
    public static string FilePath(params string[] parts)
    {
        return Path.Combine([Root(), .. parts]);
    }

    /// <summary>
    /// Builds the path of a file below the plugin project.
    /// </summary>
    /// <param name="parts">The path segments below the project folder.</param>
    /// <returns>The absolute path.</returns>
    public static string ProjectFilePath(params string[] parts)
    {
        return Path.Combine([Root(), "src", ProjectFolder, .. parts]);
    }

    /// <summary>
    /// Reads the manifest as written in the repository.
    /// </summary>
    /// <returns>The text of <c>plugin.json</c>.</returns>
    public static string ReadManifestText()
    {
        return File.ReadAllText(ProjectFilePath("plugin.json"));
    }

    /// <summary>
    /// Parses the manifest as written in the repository.
    /// </summary>
    /// <returns>The document; the caller disposes it.</returns>
    public static JsonDocument ReadManifest()
    {
        return JsonDocument.Parse(ReadManifestText());
    }
}
