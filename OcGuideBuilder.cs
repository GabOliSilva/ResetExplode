namespace ResetExplode;

/// <summary>Passo do guia de overclock na BIOS (número, título, onde e texto).</summary>
public sealed record GuideStep(string Number, string Title, string Where, string Text);

/// <summary>
/// Guia puro de overclock na BIOS: caminhos de menu por fabricante da
/// placa-mãe (Gigabyte, ASUS, MSI ou genérico) e passos por processador
/// (Ryzen com PBO/Curve Optimizer, ou Intel). Sem UI: a janela lê placa e
/// CPU e atribui título, introdução e passos.
/// </summary>
internal static class OcGuideBuilder
{
    /// <summary>Guia montado: título, introdução e passos numerados.</summary>
    internal sealed record Guide(string Title, string Intro, IReadOnlyList<GuideStep> Steps);

    internal static Guide Build(string? maker, string? model, string? cpuName, string? shortCpuName)
    {
        maker ??= "";
        model ??= "";
        cpuName ??= "";
        string cpu = shortCpuName ?? "";
        bool gigabyte = maker.Contains("Gigabyte", StringComparison.OrdinalIgnoreCase);
        bool asus = maker.Contains("ASUS", StringComparison.OrdinalIgnoreCase);
        bool msi = maker.Contains("Micro-Star", StringComparison.OrdinalIgnoreCase) ||
                   maker.Contains("MSI", StringComparison.OrdinalIgnoreCase);
        bool ryzen = cpuName.Contains("Ryzen", StringComparison.OrdinalIgnoreCase);

        string board = ((gigabyte ? "Gigabyte" : maker.Split(' ').FirstOrDefault() ?? "") +
                        " " + model).Trim();
        string title = "GUIA: OVERCLOCK NA BIOS · " + board.ToUpperInvariant() +
                       " · " + cpu.ToUpperInvariant();
        const string intro =
            "Faça uma mudança por vez e rode o verificador depois de cada uma. Os menus podem mudar um pouco com a versão da BIOS (a tela de configuração básica da placa-mãe, antes do Windows). Valores são pontos de partida seguros, não garantia: cada chip é diferente.";

        string pboWhere = gigabyte
            ? "Tweaker → Advanced CPU Settings → Precision Boost Overdrive  (ou Settings → AMD Overclocking)"
            : asus
                ? "Advanced → AMD Overclocking → Precision Boost Overdrive  (ou AI Tweaker → PBO)"
                : msi
                    ? "OC → Advanced CPU Configuration → AMD Overclocking → Precision Boost Overdrive"
                    : "Advanced → AMD Overclocking → Precision Boost Overdrive";
        string expoWhere = gigabyte
            ? "Tweaker → Extreme Memory Profile (X.M.P.) → EXPO1"
            : asus
                ? "AI Tweaker → Ai Overclock Tuner → EXPO I"
                : msi
                    ? "OC → A-XMP/EXPO → Profile 1"
                    : "procure EXPO / XMP no menu de memória";

        var steps = new List<GuideStep>
        {
            new("0", "Antes de começar",
                gigabyte ? "Save & Exit → Save Profiles" : "Save & Exit → Save Profile",
                "Salve o perfil atual da BIOS. Se o PC não ligar depois de um ajuste, espere 3 tentativas (muitas placas voltam sozinhas) ou limpe a CMOS (jumper CLR_CMOS na placa ou tirando a bateria por 1 minuto)."),
            new("1", "Ative o perfil da memória (EXPO)", expoWhere,
                "É o maior ganho em jogos para a maioria dos PCs: a RAM sai do padrão lento e vai para a velocidade da etiqueta. Teste: verificador \"CPU + RAM\" por 15 min (o teste de RAM acusa erro se o perfil não for estável)."),
        };
        if (ryzen)
        {
            steps.Add(new GuideStep("2", "Precision Boost Overdrive (PBO)", pboWhere,
                "Precision Boost Overdrive → Advanced. PBO Limits → Motherboard. Isso libera os limites de energia para o boost durar mais. Ressalva: em placa de entrada ou com VRM fraco (por exemplo as A320 mais simples), liberar tudo pode esquentar a placa em vez de ajudar — nesse caso prefira limites manuais conservadores ou o Eco Mode do passo 5. Teste com o verificador."));
            steps.Add(new GuideStep("3", "Curve Optimizer (undervolt da CPU)",
                pboWhere + " → Curve Optimizer",
                "All Cores → Negative → 10. Teste. Se passar, tente 15, 20, 25… até falhar; volte 5 a partir de onde falhou. No " + cpu + " costuma ficar entre -15 e -30. Instabilidade de Curve Optimizer aparece muito em uso leve: use o PC normalmente por um dia e veja \"Erros de hardware recentes\" aqui — erro WHEA = volte um passo."));
            steps.Add(new GuideStep("4", "Max CPU Boost Clock Override (opcional)", pboWhere,
                "Depois do Curve Optimizer estável: +100 MHz, teste; depois +200 MHz. Ganho pequeno; pode exigir reduzir o Curve Optimizer."));
            steps.Add(new GuideStep("5", "Alternativa fria: Eco Mode", pboWhere + " → Eco Mode",
                "Em vez de mais desempenho: limita a CPU a 65 W (ou 105 W). Perde ~5–10% em tarefas pesadas multi-core, quase nada em jogos, e roda bem mais frio e silencioso."));
        }
        else
        {
            steps.Add(new GuideStep("2", "Processador Intel", "Tweaker / Ai Tweaker / OC → CPU",
                "Para Intel, prefira undervolt (offset negativo de tensão) e limites de energia (PL1/PL2) em vez de aumentar multiplicadores. Teste cada passo com o verificador."));
        }
        return new Guide(title, intro, steps);
    }
}
