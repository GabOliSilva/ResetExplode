using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace ResetExplode;

/// <summary>
/// Hospedagem do serviço leitor de sensores no PRÓPRIO binário
/// (fatia 3C-F1 do serviço de sensores — desenho em
/// servico-sensores/DESENHO-3C-FINAL.md §1.1 rota (b) e §2): o
/// gerenciador de serviços do Windows (SCM) lança este executável
/// com o token fechado --sensor-service e o App.OnStartup despacha
/// para cá, antes de qualquer janela ou mutex. O processo do
/// serviço roda como LocalSystem, sem interface: ele conecta no
/// despachante de serviços (StartServiceCtrlDispatcherW, P/Invoke
/// advapi32 puro — a mesma DLL da detecção da fatia 3B, nenhum
/// pacote novo) e a rotina principal hospeda o SensorServiceCore
/// já mergeado sobre o monitor sempre-local da fábrica
/// SensorMonitor.CreateForServiceHost, publicando os lotes no
/// pipe que o aplicativo do usuário lê sem elevação.
///
/// Superfície declarada exata { Run, RunBody }, na régua do
/// núcleo e do publicador: Run() é a entrada do modo-serviço
/// (devolve o código de saída do processo); RunBody é o corpo em
/// processo — monta o núcleo real ligando o coletor ao monitor
/// com a sequência do próprio serviço (começa em 1), inicia o
/// núcleo e bloqueia até o sinal de parada, quando para o núcleo.
/// RunBody NÃO descarta o monitor nem o publicador: quem criou,
/// dispõe. O despachante, a ServiceMain, o handler de controle e
/// os P/Invokes moram nos tipos aninhados privados — o despachante
/// em si não roda em CI (o runner não registra serviço); a
/// validação dele é manual, no PC do Gabriel.
/// </summary>
internal static class SensorServiceHost
{
    /// <summary>
    /// Entrada do modo-serviço: conecta no despachante do SCM e
    /// bloqueia até o serviço parar. Devolve 0 numa parada normal;
    /// se o despachante falhar (executável lançado à mão com o
    /// token, fora do SCM — erro 1063), registra o motivo no log,
    /// escreve no erro padrão e devolve 2, o código de falha dos
    /// modos sem janela da casa: o processo sai, nunca abre a
    /// janela com esse argumento.
    /// </summary>
    internal static int Run()
    {
        using var runtime = new ServiceRuntime();
        return runtime.Run();
    }

