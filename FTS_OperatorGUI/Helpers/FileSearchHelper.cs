using System.IO;

public static class FileSearchHelper
{
    /// <summary>
    /// Search for a file starting from a given file path, walking up directories,
    /// then searching down inside a target folder (e.g. Pictures).
    /// </summary>
    /// <param name="startPath">Full path of the starting file (e.g., TapPlan)</param>
    /// <param name="fileName">File name or pattern (e.g., "*.png" or "image.png")</param>
    /// <param name="targetFolderName">Optional folder name (e.g., "Pictures")</param>
    /// <returns>Full path of the first match, or null if not found</returns>
    public static string? SearchFileUpAndDown(
        string startPath,
        string fileName,
        string targetFolderName = "")
    {
        if (string.IsNullOrWhiteSpace(startPath))
            return null;

        if (!File.Exists(startPath))
            return null;

        string? currentDir = Path.GetDirectoryName(startPath);
        if (string.IsNullOrWhiteSpace(currentDir))
            return null;

        string? rootDir = null;

        // 🔼 Walk UP the directory tree
        while (!string.IsNullOrEmpty(currentDir))
        {
            if (!string.IsNullOrWhiteSpace(targetFolderName))
            {
                string candidate = Path.Combine(currentDir, targetFolderName);
                if (Directory.Exists(candidate))
                {
                    rootDir = currentDir;
                    break;
                }
            }
            else
            {
                rootDir = currentDir;
                break;
            }

            currentDir = Directory.GetParent(currentDir)?.FullName;
        }

        if (string.IsNullOrWhiteSpace(rootDir))
            return null;

        string searchDir = string.IsNullOrWhiteSpace(targetFolderName)
            ? rootDir
            : Path.Combine(rootDir, targetFolderName);

        if (!Directory.Exists(searchDir))
            return null;

        try
        {
            return Directory
                .GetFiles(searchDir, fileName, SearchOption.AllDirectories)
                .FirstOrDefault();
        }
        catch (Exception ex)
        {
#if DEBUG
            Console.WriteLine($"[FileSearchHelper] Error searching '{fileName}': {ex.Message}");
#else
            _ = ex; // This "uses" the variable to silence the warning
#endif
            return null;
        }
    }
}
