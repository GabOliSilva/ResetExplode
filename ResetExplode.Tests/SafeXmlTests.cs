using System.Xml;
using Xunit;

namespace ResetExplode.Tests;

public sealed class SafeXmlTests
{
    [Fact]
    public void Parse_XmlNormalDoPnputil()
    {
        var doc = SafeXml.Parse(
            "<PnpUtil><Driver DriverName=\"oem12.inf\">" +
            "<OriginalName>CH341SER.INF</OriginalName></Driver></PnpUtil>",
            2_000_000);
        Assert.Equal("CH341SER.INF",
            doc.Root!.Element("Driver")!.Element("OriginalName")!.Value);
    }

    [Fact]
    public void Parse_DtdComEntidadeERecusado()
    {
        string xml = "<?xml version=\"1.0\"?>" +
            "<!DOCTYPE r [<!ENTITY xxe SYSTEM \"file:///etc/passwd\">]>" +
            "<r>&xxe;</r>";
        Assert.Throws<XmlException>(() => SafeXml.Parse(xml, 2_000_000));
    }

    [Fact]
    public void Parse_AcimaDoTetoERecusado()
    {
        string xml = "<r>" + new string('a', 5000) + "</r>";
        Assert.Throws<XmlException>(() => SafeXml.Parse(xml, 1000));
    }
}
