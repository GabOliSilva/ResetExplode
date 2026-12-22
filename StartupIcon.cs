using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ResetExplode;

/// <summary>
/// Ícone real do executável de uma entrada da Inicialização (#31 da
/// ficha S11): extraído via SHGetFileInfo e convertido em BitmapSource
/// CONGELADO, porque a varredura (StartupManager.List) roda fora da UI
/// em Task.Run e o resultado atravessa para a thread da janela no
/// modelo. Qualquer falha — caminho vazio, arquivo ausente, sem ícone
/// associado, erro da shell — devolve null e a tela cai no monograma
/// da casa; ícone nunca é motivo para a listagem falhar.
/// </summary>
internal static class StartupIcon
{
    private const uint SHGFI_ICON = 0x000000100;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes,
        ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    internal static ImageSource? Load(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            if (!File.Exists(path)) return null;
            var info = new SHFILEINFO();
            IntPtr result = SHGetFileInfo(path, 0, ref info,
                (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON);
            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;
            try
            {
                var source = Imaging.CreateBitmapSourceFromHIcon(
                    info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            finally { DestroyIcon(info.hIcon); }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("inicializacao",
                "Falha ao extrair o ícone de um programa da inicialização; a linha usa o monograma.", ex);
            return null;
        }
    }
}
