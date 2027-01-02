using System;
using System.Threading;
using System.Threading.Tasks;

namespace ResetExplode;

/// <summary>
/// Núcleo hospedável do serviço leitor de sensores (fatia
/// 3C-NÚCLEO do serviço de sensores — desenho em
/// servico-sensores/MAPA.md §2.1): o laço que coleta os lotes de
/// sensores e os publica no pipe pelo <see cref="SensorPipePublisher"/>
/// real da fatia 3A. Mora no projeto principal por enquanto; o
/// executável Windows Service da fatia 3C-final hospeda ESTE
/// núcleo, ligando o coletor ao SensorMonitor local do serviço.
///
/// O núcleo não cria nada: o coletor é um delegado injetado (a
/// costura da coleta) e o publicador é injetado pronto — quem
/// hospeda decide a fonte dos lotes e o nome do pipe. Publicar é
/// oferta (o publicador guarda o lote mais recente), então o laço
/// é simples: a cada intervalo, coleta e publica o lote devolvido.
///
/// Falha de coleta NÃO derruba o laço nem fabrica lote: o ciclo da
/// exceção é pulado (nada novo é publicado; a oferta anterior
/// permanece no publicador) e o ciclo seguinte tenta de novo —
/// quem lê pelo pipe continua vendo o último lote bom, e a queda
/// para a fonte Local é decisão do app pela frescura do lote.
///
/// Superfície declarada exata { Start, Stop }, como a hospedagem
/// do publicador na fatia 3A: Start inicia o publicador e o laço;
/// Stop encerra o laço e para o publicador (quem lê passa a
/// receber "sem lote"). A instância é de USO ÚNICO: Start depois
/// de Stop lança InvalidOperationException — ciclo novo, núcleo
/// novo.
/// </summary>
internal sealed class SensorServiceCore
{
    private readonly Func<SensorBatch> _collectBatch;
    private readonly SensorPipePublisher _publisher;
    private readonly TimeSpan _collectInterval;
    private readonly object _gate = new();
    private Loop? _loop;
    private bool _stopped;

    /// <summary>
    /// Núcleo com as costuras injetadas: o coletor que devolve o
    /// lote de cada ciclo, o publicador real que o oferece no pipe
    /// e o intervalo entre coletas.
    /// </summary>
    public SensorServiceCore(
        Func<SensorBatch> collectBatch,
        SensorPipePublisher publisher,
        TimeSpan collectInterval)
    {
        ArgumentNullException.ThrowIfNull(collectBatch);
        ArgumentNullException.ThrowIfNull(publisher);
        _collectBatch = collectBatch;
        _publisher = publisher;
        _collectInterval = collectInterval;
    }

    /// <summary>
    /// Inicia o publicador e o laço de coleta→publicação em
    /// segundo plano. Com o laço já ativo, chamar de novo não faz
    /// nada; depois de Stop, lança InvalidOperationException (a
    /// instância é de uso único).
    /// </summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_stopped)
                throw new InvalidOperationException(
                    "SensorServiceCore é de uso único: depois de Stop, crie outra instância.");
            if (_loop is not null) return;
            var loop = new Loop(this);
            _loop = loop;
            _publisher.Start();
            loop.Begin();
        }
    }

    /// <summary>
    /// Encerra o laço e para o publicador: depois da parada, quem
    /// lê pelo pipe recebe "sem lote" (null), o mesmo sinal que a
    /// fatia 1 usa para cair para a fonte Local. Parar de novo não
    /// faz nada.
    /// </summary>
    public void Stop()
    {
        Loop? loop;
        lock (_gate)
        {
            loop = _loop;
            _loop = null;
            _stopped = true;
        }
        loop?.Dispose();
        _publisher.Stop();
    }

    // O laço mora numa classe aninhada de propósito: a espera, o
    // cancelamento e o descarte têm os métodos deles aqui dentro,
    // e a superfície declarada do núcleo continua exatamente
    // { Start, Stop } — a mesma régua que a fatia 3A aplicou à
    // hospedagem do publicador.
    private sealed class Loop : IDisposable
    {
        private readonly SensorServiceCore _owner;
        private readonly CancellationTokenSource _cancel = new();

        internal Loop(SensorServiceCore owner) => _owner = owner;

        internal void Begin() => _ = Task.Run(LoopAsync);

        // Parar = descartar: cancela o laço (a espera do intervalo
        // acorda na hora) e libera a fonte de cancelamento. O Stop
        // do núcleo chama isto uma vez só (ele zera a referência
        // antes de chamar).
        public void Dispose()
        {
            _cancel.Cancel();
            _cancel.Dispose();
        }

        private async Task LoopAsync()
        {
            while (!_cancel.IsCancellationRequested)
            {
                SensorBatch? lote;
                try
                {
                    lote = _owner._collectBatch();
                }
                catch (Exception)
                {
                    // Falha da coleta pula SÓ este ciclo: nada
                    // novo é publicado (a oferta anterior do
                    // publicador permanece intacta) e o laço
                    // segue para o próximo ciclo — uma coleta
                    // quebrada nunca derruba o serviço leitor.
                    lote = null;
                }
                if (lote is not null)
                    _owner._publisher.Publish(lote);
                if (await EsperarProximoCiclo())
                    break;
            }
        }

        // Espera o intervalo até a próxima coleta; devolve true
        // quando o Stop cancelou a espera (fim normal do laço).
        private async Task<bool> EsperarProximoCiclo()
        {
            try
            {
                await Task.Delay(_owner._collectInterval, _cancel.Token);
                return false;
            }
            catch (OperationCanceledException)
            {
                // Stop durante a espera não é falha: é o fim
                // normal do laço, sem coletar de novo.
                return true;
            }
        }
    }
}
