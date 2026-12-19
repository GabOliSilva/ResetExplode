using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Fatos de entrada do Assistente de upgrade v1: só o que a página do
/// Gargalo mediu de verdade. Canal único e perfil da RAM são bool?
/// porque "sem leitura" (null) é diferente de "lido e desligado"
/// (false): sem leitura, o assistente não afirma nada sobre a RAM.
/// </summary>
public sealed record UpgradeFacts(
    bool SawGame,
    int DiagnosticCount,
    IReadOnlyList<(Limiter Limiter, double Pct)> Distribution,
    double BalanceRatio,
    bool? RamSingleChannel,
    bool? RamBelowProfile);

/// <summary>Conselho do assistente: título + passos em ordem, um por frase completa.</summary>
public sealed record UpgradeAdvice(string Title, IReadOnlyList<string> Steps);

/// <summary>
/// Assistente de upgrade v1 sobre o Gargalo: lógica pura, sem sensores,
/// sem UI, sem preço, sem marca/modelo e sem link. A ordem de troca sai
/// da distribuição medida na sessão (percentual do tempo em cada
/// limitador); sem sessão válida, o conselho é medir jogando primeiro —
/// nada de chute. Compatibilidade que o app não leu (soquete, fonte,
/// gabinete) entra sempre como "confira antes", nunca como afirmação.
/// </summary>
public static class UpgradeAdvisor
{
    /// <summary>Limitador secundário a partir daqui (% do tempo) merece observação, sem troca ainda.</summary>
    public const double SecondaryObservePct = 30;

