using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace ResetExplode;

/// <summary>
/// As primitivas REAIS do executor do plano (fatia 3C-F2 —
/// desenho em servico-sensores/DESENHO-3C-FINAL.md §3.1):
/// escrita no gerenciador de serviços do Windows por P/Invoke
/// advapi32 puro (a mesma DLL e o mesmo molde da detecção da
/// fatia 3B — nenhum pacote novo), cópia de arquivo por
/// System.IO com a recusa da casa a links no destino e
/// comparação de binários por tamanho + hash SHA-256. Falha de
/// primitiva é exceção (Win32Exception com o erro do Windows,
/// IOException de disco): o executor transforma a mensagem no
/// motivo do passo.
///
/// NADA aqui roda na CI nem nesta entrega: quem exercita a
/// costura é a guarda, com primitivas falsas; estas primitivas
/// entram como código coberto pela guarda de estrutura/
/// compilação e só rodam de verdade na instância elevada, pela
/// fiação da fatia 3C-F3, com o Gabriel presente. A leitura de
/// estado (ReadServiceStatus) reaproveita a detecção SCM da 3B
/// pelo acessor interno do SensorMonitor — um retrato só do
/// serviço, sem duplicar P/Invoke de consulta.
/// </summary>
internal sealed class SensorServiceScmPrimitives : ISensorServicePrimitives
{
    private const string ServiceName = SensorServiceInstallPlan.ServiceName;

    /// <summary>Nome de exibição do serviço na lista do Windows.</summary>
    private const string ServiceDisplayName = "Serviço de sensores do RESET EXPLODE";

    /// <summary>Descrição do serviço (ChangeServiceConfig2W):
    /// o que ele faz, dito na cara — só lê sensores e repassa
    /// ao aplicativo; não recebe comandos nem lê dados do
    /// usuário.</summary>
    private const string ServiceDescriptionText =
        "Lê os sensores do PC (temperatura e consumo da CPU) e repassa as leituras ao RESET EXPLODE, "
        + "para o aplicativo mostrar a CPU sem precisar rodar como administrador. Só leitura: "
        + "não recebe comandos e não acessa arquivos nem dados do usuário.";

    public SensorServiceStatus ReadServiceStatus() =>
        SensorMonitor.DetectServiceStatus();

    /// <summary>
    /// Identidade por CONTEÚDO: destino ausente ou tamanho
    /// diferente já separa; mesmo tamanho decide pelo hash
    /// SHA-256 dos dois arquivos. O atalho de caminho (a origem
    /// já É o destino, caso de quem abriu a cópia de Program
    /// Files como app) responde igual sem abrir arquivo nenhum —
    /// copiar um executável sobre si mesmo falharia à toa.
    /// </summary>
    public bool BinariesMatch(string sourcePath, string destinationPath)
    {
        var source = new FileInfo(sourcePath);
        var destination = new FileInfo(destinationPath);
        if (!source.Exists || !destination.Exists)
            return false;
        if (source.Length != destination.Length)
            return false;
        if (string.Equals(source.FullName, destination.FullName,
                StringComparison.OrdinalIgnoreCase))
            return true;
        using var sourceStream = source.OpenRead();
        using var destinationStream = destination.OpenRead();
        byte[] sourceHash = SHA256.HashData(sourceStream);
        byte[] destinationHash = SHA256.HashData(destinationStream);
        return sourceHash.AsSpan().SequenceEqual(destinationHash);
    }

    /// <summary>
    /// Copia o binário pra pasta protegida, criando a pasta se
    /// faltar. Destino (pasta ou arquivo) que é LINK
    /// (junction/symlink) é recusado antes de gravar qualquer
    /// byte — precedente da casa (AppSettings.EnsureNotLinkFile):
    /// binário de serviço SYSTEM atrás de link seria buraco de
    /// escalada de privilégio.
    /// </summary>
    public void CopyBinary(string sourcePath, string destinationPath)
    {
        string folder = Path.GetDirectoryName(destinationPath)!;
        Directory.CreateDirectory(folder);
        RefuseLink(folder);
        if (File.Exists(destinationPath))
            RefuseLink(destinationPath);
        File.Copy(sourcePath, destinationPath, overwrite: true);
    }

