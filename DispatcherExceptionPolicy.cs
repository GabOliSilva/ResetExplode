namespace ResetExplode;

/// <summary>
/// Decisão sobre uma exceção inesperada da interface
/// (DispatcherUnhandledException): conter e seguir aberto, ou
/// escalonar (não marcar como tratada) quando conter esconderia uma
/// falha em laço ou crítica. Antes da MF-DISPATCHER, TODA exceção da
/// interface era contida incondicionalmente: um defeito que relança a
/// mesma exceção a cada ciclo da interface ficava invisível para o
/// usuário e podia girar em laço consumindo CPU, com o programa
/// "aberto" mas quebrado.
/// Regras (determinísticas, com relógio injetado nos testes):
/// - exceção crítica sem memória (OutOfMemoryException, inclusive
///   aninhada como causa interna): escalona na primeira ocorrência —
///   o processo não tem como se recuperar de forma confiável;
/// - XamlParseException (falha de construção de XAML, ex.: recurso
///   de um template que não resolve) NUNCA escalona por repetição:
///   é defeito determinístico e localizado daquela página/template,
///   não laço nem corrupção do processo — conter mantém o programa
///   aberto e as demais páginas vivas (P0 MF-ENERGIA-XAML: a
///   repetição por cartão da Energia escalonou na 3ª e fechou o
///   programa no rodízio de 2026-12-22). A checagem de memória vem
///   ANTES: XamlParseException embrulhando OutOfMemoryException
///   continua escalonando na primeira ocorrência;
/// - a mesma assinatura (tipo + mensagem) pela 3ª vez dentro de 60 s:
///   escalona — repetição nessa cadência é laço, não acidente;
/// - qualquer outra: contém (comportamento histórico preservado).
/// Uso só na thread da interface (o manipulador do Dispatcher), por
/// isso sem cadeado: uma instância por App.
/// </summary>
public enum DispatcherExceptionDecision
{
    Contain,
    Escalate,
}

public sealed class DispatcherExceptionPolicy
{
    public const int RepetitionLimit = 3;
    public static readonly TimeSpan RepetitionWindow = TimeSpan.FromSeconds(60);

    private string? _signature;
    private int _count;
    private DateTimeOffset _firstAt;

    public DispatcherExceptionDecision Register(Exception exception, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (IsCritical(exception))
            return DispatcherExceptionDecision.Escalate;
        if (IsXamlParse(exception))
            return DispatcherExceptionDecision.Contain;

        string signature = exception.GetType().FullName + ": " + exception.Message;
        if (_signature != signature || now - _firstAt > RepetitionWindow)
        {
            _signature = signature;
            _count = 1;
            _firstAt = now;
            return DispatcherExceptionDecision.Contain;
        }
        _count++;
        return _count >= RepetitionLimit
            ? DispatcherExceptionDecision.Escalate
            : DispatcherExceptionDecision.Contain;
    }

    private static bool IsCritical(Exception exception)
    {
        for (Exception? atual = exception; atual != null; atual = atual.InnerException)
            if (atual is OutOfMemoryException)
                return true;
        return false;
    }

    private static bool IsXamlParse(Exception exception)
    {
        for (Exception? atual = exception; atual != null; atual = atual.InnerException)
            if (atual is System.Windows.Markup.XamlParseException)
                return true;
        return false;
    }
}