    /// <summary>
    /// Corpo do serviço em processo: monta o SensorServiceCore
    /// real com o coletor ligado a monitor.CollectCycleBatch (a
    /// sequência é do serviço: começa em 1 e sobe a cada ciclo),
    /// inicia o núcleo e bloqueia até o sinal de parada; ao sair,
    /// para o núcleo — e com ele o publicador: quem lê pelo pipe
    /// passa a receber "sem lote". Não descarta o monitor nem o
    /// publicador (quem os criou é quem dispõe).
    /// </summary>
    // A ordem dos parâmetros é o contrato fixado pela guarda da
    // fatia (recursos, sinal de parada, cadência): o token não vai
    // por último porque o intervalo é configuração do corpo, não
    // um segundo sinal — CA1068 suprimido neste método, no molde
    // da supressão justificada da casa (MainWindow/CA1001).
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design", "CA1068:CancellationToken parameters must come last",
        Justification = "Assinatura é o contrato da hospedagem fixado pela guarda da fatia 3C-F1: recursos, sinal de parada e cadência, nesta ordem.")]
    internal static void RunBody(
        SensorMonitor monitor,
        SensorPipePublisher publisher,
        CancellationToken stopToken,
        TimeSpan collectInterval)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        ArgumentNullException.ThrowIfNull(publisher);
        long sequence = 0;
        var core = new SensorServiceCore(
            () => monitor.CollectCycleBatch(++sequence),
            publisher, collectInterval);
        core.Start();
        try
        {
            // Espera em fatias, na régua da cerca da casa (WaitOne
            // sem teto é proibido: uma espera infinita não observa
            // cancelamento nem prazo): cada fatia acorda no sinal
            // de parada e o laço confere o cancelamento ao sair.
            WaitHandle waitHandle = stopToken.WaitHandle;
            while (!stopToken.IsCancellationRequested)
            {
                if (waitHandle.WaitOne(100))
                    break;
            }
        }
        finally
        {
            core.Stop();
        }
    }

    // A máquina do serviço Windows: despachante, ServiceMain,
    // handler de controle e publicação de estado. Vive aninhada
    // para a superfície do host continuar exatamente { Run,
    // RunBody }. É descartável porque guarda a fonte de
    // cancelamento do sinal de parada (CA1001): quem a cria (o
    // Run) a dispõe quando o despachante devolve o controle.
    private sealed class ServiceRuntime : IDisposable
    {
        private readonly CancellationTokenSource _stop = new();
        private readonly Advapi32.ServiceControlHandler _handler;
        private IntPtr _statusHandle;
        private uint _currentState = Advapi32.ServiceStopped;
        private uint _checkPoint;
        private int _exitCode;

        internal ServiceRuntime() => _handler = Handler;

        internal int Run()
        {
            var main = new Advapi32.ServiceMainCallback(ServiceMain);
            var table = new[]
            {
                new Advapi32.ServiceTableEntry
                {
                    Name = SensorServiceInstallPlan.ServiceName,
                    ServiceMain = Marshal.GetFunctionPointerForDelegate(main),
                },
                default,
            };
            if (!Advapi32.StartServiceCtrlDispatcherW(table))
            {
                int error = Marshal.GetLastWin32Error();
                AppLog.Error("sensores",
                    $"O modo-serviço não conseguiu falar com o gerenciador de serviços do Windows (erro {error}); o processo sai sem abrir janela.");
                Console.Error.WriteLine(
                    "O modo-serviço de sensores só roda lançado pelo Windows (erro " + error + ").");
                return 2;
            }
            GC.KeepAlive(main);
            return _exitCode;
        }

        public void Dispose() => _stop.Dispose();

        // Rotina principal do serviço (thread do despachante):
        // registra o handler, anuncia START_PENDING, monta a
        // pilha (a abertura do hardware leva segundos — a janela
        // do START_PENDING cobre isso), anuncia RUNNING e espera
        // o corpo terminar com o sinal de parada. Falha ao montar
        // ou durante o corpo: STOPPED com código de saída
        // diferente de zero e registro no log — o SCM mostra o
        // serviço como falho, a detecção devolve Stopped e o app
        // degrada para a coleta local. Nada de serviço "rodando"
        // sem publicar.
        private void ServiceMain(uint argc, IntPtr argv)
        {
            _statusHandle = Advapi32.RegisterServiceCtrlHandlerExW(
                SensorServiceInstallPlan.ServiceName, _handler, IntPtr.Zero);
            if (_statusHandle == IntPtr.Zero)
            {
                _exitCode = 2;
                AppLog.Error("sensores",
                    "O serviço de sensores não conseguiu registrar o canal de controle no Windows; o serviço não inicia.");
                return;
            }
            ReportStatus(Advapi32.ServiceStartPending, win32ExitCode: 0, waitHint: 30000);
            SensorMonitor? monitor = null;
            try
            {
                monitor = SensorMonitor.CreateForServiceHost();
                monitor.OpenAsync().GetAwaiter().GetResult();
                var publisher = new SensorPipePublisher();
                Task body = Task.Run(() => SensorServiceHost.RunBody(
                    monitor, publisher, _stop.Token, TimeSpan.FromSeconds(1)));
                ReportStatus(Advapi32.ServiceRunning, win32ExitCode: 0, waitHint: 0);
                body.GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                _exitCode = 1;
                AppLog.Error("sensores",
                    "O serviço de sensores falhou e vai parar; o aplicativo segue na coleta local.", ex);
                ReportStatus(Advapi32.ServiceStopped, win32ExitCode: 1, waitHint: 0);
                return;
            }
            finally
            {
                monitor?.Dispose();
            }
            ReportStatus(Advapi32.ServiceStopped, win32ExitCode: 0, waitHint: 0);
        }

        // Handler de controle do SCM: STOP e SHUTDOWN anunciam
        // STOP_PENDING e ligam o cancelamento que encerra o
        // RunBody; INTERROGATE republica o estado atual; qualquer
        // outro controle é recusado com ERROR_CALL_NOT_IMPLEMENTED.
        private uint Handler(uint control, uint eventType, IntPtr eventData, IntPtr context)
        {
            switch (control)
            {
                case Advapi32.ServiceControlStop:
                case Advapi32.ServiceControlShutdown:
                    ReportStatus(Advapi32.ServiceStopPending, win32ExitCode: 0, waitHint: 30000);
                    _stop.Cancel();
                    return Advapi32.NoError;
                case Advapi32.ServiceControlInterrogate:
                    ReportStatus(_currentState, win32ExitCode: 0, waitHint: 0);
                    return Advapi32.NoError;
                default:
                    return Advapi32.ErrorCallNotImplemented;
            }
        }

        // Publica o estado no SCM. Aceita STOP/SHUTDOWN só com o
        // serviço rodando; o ponto de verificação só anda nos
        // estados pendentes (parado/rodando vão com zero, como o
        // SCM espera).
        private void ReportStatus(uint state, uint win32ExitCode, uint waitHint)
        {
            _currentState = state;
            if (_statusHandle == IntPtr.Zero) return;
            var status = new Advapi32.ServiceStatus
            {
                ServiceType = Advapi32.ServiceWin32OwnProcess,
                CurrentState = state,
                ControlsAccepted = state == Advapi32.ServiceRunning
                    ? Advapi32.ServiceAcceptStop | Advapi32.ServiceAcceptShutdown
                    : 0,
                Win32ExitCode = win32ExitCode,
                ServiceSpecificExitCode = 0,
                CheckPoint = state is Advapi32.ServiceRunning or Advapi32.ServiceStopped
                    ? 0
                    : ++_checkPoint,
                WaitHint = waitHint,
            };
            Advapi32.SetServiceStatus(_statusHandle, ref status);
        }
    }

    // Interop do SCM (advapi32, SetLastError, no precedente da
    // detecção da fatia 3B em SensorMonitor): despachante,
    // registro do handler e publicação de estado — P/Invoke puro,
    // nenhum pacote novo.
    private static class Advapi32
    {
        internal const uint ServiceWin32OwnProcess = 0x00000010;

        internal const uint ServiceStopped = 0x00000001;
        internal const uint ServiceStartPending = 0x00000002;
        internal const uint ServiceStopPending = 0x00000003;
        internal const uint ServiceRunning = 0x00000004;

        internal const uint ServiceControlStop = 0x00000001;
        internal const uint ServiceControlInterrogate = 0x00000004;
        internal const uint ServiceControlShutdown = 0x00000005;

        internal const uint ServiceAcceptStop = 0x00000001;
        internal const uint ServiceAcceptShutdown = 0x00000004;

        internal const uint NoError = 0;
        internal const uint ErrorCallNotImplemented = 120;

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        internal delegate void ServiceMainCallback(uint argc, IntPtr argv);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        internal delegate uint ServiceControlHandler(
            uint control, uint eventType, IntPtr eventData, IntPtr context);

        /// <summary>SERVICE_TABLE_ENTRYW do Win32: nome do
        /// serviço + ponteiro da rotina principal; a tabela
        /// termina numa entrada toda zero.</summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct ServiceTableEntry
        {
            [MarshalAs(UnmanagedType.LPWStr)]
            internal string? Name;
            internal IntPtr ServiceMain;
        }

        /// <summary>SERVICE_STATUS do Win32.</summary>
        [StructLayout(LayoutKind.Sequential)]
        internal struct ServiceStatus
        {
            internal uint ServiceType;
            internal uint CurrentState;
            internal uint ControlsAccepted;
            internal uint Win32ExitCode;
            internal uint ServiceSpecificExitCode;
            internal uint CheckPoint;
            internal uint WaitHint;
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool StartServiceCtrlDispatcherW(
            ServiceTableEntry[] serviceTable);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern IntPtr RegisterServiceCtrlHandlerExW(
            string serviceName, ServiceControlHandler handler, IntPtr context);

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetServiceStatus(
            IntPtr serviceStatusHandle, ref ServiceStatus serviceStatus);
    }
}
