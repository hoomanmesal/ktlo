public class DeterminismGuardTests
{
    [Fact] public void Engine_source_uses_no_forbidden_apis()
    {
        var engineDir = Path.Combine(FindRepoRoot(), "src", "Ktlo.Engine");
        var violations = new List<string>();
        foreach (var path in Directory.GetFiles(engineDir, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            if (path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
            violations.AddRange(FindViolations(Path.GetRelativePath(engineDir, path), File.ReadAllLines(path)));
        }
        Assert.True(violations.Count == 0, "Forbidden APIs in the engine:\n" + string.Join("\n", violations));
    }

    [Fact] public void Guard_names_file_and_line_of_a_forbidden_token()
    {
        var found = FindViolations("Game.cs", ["int a = 1;", "var now = DateTime.Now;"]);
        Assert.Equal(["Game.cs:2: DateTime"], found);
    }

    [Fact] public void Guard_passes_clean_lines() => Assert.Empty(FindViolations("Game.cs", ["int a = 1;", "ulong h = 0;"]));

    static readonly string[] Forbidden =
    [
        "DateTime", "Stopwatch", "TickCount", "Random.Shared", "new Random", "double ", "float ",
        "Math.Pow", "Math.Exp", "Math.Log", "Math.Sqrt", "Math.Sin", "Math.Cos",
        "Console.", "File.", "Thread", "Task.", "Dictionary<", "HashSet<",
    ];

    static List<string> FindViolations(string file, string[] lines)
    {
        var found = new List<string>();
        for (int i = 0; i < lines.Length; i++)
            foreach (var token in Forbidden)
                if (lines[i].Contains(token, StringComparison.Ordinal))
                    found.Add($"{file}:{i + 1}: {token}");
        return found;
    }

    static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Ktlo.slnx"))) return dir.FullName;
        throw new InvalidOperationException("Ktlo.slnx not found above " + AppContext.BaseDirectory);
    }
}