    public static UpgradeAdvice Advise(UpgradeFacts facts)
    {
        // (a) e (i): sem jogo, com poucas amostras ou com qualquer
        // percentual inválido, não há evidência para indicar troca.
        // Percentual inválido invalida a evidência, não vira número.
        if (!facts.SawGame
            || facts.DiagnosticCount < BottleneckSession.MinDiagnosticSamples
            || facts.Distribution is null
            || facts.Distribution.Count == 0
            || facts.Distribution.Any(d => !double.IsFinite(d.Pct) || d.Pct < 0 || d.Pct > 100))
        {
            return new UpgradeAdvice(
                "Meça jogando antes de pensar em troca",
                new[]
                {
                    "Jogue durante a análise e meça de novo: sem uma sessão de jogo válida, " +
                    "o assistente não indica nenhuma troca.",
                });
        }

        // A distribuição da sessão já vem ordenada, mas a regra aqui é
        // "maior percentual vence" — em empate, vale quem veio primeiro.
        var ordered = facts.Distribution.OrderByDescending(d => d.Pct).ToList();
        var main = ordered[0];
        string mainPct = PctText(main.Pct);

        switch (main.Limiter)
        {
            case Limiter.Thermal:
                // (b) Passo único: temperatura se resolve com refrigeração,
                // não com peça nova — nem o secundário entra aqui.
                return new UpgradeAdvice(
                    "Não troque peça ainda",
                    new[]
                    {
                        $"A temperatura foi o limite em {mainPct} do tempo da sessão: antes de qualquer troca, " +
                        "melhore a refrigeração — limpe a poeira, confira a ventilação do gabinete e as ventoinhas " +
                        "e, se precisar, a pasta térmica. Peça nova não resolve temperatura.",
                    });

            case Limiter.Capped:
            {
                // (c) Equilibrado ou FPS travado: trocar peça não destrava.
                var steps = new List<string>
                {
                    $"Nada ficou no limite em {mainPct} do tempo da sessão: a máquina está equilibrada " +
                    "ou o FPS está travado. Trocar peça não destrava FPS limitado por V-Sync ou pela " +
                    "trava do próprio jogo.",
                };
                AddSecondaryObservation(steps, ordered, main.Limiter);
                return new UpgradeAdvice("Não troque nada ainda", steps);
            }

            case Limiter.Vram:
            {
                // (d) VRAM é soldada na placa: RAM do sistema não resolve.
                var steps = new List<string>
                {
                    $"A memória de vídeo foi o limite em {mainPct} do tempo da sessão: comece pela placa " +
                    "de vídeo, porque a VRAM é soldada nela. Mais RAM do sistema não resolve a falta de " +
                    "VRAM, e essa troca não resolve um limite de CPU, se ele aparecer depois.",
                };
                AddSecondaryObservation(steps, ordered, main.Limiter);
                return new UpgradeAdvice("Comece pela placa de vídeo", steps);
            }

            case Limiter.Gpu:
            {
                var steps = new List<string>
                {
                    $"A placa de vídeo foi o limite em {mainPct} do tempo da sessão: comece por ela. " +
                    "Essa troca não resolve um limite de CPU nem de memória, se eles aparecerem depois.",
                };
                // (e) Mesma régua do BottleneckRules.Balance: razão
                // válida acima de 1,3 = GPU à frente da CPU.
                if (double.IsFinite(facts.BalanceRatio) && facts.BalanceRatio > 1.3)
                    steps.Add(
                        "Atenção: pelo equilíbrio medido entre CPU e GPU, a CPU já está atrás e pode " +
                        "virar o limite depois da troca da placa de vídeo.");
                // (e) Single channel lido: RAM entra depois da GPU.
                if (facts.RamSingleChannel == true)
                    steps.Add(
                        "Depois da placa de vídeo, coloque um segundo pente de RAM igual ao atual: a " +
                        "memória está em canal único, e trabalhar em dois canais é uma medida simples " +
                        "que ajuda a CPU a acompanhar. Isso não resolve o limite da placa de vídeo.");
                AddSecondaryObservation(steps, ordered, main.Limiter);
                return new UpgradeAdvice("Comece pela placa de vídeo", steps);
            }

            case Limiter.Cpu:
            {
                var steps = new List<string>();
                // (f) Custo zero primeiro: perfil da RAM desligado.
                if (facts.RamBelowProfile == true)
                    steps.Add(
                        $"A CPU foi o limite em {mainPct} do tempo da sessão, mas antes de trocar qualquer " +
                        "peça ative o XMP/EXPO na BIOS: a memória está abaixo do perfil dela, e corrigir " +
                        "isso não custa nada. Meça de novo depois de ativar.");
                // (f) Single channel lido vem antes da troca da CPU.
                if (facts.RamSingleChannel == true)
                    steps.Add(
                        "Coloque um segundo pente de RAM igual ao atual: a memória está em canal único, " +
                        "e trabalhar em dois canais ajuda a CPU antes de pensar em trocá-la. Isso não " +
                        "resolve um limite da placa de vídeo.");
                steps.Add(
                    (facts.RamBelowProfile == true || facts.RamSingleChannel == true
                        ? $"Se a CPU continuar sendo o limite depois disso (foi o limite em {mainPct} do tempo), "
                        : $"A CPU foi o limite em {mainPct} do tempo da sessão: ")
                    + "a troca é da CPU. Essa troca não resolve um limite da placa de vídeo nem da memória de vídeo.");
                // (f) O app não leu soquete nem fonte: é pergunta, não afirmação.
                steps.Add(
                    "Confira antes de comprar: o soquete e a placa-mãe aceitam a CPU nova? A fonte atual " +
                    "aguenta o conjunto? O assistente não leu esses dados, então confirme antes da compra.");
                AddSecondaryObservation(steps, ordered, main.Limiter);
                return new UpgradeAdvice("Comece pela CPU", steps);
            }

            case Limiter.Ram:
            {
                // (g) Sem leitura de canais (null), nada de afirmar canal
                // único: o passo é capacidade, que vale nos dois casos.
                var steps = new List<string>
                {
                    facts.RamSingleChannel == true
                        ? $"A memória RAM foi o limite em {mainPct} do tempo da sessão: coloque um segundo " +
                          "pente de RAM igual ao atual, para a memória trabalhar em dois canais (dual channel). " +
                          "Isso não resolve um limite da placa de vídeo nem da memória de vídeo."
                        : $"A memória RAM foi o limite em {mainPct} do tempo da sessão: aumente a quantidade " +
                          "de RAM. Isso não resolve um limite da placa de vídeo nem da memória de vídeo.",
                };
                AddSecondaryObservation(steps, ordered, main.Limiter);
                return new UpgradeAdvice("Comece pela memória RAM", steps);
            }

            default:
                // Limiter é enum fechado; este ramo só existe para o
                // compilador — equivale ao caso equilibrado.
                return new UpgradeAdvice(
                    "Não troque nada ainda",
                    new[]
                    {
                        $"Nada ficou no limite em {mainPct} do tempo da sessão: a máquina está equilibrada " +
                        "ou o FPS está travado.",
                    });
        }
    }

    /// <summary>
    /// (h) Secundário com pelo menos 30% do tempo entra só como
    /// observação: nada de recomendar a troca dele nesta rodada.
    /// </summary>
    private static void AddSecondaryObservation(
        List<string> steps,
        IReadOnlyList<(Limiter Limiter, double Pct)> ordered,
        Limiter main)
    {
        var secondary = ordered.FirstOrDefault(d => d.Limiter != main);
        if (secondary.Limiter == main || secondary.Pct < SecondaryObservePct) return;
        steps.Add(
            $"Depois, observe: {BottleneckRules.Title(secondary.Limiter)} apareceu em " +
            $"{PctText(secondary.Pct)} do tempo — por enquanto não troque nada por causa dele; " +
            "meça de novo depois da primeira providência.");
    }

    /// <summary>Percentual exibido como nas outras telas: inteiro + " %".</summary>
    private static string PctText(double pct) =>
        pct.ToString("0", CultureInfo.InvariantCulture) + " %";
}
