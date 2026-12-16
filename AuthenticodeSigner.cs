using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

namespace ResetExplode;

/// <summary>
/// Verificação Authenticode única para todo arquivo baixado ou carregado
/// que pode virar execução (instalador de driver e DLL do SDK Corsair):
/// o Windows confere a assinatura (WinVerifyTrust) e o fabricante precisa
/// ser o nome legal inteiro em CN ou O do certificado. Antes havia
/// duas cópias dessa lógica e o certificado lido nunca era descartado.
/// </summary>
internal static class AuthenticodeSigner
{
    internal sealed record Result(bool IsValid, string Signer, int TrustCode, string? Error);

    /// <summary>Verifica com WinVerifyTrust e leitura real do certificado.</summary>
    internal static Result Verify(
        string path, string publisher, Action<Exception>? onSignerReadError = null) =>
        Verify(path, publisher, WinVerifyTrustFile,
            file => ReadSigner(file, onSignerReadError));

    /// <summary>
    /// Decisão pura com seams injetáveis: confiança inválida recusa sem
    /// ler assinante; assinante ausente ou de outro fabricante recusa.
    /// </summary>
    internal static Result Verify(
        string path,
        string publisher,
        Func<string, int> trustCheck,
        Func<string, string?> signerReader)
    {
        int trust = trustCheck(path);
        if (trust != 0)
            return new Result(false, "", trust,
                $"Assinatura digital inválida ou ausente (0x{trust:X8}).");
        string signer = signerReader(path) ?? "";
        if (!SignerMatches(signer, publisher))
            return new Result(false, signer, trust,
                $"O arquivo está assinado por outro fabricante ({signer}).");
        return new Result(true, signer, trust, null);
    }

    /// <summary>
    /// Assinante esperado só nos campos CN ou O do subject e como nome
    /// legal inteiro: o fabricante como palavra solta no meio de outro
    /// nome ("NVIDIA Fans LLC", "Not NVIDIA Ltd") não prova nada — só
    /// o nome do fabricante, ele com sufixo societário conhecido ou a
    /// razão social conhecida dele (ex.: Corsair Memory, Inc.).
    /// </summary>
    internal static bool SignerMatches(string? signer, string publisher)
    {
        if (string.IsNullOrWhiteSpace(signer) ||
            string.IsNullOrWhiteSpace(publisher)) return false;
        string expected = Normalize(publisher);
        foreach (Match m in Regex.Matches(
                     signer, @"(?:^|,)\s*(?:CN|O)\s*=\s*(""[^""]*""|[^,]*)",
                     RegexOptions.IgnoreCase))
        {
            string value = Normalize(m.Groups[1].Value);
            if (value.Equals(expected, StringComparison.OrdinalIgnoreCase))
                return true;
            if (value.StartsWith(expected, StringComparison.OrdinalIgnoreCase)
                && CorporateSuffixes.Contains(
                    value[expected.Length..].Trim().TrimStart(',').Trim()))
                return true;
            if (KnownLegalNames.TryGetValue(expected, out string[]? names)
                && names.Contains(value, StringComparer.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    // Sufixos societários que podem seguir o nome do fabricante no
    // CN/O sem mudar quem assina. Qualquer outra palavra depois do
    // nome é outra empresa.
    private static readonly HashSet<string> CorporateSuffixes = new(
        StringComparer.OrdinalIgnoreCase)
    {
        "Corporation", "Corp", "Inc", "LLC", "Ltd", "Limited",
        "Company", "Co", "GmbH", "S.A", "S.A. de C.V",
    };

    // Razões sociais conhecidas que não são o nome do fabricante mais
    // sufixo. A forma cortada na vírgula entra porque subject sem
    // aspas ("CN=Corsair Memory, Inc.") é lido até a vírgula.
    private static readonly Dictionary<string, string[]> KnownLegalNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Corsair"] = new[]
            {
                "Corsair Memory", "Corsair Memory, Inc", "Corsair Memory Inc",
            },
        };

    /// <summary>Aspas, espaços repetidos e ponto final não mudam o nome.</summary>
    private static string Normalize(string value) =>
        Regex.Replace(value.Trim().Trim('"').Trim(), @"\s+", " ")
            .TrimEnd('.').Trim();

    private static string? ReadSigner(string path, Action<Exception>? onError)
    {
        try
        {
// SYSLIB0057: esta leitura é o caminho no .NET 8; a substituta
            // (X509CertificateLoader) só existe no .NET 9+. Revisitar na
            // decisão do destino do .NET 8.
#pragma warning disable SYSLIB0057
            using var cert = X509Certificate.CreateFromSignedFile(path);
            using var cert2 = new X509Certificate2(cert);
            return cert2.Subject;
#pragma warning restore SYSLIB0057
        }
        catch (Exception ex)
        {
            onError?.Invoke(ex);
            return null;
        }
    }

    // ---- WinVerifyTrust (verificação feita pelo próprio Windows) ----
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false)]
    private static extern int WinVerifyTrust(
        IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID,
        ref WINTRUST_DATA pWVTData);

    internal static int WinVerifyTrustFile(string path)
    {
        var file = new WINTRUST_FILE_INFO { pcwszFilePath = path };
        file.cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>();
        IntPtr pFile = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
        try
        {
            Marshal.StructureToPtr(file, pFile, false);
            var data = new WINTRUST_DATA
            {
                dwUIChoice = 2,          // WTD_UI_NONE
                fdwRevocationChecks = 1, // WTD_REVOKE_WHOLECHAIN
                dwUnionChoice = 1,       // WTD_CHOICE_FILE
                pFile = pFile,
                dwStateAction = 0,       // WTD_STATEACTION_IGNORE
                dwProvFlags = 0x40,      // WTD_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT
            };
            data.cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>();
            return WinVerifyTrust(new IntPtr(-1),
                new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"), ref data);
        }
        finally
        {
            Marshal.DestroyStructure<WINTRUST_FILE_INFO>(pFile);
            Marshal.FreeHGlobal(pFile);
        }
    }
}
