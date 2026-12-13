using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

namespace ResetExplode;

/// <summary>
/// Verificação Authenticode única para todo arquivo baixado ou carregado
/// que pode virar execução (instalador de driver e DLL do SDK Corsair):
/// o Windows confere a assinatura (WinVerifyTrust) e o fabricante precisa
/// aparecer como palavra inteira em CN ou O do certificado. Antes havia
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
    /// Assinante esperado só nos campos CN ou O do subject (palavra
    /// inteira): o nome do fabricante em outro campo (ex.: OU, L) não
    /// vale como prova.
    /// </summary>
    internal static bool SignerMatches(string? signer, string publisher)
    {
        if (string.IsNullOrWhiteSpace(signer) ||
            string.IsNullOrWhiteSpace(publisher)) return false;
        foreach (Match m in Regex.Matches(
                     signer, @"(?:^|,)\s*(?:CN|O)\s*=\s*(""[^""]*""|[^,]*)",
                     RegexOptions.IgnoreCase))
        {
            string value = m.Groups[1].Value.Trim().Trim('"');
            if (Regex.IsMatch(value,
                    @"(?<![A-Za-z])" + Regex.Escape(publisher) + @"(?![A-Za-z])",
                    RegexOptions.IgnoreCase))
                return true;
        }
        return false;
    }

    private static string? ReadSigner(string path, Action<Exception>? onError)
    {
        try
        {
// SYSLIB0057: CreateFromSignedFile é o caminho no .NET 8; a substituta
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
