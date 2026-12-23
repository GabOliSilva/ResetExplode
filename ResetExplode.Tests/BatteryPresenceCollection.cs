using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-BATERIA-PRESENCA-FLAKY: colecao dos testes que tocam o sinal
/// estatico compartilhado BatteryInfo.Presence (direto, via
/// NotePresence, ou indireto, via ReadAsync). Testes da mesma colecao
/// NAO rodam em paralelo entre si no xUnit — sem isso, a gravacao de
/// um teste (ex.: Desktop provado pelo caminho feliz de
/// BatteryAsyncTests) vazava para a sequencia de BatteryPresenceTests
/// conforme a ordem do escalonador, e a CI falhava de forma
/// intermitente (PR #1387 attempt 1; push da main f8e8ce2 attempt 1).
/// DisableParallelization mantem a colecao fora de qualquer
/// paralelismo residual com o restante da suite.
/// </summary>
[CollectionDefinition("BatteryPresenceState", DisableParallelization = true)]
public sealed class BatteryPresenceCollection
{
}
