using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace ResetExplode;

/// <summary>
/// Leitura de XML externo (resposta da NVIDIA, saída do pnputil) sempre
/// com DTD proibido, sem resolvedor externo e com teto de caracteres:
/// entidade externa/expansão nunca é processada.
/// </summary>
internal static class SafeXml
{
    internal static XDocument Parse(string xml, int maxCharacters)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = maxCharacters,
        };
        using var text = new StringReader(xml);
        using var reader = XmlReader.Create(text, settings);
        return XDocument.Load(reader);
    }
}
