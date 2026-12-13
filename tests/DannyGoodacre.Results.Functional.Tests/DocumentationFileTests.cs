using System.Xml.Linq;

namespace DannyGoodacre.Results.Functional.Tests;

public sealed class DocumentationFileTests
{
    private static readonly XDocument Documentation =
        XDocument.Load(Path.ChangeExtension(typeof(FunctionalResultExtensions).Assembly.Location, ".xml"));

    private static IEnumerable<XElement> Members => Documentation.Descendants("member");

    [Fact]
    public void ExtensionMembers_DoNotPointToTheGeneratedExtensionType()
    {
        var pointers = Members
            .Where(member => member.Elements("inheritdoc").Any(inheritdoc => ((string?)inheritdoc.Attribute("cref"))?.Contains("<G>$") == true))
            .Select(member => (string?)member.Attribute("name"));

        Assert.Empty(pointers);
    }

    [Fact]
    public void Map_HasItsSummaryOnTheMethodCallersSee()
    {
        var map = Assert.Single(Members, member => ((string?)member.Attribute("name"))?.StartsWith("M:DannyGoodacre.Results.FunctionalResultExtensions.Map``2(") == true);

        Assert.StartsWith("Runs", map.Element("summary")?.Value.Trim());
        Assert.NotNull(map.Element("param"));
    }
}
