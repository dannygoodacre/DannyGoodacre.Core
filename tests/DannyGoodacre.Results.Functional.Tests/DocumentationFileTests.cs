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

    [Theory]
    [InlineData("M:DannyGoodacre.Results.FunctionalResultExtensions.Map``2(DannyGoodacre.Results.IResult{", "result")]
    [InlineData("M:DannyGoodacre.Results.FunctionalResultExtensions.MapAsync``2(System.Threading.Tasks.Task{", "resultTask")]
    public void ExtensionMethods_HaveTheReceiverDocsOnTheMethodCallersSee(string prefix, string receiver)
    {
        var members = Members
            .Where(member => ((string?)member.Attribute("name"))?.StartsWith(prefix) == true)
            .ToList();

        Assert.NotEmpty(members);
        Assert.All(members, member =>
        {
            Assert.Contains(member.Elements("param"), param => (string?)param.Attribute("name") == receiver);
            Assert.Contains(member.Elements("typeparam"), typeparam => (string?)typeparam.Attribute("name") == "T");
        });
    }
}
