using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace mspdashboard.Host.Tests.Architecture;

public sealed class ModuleBoundaryTests {
    private static readonly string[] ModuleImplementationProjects = [
        "mspdashboard.Core.csproj",
        "mspdashboard.Identity.csproj"
    ];

    private static readonly Regex RawSqlApi = new(
        @"\b(FromSql|FromSqlRaw|FromSqlInterpolated|ExecuteSql|ExecuteSqlRaw|ExecuteSqlInterpolated|ExecuteSqlRawAsync|ExecuteSqlInterpolatedAsync|SqlQuery|SqlQueryRaw|SqlQueryInterpolated)\b",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex RawSqlCommand = new(
        @"\b(MigrationBuilder\.Sql|NpgsqlCommand|SqlCommand|SqliteCommand|DbCommand)\b|\.CommandText\s*=",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex RawSqlLiteral = new(
        "\"\\s*(SELECT|INSERT\\s+INTO|UPDATE\\s+\\w+\\s+SET|DELETE\\s+FROM|DROP\\s+TABLE|ALTER\\s+TABLE|CREATE\\s+TABLE)\\b",
        RegexOptions.CultureInvariant | RegexOptions.Compiled | RegexOptions.IgnoreCase);

    [Fact]
    public void Modules_do_not_reference_another_modules_implementation() {
        var root = FindRepoRoot();
        var projects = Directory.GetFiles(Path.Combine(root, "src", "Modules"), "*.csproj", SearchOption.AllDirectories);
        var violations = new List<string>();

        foreach (var project in projects) {
            var projectName = Path.GetFileName(project);
            if (!ModuleImplementationProjects.Contains(projectName, StringComparer.OrdinalIgnoreCase)) {
                continue;
            }

            var document = XDocument.Load(project);
            foreach (var reference in document.Descendants("ProjectReference")) {
                var include = reference.Attribute("Include")?.Value ?? string.Empty;
                var referenced = Path.GetFileName(include.Replace('\\', '/'));
                if (ModuleImplementationProjects.Contains(referenced, StringComparer.OrdinalIgnoreCase) &&
                    !referenced.Equals(projectName, StringComparison.OrdinalIgnoreCase)) {
                    violations.Add($"{projectName} references {referenced}");
                }
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void Source_does_not_contain_raw_sql() {
        var root = FindRepoRoot();
        var sourceRoot = Path.Combine(root, "src");
        var violations = new List<string>();

        foreach (var file in Directory.GetFiles(sourceRoot, "*.cs", SearchOption.AllDirectories)) {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                file.EndsWith("ModuleBoundaryTests.cs", StringComparison.Ordinal)) {
                continue;
            }

            var text = File.ReadAllText(file);
            if (RawSqlApi.IsMatch(text) || RawSqlCommand.IsMatch(text) || RawSqlLiteral.IsMatch(text)) {
                violations.Add(Path.GetRelativePath(root, file));
            }
        }

        Assert.True(violations.Count == 0, "Raw SQL found in:" + Environment.NewLine + string.Join(Environment.NewLine, violations));
    }

    private static string FindRepoRoot() {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null) {
            if (File.Exists(Path.Combine(directory.FullName, "src", "mspdashboard.slnx"))) {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root from the test output directory.");
    }
}
