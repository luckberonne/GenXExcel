namespace GenXExcel.Studio.Generation;

public static class ProjectWriter
{
    public static void WriteToDisk(IReadOnlyDictionary<string, string> files, string outputDirectory)
    {
        foreach (var (relativePath, content) in files)
        {
            var fullPath = Path.Combine(outputDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, content);
        }
    }
}
