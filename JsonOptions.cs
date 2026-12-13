using System.Text.Encodings.Web;
using System.Text.Json;

namespace ResetExplode;

/// <summary>
/// Opções de JSON compartilhadas: criar JsonSerializerOptions a cada
/// gravação descartava o cache de metadados do serializador.
/// </summary>
internal static class JsonOptions
{
    internal static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    internal static readonly JsonSerializerOptions IndentedRelaxed = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}
