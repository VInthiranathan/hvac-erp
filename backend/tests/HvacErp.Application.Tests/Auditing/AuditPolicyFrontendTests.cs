using System.Text.Json;
using System.Text.RegularExpressions;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence.Auditing;

namespace HvacErp.Application.Tests.Auditing;

/// <summary>
/// The SPA's audit trail screen names the audited kinds of row and the actions itself (its filters
/// and labels): these tests keep <c>audit.model.ts</c> and the en / it translations in step with
/// <see cref="AuditPolicy"/> and <see cref="AuditAction"/>, so a newly audited entity cannot reach the
/// screen without a filter entry and a label.
/// </summary>
public partial class AuditPolicyFrontendTests
{
    private static readonly string Frontend = Path.Combine(RepositoryRoot(), "frontend");

    [Fact]
    public void The_screen_offers_every_audited_kind_of_row_and_no_other()
    {
        var model = File.ReadAllText(Path.Combine(Frontend, "src", "app", "core", "models", "audit.model.ts"));

        Assert.Equal(
            AuditPolicy.All.Select(e => e.Type.Name).Order(StringComparer.Ordinal),
            ConstArray(model, "AUDITED_ENTITY_TYPES").Order(StringComparer.Ordinal));
        Assert.Equal(Enum.GetNames<AuditAction>(), ConstArray(model, "AUDIT_ACTIONS"));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    public void Every_audited_kind_of_row_and_action_has_a_label(string language)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(Frontend, "public", "i18n", $"{language}.json")));
        var audit = document.RootElement.GetProperty("audit");

        foreach (var name in AuditPolicy.All.Select(e => e.Type.Name))
        {
            Assert.True(
                audit.GetProperty("entities").TryGetProperty(name, out var label) && !string.IsNullOrWhiteSpace(label.GetString()),
                $"audit.entities.{name} is missing from {language}.json.");
        }
        foreach (var action in Enum.GetNames<AuditAction>())
        {
            Assert.True(
                audit.GetProperty("actions").TryGetProperty(action, out var label) && !string.IsNullOrWhiteSpace(label.GetString()),
                $"audit.actions.{action} is missing from {language}.json.");
        }
    }

    /// <summary>The quoted names of <c>export const {name} = [ … ] as const</c>.</summary>
    private static List<string> ConstArray(string source, string name)
    {
        var match = Regex.Match(source, $@"export const {name} = \[(?<items>[^\]]*)\] as const", RegexOptions.Singleline);
        Assert.True(match.Success, $"{name} was not found in audit.model.ts.");
        return [.. QuotedName().Matches(match.Groups["items"].Value).Select(m => m.Groups[1].Value)];
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "frontend")) && Directory.Exists(Path.Combine(directory.FullName, "backend")))
            {
                return directory.FullName;
            }
        }
        throw new InvalidOperationException("The repository root (with frontend/ and backend/) was not found above the test binaries.");
    }

    [GeneratedRegex(@"'(\w+)'")]
    private static partial Regex QuotedName();
}
