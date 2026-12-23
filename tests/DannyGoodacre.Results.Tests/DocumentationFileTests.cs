using System.Xml.Linq;

namespace DannyGoodacre.Results.Tests;

public sealed class DocumentationFileTests
{
    private static readonly XDocument Documentation =
        XDocument.Load(Path.ChangeExtension(typeof(Success<>).Assembly.Location, ".xml"));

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
    public void MapFailure_HasItsSummaryOnTheMethodCallersSee()
    {
        var mapFailure = Assert.Single(Members, member => ((string?)member.Attribute("name"))?.StartsWith("M:DannyGoodacre.Results.ResultExtensions.MapFailure``1(") == true);

        Assert.StartsWith("Converts", mapFailure.Element("summary")?.Value.Trim());
        Assert.NotNull(mapFailure.Element("exception"));
    }

    [Fact]
    public void TryGetValue_HasTheReceiverDocsOnTheMethodCallersSee()
    {
        var members = Members
            .Where(member => ((string?)member.Attribute("name"))?.StartsWith("M:DannyGoodacre.Results.ResultExtensions.TryGetValue``2(") == true)
            .ToList();

        Assert.NotEmpty(members);
        Assert.All(members, member =>
        {
            Assert.Contains(member.Elements("param"), param => (string?)param.Attribute("name") == "result");
            Assert.Contains(member.Elements("typeparam"), typeparam => (string?)typeparam.Attribute("name") == "T");
        });
    }

    [Fact]
    public void MapFailure_HasTheReceiverDocOnTheMethodCallersSee()
    {
        var mapFailure = Assert.Single(Members, member => ((string?)member.Attribute("name"))?.StartsWith("M:DannyGoodacre.Results.ResultExtensions.MapFailure``1(") == true);

        Assert.Contains(mapFailure.Elements("param"), param => (string?)param.Attribute("name") == "result");
    }
}