    /// <summary>
    /// Registra o serviço no SCM com os parâmetros do registro
    /// fechado: processo próprio, erro normal, início automático
    /// quando o registro pede, ImagePath dele e a conta
    /// LocalSystem (lpServiceStartName null, a convenção do
    /// Win32 pra conta do sistema). Depois do registro, grava a
    /// descrição em português; falha SÓ da descrição não derruba
    /// a criação — fica registrada no log.
    /// </summary>
    public void CreateService(SensorServiceRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        IntPtr scm = OpenScManager(ScManagerCreateService);
        try
        {
            IntPtr service = CreateServiceW(
                scm, registration.ServiceName, ServiceDisplayName,
                ServiceAllAccess, ServiceWin32OwnProcess,
                registration.AutomaticStart ? ServiceAutoStart : ServiceDemandStart,
                ServiceErrorNormal, registration.ImagePath,
                null, IntPtr.Zero, null,
                string.Equals(registration.Account, "LocalSystem",
                    StringComparison.Ordinal)
                    ? null
                    : registration.Account,
                null);
            if (service == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                TrySetDescription(service);
            }
            finally
            {
                CloseServiceHandle(service);
            }
        }
        finally
        {
            CloseServiceHandle(scm);
        }
    }

    /// <summary>Inicia o serviço. "Já está rodando" (1056) não é
    /// falha: a espera de estado do executor é quem confirma o
    /// Running — a primitiva só não pode mentir o contrário.</summary>
    public void StartService()
    {
        IntPtr scm = OpenScManager(ScManagerConnect);
        try
        {
            IntPtr service = OpenServiceHandle(scm, ServiceStart | ServiceQueryStatus);
            try
            {
                if (!StartServiceW(service, 0, IntPtr.Zero))
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error != ErrorServiceAlreadyRunning)
                        throw new Win32Exception(error);
                }
            }
            finally
            {
                CloseServiceHandle(service);
            }
        }
        finally
        {
            CloseServiceHandle(scm);
        }
    }

    /// <summary>Para o serviço. "Não está ativo" (1062) não é
    /// falha: a espera de estado confirma o Stopped.</summary>
    public void StopService()
    {
        IntPtr scm = OpenScManager(ScManagerConnect);
        try
        {
            IntPtr service = OpenServiceHandle(scm, ServiceStop | ServiceQueryStatus);
            try
            {
                if (!ControlService(service, ServiceControlStop, out _))
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error != ErrorServiceNotActive)
                        throw new Win32Exception(error);
                }
            }
            finally
            {
                CloseServiceHandle(service);
            }
        }
        finally
        {
            CloseServiceHandle(scm);
        }
    }

    /// <summary>Apaga o serviço do SCM. "Já marcado pra
    /// exclusão" (1072) não é falha: o serviço some do mesmo
    /// jeito quando o último handle fechar.</summary>
    public void DeleteService()
    {
        IntPtr scm = OpenScManager(ScManagerConnect);
        try
        {
            IntPtr service = OpenServiceHandle(scm, DeleteAccess);
            try
            {
                if (!DeleteServiceNative(service))
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error != ErrorServiceMarkedForDeletion)
                        throw new Win32Exception(error);
                }
            }
            finally
            {
                CloseServiceHandle(service);
            }
        }
        finally
        {
            CloseServiceHandle(scm);
        }
    }

    /// <summary>Remove a pasta do binário do serviço, com o
    /// conteúdo. Pasta ausente é no-op; pasta que é LINK é
    /// recusada (apagar recursivo atrás de junction é o risco
    /// que a recusa da casa existe pra evitar).</summary>
    public void RemoveFolder(string folderPath)
    {
        if (!Directory.Exists(folderPath))
            return;
        RefuseLink(folderPath);
        Directory.Delete(folderPath, recursive: true);
    }

    // Recusa de link no molde da casa: reparse point no caminho
    // de destino aborta a primitiva ANTES de tocar no alvo.
    private static void RefuseLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException(
                $"'{Path.GetFileName(path)}' é um link (junction/symlink); por segurança, "
                + "o binário do serviço não usa destino ligado. Remova o link e tente de novo.");
        }
    }

    // A descrição é cosmética: falha dela fica no log e a
    // criação segue — derrubar o registro inteiro por causa do
    // texto explicativo repetiria o erro pelo avesso.
    private static void TrySetDescription(IntPtr service)
    {
        var description = new ServiceDescription
        {
            Description = ServiceDescriptionText,
        };
        if (!ChangeServiceConfig2W(service, ServiceConfigDescription, ref description))
        {
            AppLog.Warn("sensores",
                $"O serviço de sensores foi criado, mas o Windows recusou gravar a descrição dele (erro {Marshal.GetLastWin32Error()}).");
        }
    }

    private static IntPtr OpenScManager(uint desiredAccess)
    {
        IntPtr scm = OpenSCManager(null, null, desiredAccess);
        return scm != IntPtr.Zero
            ? scm
            : throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    private static IntPtr OpenServiceHandle(IntPtr scm, uint desiredAccess)
    {
        IntPtr service = OpenService(scm, ServiceName, desiredAccess);
        return service != IntPtr.Zero
            ? service
            : throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    // ---- constantes do SCM (advapi32) ----

    private const uint ScManagerConnect = 0x0001;
    private const uint ScManagerCreateService = 0x0002;

    private const uint ServiceQueryStatus = 0x0004;
    private const uint ServiceStart = 0x0010;
    private const uint ServiceStop = 0x0020;
    private const uint DeleteAccess = 0x00010000;
    private const uint ServiceAllAccess = 0x000F01FF;

    private const uint ServiceWin32OwnProcess = 0x00000010;
    private const uint ServiceAutoStart = 0x00000002;
    private const uint ServiceDemandStart = 0x00000003;
    private const uint ServiceErrorNormal = 0x00000001;

    private const uint ServiceControlStop = 0x00000001;
    private const uint ServiceConfigDescription = 0x00000001;

    private const int ErrorServiceNotActive = 1062;
    private const int ErrorServiceAlreadyRunning = 1056;
    private const int ErrorServiceMarkedForDeletion = 1072;

    /// <summary>SERVICE_STATUS do Win32 (o ControlService a
    /// preenche; aqui só o preenchimento importa).</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        internal uint ServiceType;
        internal uint CurrentState;
        internal uint ControlsAccepted;
        internal uint Win32ExitCode;
        internal uint ServiceSpecificExitCode;
        internal uint CheckPoint;
        internal uint WaitHint;
    }

    /// <summary>SERVICE_DESCRIPTIONW do Win32: só o texto.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ServiceDescription
    {
        [MarshalAs(UnmanagedType.LPWStr)]
        internal string? Description;
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenSCManager(
        string? machineName, string? databaseName, uint desiredAccess);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenService(
        IntPtr scManager, string serviceName, uint desiredAccess);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateServiceW(
        IntPtr scManager, string serviceName, string displayName,
        uint desiredAccess, uint serviceType, uint startType,
        uint errorControl, string binaryPathName,
        string? loadOrderGroup, IntPtr tagId, string? dependencies,
        string? serviceStartName, string? password);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ChangeServiceConfig2W(
        IntPtr service, uint infoLevel, ref ServiceDescription info);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool StartServiceW(
        IntPtr service, uint numServiceArgs, IntPtr serviceArgs);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ControlService(
        IntPtr service, uint control, out ServiceStatus serviceStatus);

    [DllImport("advapi32.dll", SetLastError = true, EntryPoint = "DeleteService")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteServiceNative(IntPtr service);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseServiceHandle(IntPtr handle);
}
