namespace ResetExplode;

/// <summary>Especificações de referência que o hardware não reporta (como o banco de dados do GPU-Z).</summary>
public record GpuSpec(
    string Chip, string Arch, string Process, int DieMm2, double TransistorsBi,
    int Shaders, int Rops, int Tmus, string MemType, int BaseMHz, int BoostMHz, int TdpW,
    string Release, string? NameMatch = null);

public static class GpuSpecDb
{
    /// <summary>Chave: "VVVV:DDDD" (vendor:device PCI). Mesma ID com variantes → NameMatch desempata.</summary>
    private static readonly Dictionary<string, GpuSpec[]> Db = new(StringComparer.OrdinalIgnoreCase)
    {
        // ---- NVIDIA Blackwell (RTX 50) ----
        ["10DE:2B85"] = new[] { new GpuSpec("GB202", "Blackwell", "TSMC 4N (5 nm)", 750, 92.2, 21760, 176, 680, "GDDR7", 2017, 2407, 575, "30/01/2025") },
        ["10DE:2C02"] = new[] { new GpuSpec("GB203", "Blackwell", "TSMC 4N (5 nm)", 378, 45.6, 10752, 112, 336, "GDDR7", 2295, 2617, 360, "30/01/2025") },
        ["10DE:2C05"] = new[] { new GpuSpec("GB203", "Blackwell", "TSMC 4N (5 nm)", 378, 45.6, 8960, 96, 280, "GDDR7", 2295, 2452, 300, "20/02/2025") },
        ["10DE:2F04"] = new[] { new GpuSpec("GB205", "Blackwell", "TSMC 4N (5 nm)", 263, 31.1, 6144, 80, 192, "GDDR7", 2325, 2512, 250, "05/03/2025") },
        ["10DE:2D04"] = new[] { new GpuSpec("GB206", "Blackwell", "TSMC 4N (5 nm)", 181, 21.9, 4608, 48, 144, "GDDR7", 2407, 2572, 180, "16/04/2025") },
        ["10DE:2D05"] = new[] { new GpuSpec("GB206", "Blackwell", "TSMC 4N (5 nm)", 181, 21.9, 3840, 48, 120, "GDDR7", 2280, 2497, 145, "19/05/2025") },

        // ---- NVIDIA Ada Lovelace (RTX 40) ----
        ["10DE:2684"] = new[] { new GpuSpec("AD102", "Ada Lovelace", "TSMC 4N (5 nm)", 609, 76.3, 16384, 176, 512, "GDDR6X", 2235, 2520, 450, "12/10/2022") },
        ["10DE:2702"] = new[] { new GpuSpec("AD103", "Ada Lovelace", "TSMC 4N (5 nm)", 379, 45.9, 10240, 112, 320, "GDDR6X", 2295, 2550, 320, "31/01/2024") },
        ["10DE:2704"] = new[] { new GpuSpec("AD103", "Ada Lovelace", "TSMC 4N (5 nm)", 379, 45.9, 9728, 112, 304, "GDDR6X", 2205, 2505, 320, "16/11/2022") },
        ["10DE:2705"] = new[] { new GpuSpec("AD103", "Ada Lovelace", "TSMC 4N (5 nm)", 379, 45.9, 8448, 96, 264, "GDDR6X", 2340, 2610, 285, "24/01/2024") },
        ["10DE:2782"] = new[] { new GpuSpec("AD104", "Ada Lovelace", "TSMC 4N (5 nm)", 295, 35.8, 7680, 80, 240, "GDDR6X", 2310, 2610, 285, "05/01/2023") },
        ["10DE:2783"] = new[] { new GpuSpec("AD104", "Ada Lovelace", "TSMC 4N (5 nm)", 295, 35.8, 7168, 80, 224, "GDDR6X", 1980, 2475, 220, "17/01/2024") },
        ["10DE:2786"] = new[] { new GpuSpec("AD104", "Ada Lovelace", "TSMC 4N (5 nm)", 295, 35.8, 5888, 64, 184, "GDDR6X", 1920, 2475, 200, "13/04/2023") },
        ["10DE:2803"] = new[] { new GpuSpec("AD106", "Ada Lovelace", "TSMC 4N (5 nm)", 190, 22.9, 4352, 48, 136, "GDDR6", 2310, 2535, 160, "24/05/2023") },
        ["10DE:2805"] = new[] { new GpuSpec("AD106", "Ada Lovelace", "TSMC 4N (5 nm)", 190, 22.9, 4352, 48, 136, "GDDR6", 2310, 2535, 165, "18/07/2023") },
        ["10DE:2882"] = new[] { new GpuSpec("AD107", "Ada Lovelace", "TSMC 4N (5 nm)", 159, 18.9, 3072, 48, 96, "GDDR6", 1830, 2460, 115, "29/06/2023") },

        // ---- NVIDIA Ampere (RTX 30) ----
        ["10DE:2204"] = new[] { new GpuSpec("GA102", "Ampere", "Samsung 8 nm", 628, 28.3, 10496, 112, 328, "GDDR6X", 1395, 1695, 350, "24/09/2020") },
        ["10DE:2206"] = new[] { new GpuSpec("GA102", "Ampere", "Samsung 8 nm", 628, 28.3, 8704, 96, 272, "GDDR6X", 1440, 1710, 320, "17/09/2020") },
        ["10DE:2484"] = new[] { new GpuSpec("GA104", "Ampere", "Samsung 8 nm", 392, 17.4, 5888, 96, 184, "GDDR6", 1500, 1725, 220, "29/10/2020") },
        ["10DE:2486"] = new[] { new GpuSpec("GA104", "Ampere", "Samsung 8 nm", 392, 17.4, 4864, 80, 152, "GDDR6", 1410, 1665, 200, "02/12/2020") },
        ["10DE:2503"] = new[] { new GpuSpec("GA106", "Ampere", "Samsung 8 nm", 276, 12.0, 3584, 48, 112, "GDDR6", 1320, 1777, 170, "25/02/2021") },
        ["10DE:2504"] = new[] { new GpuSpec("GA106", "Ampere", "Samsung 8 nm", 276, 12.0, 3584, 48, 112, "GDDR6", 1320, 1777, 170, "25/02/2021") },

        // ---- NVIDIA Ampere (restante) / Turing / Pascal / Maxwell e Intel Arc ----
        ["10DE:2208"] = new[] { new GpuSpec("GA102", "Ampere", "Samsung 8 nm", 628, 28.3, 10240, 112, 320, "GDDR6X", 1365, 1665, 350, "03/06/2021") },
        ["10DE:2482"] = new[] { new GpuSpec("GA104", "Ampere", "Samsung 8 nm", 392, 17.4, 6144, 96, 192, "GDDR6X", 1575, 1770, 290, "10/06/2021") },
        ["10DE:2489"] = new[] { new GpuSpec("GA104", "Ampere", "Samsung 8 nm", 392, 17.4, 4864, 80, 152, "GDDR6", 1410, 1665, 200, "02/12/2020") },
        ["10DE:2584"] = new[] { new GpuSpec("GA106", "Ampere", "Samsung 8 nm", 276, 12.0, 2560, 32, 80, "GDDR6", 1552, 1777, 130, "27/01/2022") },
        ["10DE:2582"] = new[] { new GpuSpec("GA106", "Ampere", "Samsung 8 nm", 276, 12.0, 2560, 32, 80, "GDDR6", 1552, 1777, 130, "27/01/2022") },
        ["10DE:1E04"] = new[] { new GpuSpec("TU102", "Turing", "TSMC 12 nm", 754, 18.6, 4352, 88, 272, "GDDR6", 1350, 1545, 250, "20/09/2018") },
        ["10DE:1E07"] = new[] { new GpuSpec("TU102", "Turing", "TSMC 12 nm", 754, 18.6, 4352, 88, 272, "GDDR6", 1350, 1545, 250, "20/09/2018") },
        ["10DE:1E81"] = new[] { new GpuSpec("TU104", "Turing", "TSMC 12 nm", 545, 13.6, 3072, 64, 192, "GDDR6", 1650, 1815, 250, "23/07/2019") },
        ["10DE:1E82"] = new[] { new GpuSpec("TU104", "Turing", "TSMC 12 nm", 545, 13.6, 2944, 64, 184, "GDDR6", 1515, 1710, 215, "20/09/2018") },
        ["10DE:1E87"] = new[] { new GpuSpec("TU104", "Turing", "TSMC 12 nm", 545, 13.6, 2944, 64, 184, "GDDR6", 1515, 1710, 215, "20/09/2018") },
        ["10DE:1E84"] = new[] { new GpuSpec("TU104", "Turing", "TSMC 12 nm", 545, 13.6, 2560, 64, 160, "GDDR6", 1605, 1770, 215, "09/07/2019") },
        ["10DE:1EC2"] = new[] { new GpuSpec("TU104", "Turing", "TSMC 12 nm", 545, 13.6, 2560, 64, 160, "GDDR6", 1605, 1770, 215, "09/07/2019") },
        ["10DE:1EC7"] = new[] { new GpuSpec("TU104", "Turing", "TSMC 12 nm", 545, 13.6, 2560, 64, 160, "GDDR6", 1605, 1770, 215, "09/07/2019") },
        ["10DE:1F02"] = new[] { new GpuSpec("TU106", "Turing", "TSMC 12 nm", 445, 10.6, 2304, 64, 144, "GDDR6", 1410, 1620, 175, "17/10/2018") },
        ["10DE:1F07"] = new[] { new GpuSpec("TU106", "Turing", "TSMC 12 nm", 445, 10.6, 2304, 64, 144, "GDDR6", 1410, 1620, 175, "17/10/2018") },
        ["10DE:1F06"] = new[] { new GpuSpec("TU106", "Turing", "TSMC 12 nm", 445, 10.6, 2176, 64, 136, "GDDR6", 1470, 1650, 175, "09/07/2019") },
        ["10DE:1F08"] = new[] { new GpuSpec("TU106", "Turing", "TSMC 12 nm", 445, 10.6, 1920, 48, 120, "GDDR6", 1365, 1680, 160, "15/01/2019") },
        ["10DE:2182"] = new[] { new GpuSpec("TU116", "Turing", "TSMC 12 nm", 284, 6.6, 1536, 48, 96, "GDDR6", 1500, 1770, 120, "22/02/2019") },
        ["10DE:21D1"] = new[] { new GpuSpec("TU116", "Turing", "TSMC 12 nm", 284, 6.6, 1536, 48, 96, "GDDR6", 1500, 1770, 120, "22/02/2019") },
        ["10DE:21C4"] = new[] { new GpuSpec("TU116", "Turing", "TSMC 12 nm", 284, 6.6, 1408, 48, 88, "GDDR6", 1530, 1785, 125, "29/10/2019") },
        ["10DE:2184"] = new[] { new GpuSpec("TU116", "Turing", "TSMC 12 nm", 284, 6.6, 1408, 48, 88, "GDDR5", 1530, 1785, 120, "14/03/2019") },
        ["10DE:2187"] = new[] { new GpuSpec("TU116", "Turing", "TSMC 12 nm", 284, 6.6, 1280, 32, 80, "GDDR6", 1530, 1725, 100, "22/11/2019") },
        ["10DE:1F82"] = new[] { new GpuSpec("TU117", "Turing", "TSMC 12 nm", 200, 4.7, 896, 32, 56, "GDDR5", 1485, 1665, 75, "23/04/2019") },
        ["10DE:1B06"] = new[] { new GpuSpec("GP102", "Pascal", "TSMC 16 nm", 471, 12.0, 3584, 88, 224, "GDDR5X", 1480, 1582, 250, "10/03/2017") },
        ["10DE:1B80"] = new[] { new GpuSpec("GP104", "Pascal", "TSMC 16 nm", 314, 7.2, 2560, 64, 160, "GDDR5X", 1607, 1733, 180, "27/05/2016") },
        ["10DE:1B82"] = new[] { new GpuSpec("GP104", "Pascal", "TSMC 16 nm", 314, 7.2, 2432, 64, 152, "GDDR5", 1607, 1683, 180, "02/11/2017") },
        ["10DE:1B81"] = new[] { new GpuSpec("GP104", "Pascal", "TSMC 16 nm", 314, 7.2, 1920, 64, 120, "GDDR5", 1506, 1683, 150, "10/06/2016") },
        ["10DE:1C03"] = new[] { new GpuSpec("GP106", "Pascal", "TSMC 16 nm", 200, 4.4, 1280, 48, 80, "GDDR5", 1506, 1708, 120, "19/07/2016") },
        ["10DE:1C02"] = new[] { new GpuSpec("GP106", "Pascal", "TSMC 16 nm", 200, 4.4, 1152, 48, 72, "GDDR5", 1506, 1708, 120, "18/08/2016") },
        ["10DE:1C82"] = new[] { new GpuSpec("GP107", "Pascal", "TSMC 14 nm", 132, 3.3, 768, 32, 48, "GDDR5", 1290, 1392, 75, "25/10/2016") },
        ["10DE:1C81"] = new[] { new GpuSpec("GP107", "Pascal", "TSMC 14 nm", 132, 3.3, 640, 32, 40, "GDDR5", 1354, 1455, 75, "25/10/2016") },
        ["10DE:17C8"] = new[] { new GpuSpec("GM200", "Maxwell", "TSMC 28 nm", 601, 8.0, 2816, 96, 176, "GDDR5", 1000, 1075, 250, "01/06/2015") },
        ["10DE:13C0"] = new[] { new GpuSpec("GM204", "Maxwell", "TSMC 28 nm", 398, 5.2, 2048, 64, 128, "GDDR5", 1126, 1216, 165, "18/09/2014") },
        ["10DE:13DA"] = new[] { new GpuSpec("GM204", "Maxwell", "TSMC 28 nm", 398, 5.2, 2048, 64, 128, "GDDR5", 1126, 1216, 165, "18/09/2014") },
        ["10DE:13C2"] = new[] { new GpuSpec("GM204", "Maxwell", "TSMC 28 nm", 398, 5.2, 1664, 56, 104, "GDDR5", 1050, 1178, 145, "18/09/2014") },
        ["10DE:1401"] = new[] { new GpuSpec("GM206", "Maxwell", "TSMC 28 nm", 227, 2.94, 1024, 32, 64, "GDDR5", 1127, 1178, 120, "22/01/2015") },
        ["10DE:1406"] = new[] { new GpuSpec("GM206", "Maxwell", "TSMC 28 nm", 227, 2.94, 1024, 32, 64, "GDDR5", 1127, 1178, 120, "22/01/2015") },
        ["10DE:1402"] = new[] { new GpuSpec("GM206", "Maxwell", "TSMC 28 nm", 227, 2.94, 768, 32, 48, "GDDR5", 1024, 1188, 90, "20/08/2015") },
        ["8086:56A0"] = new[] { new GpuSpec("ACM-G10", "Alchemist", "TSMC N6 (6 nm)", 406, 21.7, 4096, 128, 256, "GDDR6", 2100, 2400, 225, "12/10/2022") },
        ["8086:56A1"] = new[] { new GpuSpec("ACM-G10", "Alchemist", "TSMC N6 (6 nm)", 406, 21.7, 3584, 112, 224, "GDDR6", 2050, 2400, 225, "12/10/2022") },
        ["8086:56A2"] = new[] { new GpuSpec("ACM-G10", "Alchemist", "TSMC N6 (6 nm)", 406, 21.7, 3072, 96, 192, "GDDR6", 1700, 1700, 175, "10/10/2023") },
        ["8086:56A5"] = new[] { new GpuSpec("ACM-G11", "Alchemist", "TSMC N6 (6 nm)", 157, 7.2, 1024, 32, 64, "GDDR6", 2000, 2050, 75, "14/06/2022") },

        // ---- AMD RDNA 4 / 3 / 2 ----
        ["1002:7550"] = new[]
        {
            new GpuSpec("Navi 48", "RDNA 4", "TSMC N4P (4 nm)", 357, 53.9, 4096, 128, 256, "GDDR6", 2400, 2970, 304, "06/03/2025", "9070 XT"),
            new GpuSpec("Navi 48", "RDNA 4", "TSMC N4P (4 nm)", 357, 53.9, 3584, 128, 224, "GDDR6", 2070, 2520, 220, "06/03/2025", "9070"),
        },
        ["1002:744C"] = new[]
        {
            new GpuSpec("Navi 31", "RDNA 3", "TSMC 5 nm + 6 nm", 529, 57.7, 6144, 192, 384, "GDDR6", 1855, 2499, 355, "13/12/2022", "XTX"),
            new GpuSpec("Navi 31", "RDNA 3", "TSMC 5 nm + 6 nm", 529, 57.7, 5376, 192, 336, "GDDR6", 1500, 2394, 315, "13/12/2022", "7900 XT"),
        },
        ["1002:747E"] = new[]
        {
            new GpuSpec("Navi 32", "RDNA 3", "TSMC 5 nm + 6 nm", 346, 28.1, 3840, 96, 240, "GDDR6", 1295, 2430, 263, "06/09/2023", "7800"),
            new GpuSpec("Navi 32", "RDNA 3", "TSMC 5 nm + 6 nm", 346, 28.1, 3456, 96, 216, "GDDR6", 1435, 2544, 245, "06/09/2023", "7700"),
        },
        ["1002:7480"] = new[]
        {
            new GpuSpec("Navi 33", "RDNA 3", "TSMC 6 nm", 204, 13.3, 2048, 64, 128, "GDDR6", 1720, 2755, 190, "24/01/2024", "7600 XT"),
            new GpuSpec("Navi 33", "RDNA 3", "TSMC 6 nm", 204, 13.3, 2048, 64, 128, "GDDR6", 1720, 2655, 165, "25/05/2023", "7600"),
        },
        // ---- AMD RDNA 2 (RX 6000) ----
        ["1002:73A5"] = new[] { new GpuSpec("Navi 21", "RDNA 2", "TSMC 7 nm", 520, 26.8, 5120, 128, 320, "GDDR6", 1890, 2310, 335, "10/05/2022") },
        ["1002:73AF"] = new[] { new GpuSpec("Navi 21", "RDNA 2", "TSMC 7 nm", 520, 26.8, 5120, 128, 320, "GDDR6", 1825, 2250, 300, "08/12/2020") },
        ["1002:73BF"] = new[]
        {
            new GpuSpec("Navi 21", "RDNA 2", "TSMC 7 nm", 520, 26.8, 5120, 128, 320, "GDDR6", 1825, 2250, 300, "08/12/2020", "6900 XT"),
            new GpuSpec("Navi 21", "RDNA 2", "TSMC 7 nm", 520, 26.8, 4608, 128, 288, "GDDR6", 1825, 2250, 300, "18/11/2020", "6800 XT"),
            new GpuSpec("Navi 21", "RDNA 2", "TSMC 7 nm", 520, 26.8, 3840, 96, 240, "GDDR6", 1700, 2105, 250, "18/11/2020", "6800"),
        },
        ["1002:73DF"] = new[]
        {
            new GpuSpec("Navi 22", "RDNA 2", "TSMC 7 nm", 336, 17.2, 2560, 64, 160, "GDDR6", 2150, 2600, 250, "10/05/2022", "6750 XT"),
            new GpuSpec("Navi 22", "RDNA 2", "TSMC 7 nm", 336, 17.2, 2560, 64, 160, "GDDR6", 2321, 2581, 230, "18/03/2021", "6700 XT"),
        },
        ["1002:73EF"] = new[] { new GpuSpec("Navi 23", "RDNA 2", "TSMC 7 nm", 237, 11.1, 2048, 64, 128, "GDDR6", 2055, 2635, 180, "10/05/2022") },
        ["1002:73FF"] = new[]
        {
            new GpuSpec("Navi 23", "RDNA 2", "TSMC 7 nm", 237, 11.1, 2048, 64, 128, "GDDR6", 1968, 2589, 160, "11/08/2021", "6600 XT"),
            new GpuSpec("Navi 23", "RDNA 2", "TSMC 7 nm", 237, 11.1, 1792, 64, 112, "GDDR6", 1626, 2491, 132, "13/10/2021", "6600"),
        },
        ["1002:743F"] = new[] { new GpuSpec("Navi 24", "RDNA 2", "TSMC 6 nm", 107, 5.4, 1024, 32, 64, "GDDR6", 2310, 2815, 107, "19/01/2022", "6500 XT") },

        // ---- AMD RDNA (RX 5000) ----
        ["1002:731F"] = new[]
        {
            new GpuSpec("Navi 10", "RDNA", "TSMC 7 nm", 251, 10.3, 2560, 64, 160, "GDDR6", 1605, 1905, 225, "07/07/2019", "5700 XT"),
            new GpuSpec("Navi 10", "RDNA", "TSMC 7 nm", 251, 10.3, 2304, 64, 144, "GDDR6", 1465, 1725, 180, "07/07/2019", "5700"),
            new GpuSpec("Navi 10", "RDNA", "TSMC 7 nm", 251, 10.3, 2304, 64, 144, "GDDR6", 1130, 1560, 150, "21/01/2020", "5600 XT"),
        },
        ["1002:7340"] = new[] { new GpuSpec("Navi 14", "RDNA", "TSMC 7 nm", 158, 6.4, 1408, 32, 88, "GDDR6", 1607, 1845, 130, "12/12/2019", "5500 XT") },

        // ---- AMD GCN 5 (RX Vega) e GCN 4 (RX 400/500) ----
        ["1002:687F"] = new[]
        {
            new GpuSpec("Vega 10", "GCN 5", "GlobalFoundries 14 nm", 486, 12.5, 4096, 64, 256, "HBM2", 1247, 1546, 295, "14/08/2017", "Vega 64"),
            new GpuSpec("Vega 10", "GCN 5", "GlobalFoundries 14 nm", 486, 12.5, 3584, 64, 224, "HBM2", 1156, 1471, 210, "28/08/2017", "Vega 56"),
        },
        ["1002:67DF"] = new[]
        {
            new GpuSpec("Polaris 30", "GCN 4", "GlobalFoundries 12 nm", 232, 5.7, 2304, 32, 144, "GDDR5", 1469, 1545, 225, "15/11/2018", "590"),
            new GpuSpec("Polaris 20", "GCN 4", "GlobalFoundries 14 nm", 232, 5.7, 2304, 32, 144, "GDDR5", 1257, 1340, 185, "18/04/2017", "580"),
            new GpuSpec("Polaris 20", "GCN 4", "GlobalFoundries 14 nm", 232, 5.7, 2048, 32, 128, "GDDR5", 1168, 1244, 150, "18/04/2017", "570"),
            new GpuSpec("Polaris 10", "GCN 4", "GlobalFoundries 14 nm", 232, 5.7, 2304, 32, 144, "GDDR5", 1120, 1266, 150, "29/06/2016", "480"),
            new GpuSpec("Polaris 10", "GCN 4", "GlobalFoundries 14 nm", 232, 5.7, 2048, 32, 128, "GDDR5", 926, 1206, 120, "04/08/2016", "470"),
        },
        ["1002:67FF"] = new[] { new GpuSpec("Polaris 21", "GCN 4", "GlobalFoundries 14 nm", 123, 3.0, 1024, 16, 64, "GDDR5", 1175, 1275, 75, "18/04/2017", "560") },
        ["1002:67EF"] = new[]
        {
            new GpuSpec("Polaris 21", "GCN 4", "GlobalFoundries 14 nm", 123, 3.0, 1024, 16, 64, "GDDR5", 1175, 1275, 75, "18/04/2017", "560"),
            new GpuSpec("Polaris 11", "GCN 4", "GlobalFoundries 14 nm", 123, 3.0, 896, 16, 56, "GDDR5", 1090, 1200, 75, "08/08/2016", "460"),
        },
        ["1002:164E"] = new[] { new GpuSpec("Raphael (iGPU)", "RDNA 2", "TSMC 6 nm", 122, 3.4, 128, 4, 8, "Memória do sistema (DDR5)", 400, 2200, 0, "27/09/2022") },
    };

    /// <summary>Recursos por arquitetura, para a linha "Tecnologias".</summary>
    public static readonly Dictionary<string, string> ArchFeatures = new()
    {
        ["Blackwell"] = "DLSS 4 (Multi Frame Generation) · Ray Tracing 4ª ger. · Tensor 5ª ger. · Reflex 2 · NVENC 9ª ger.",
        ["Ada Lovelace"] = "DLSS 3 (Frame Generation) · Ray Tracing 3ª ger. · Tensor 4ª ger. · Reflex · NVENC AV1",
        ["Ampere"] = "DLSS 2 · Ray Tracing 2ª ger. · Tensor 3ª ger. · Reflex · Resizable BAR",
        ["Turing"] = "DLSS · Ray Tracing 1ª ger. (RTX) · Tensor 2ª ger. · NVENC Turing",
        ["Pascal"] = "GPU Boost 3.0 · NVENC Pascal · Simultaneous Multi-Projection",
        ["Maxwell"] = "MFAA · DSR · NVENC Maxwell · VXGI",
        ["Alchemist"] = "XeSS · Ray Tracing (Xe) · AV1 · Deep Link",
        ["RDNA 4"] = "FSR 4 · Ray Accelerators 3ª ger. · AI Accelerators · Anti-Lag 2 · AV1",
        ["RDNA 3"] = "FSR 3 · Ray Accelerators 2ª ger. · AI Accelerators · AV1",
        ["RDNA 2"] = "FSR · Ray Accelerators 1ª ger.",
        ["RDNA"] = "FSR · FidelityFX · Radeon Anti-Lag · Image Sharpening",
        ["GCN 5"] = "FSR · HBCC · Rapid Packed Math (FP16) · FreeSync",
        ["GCN 4"] = "FSR · FreeSync · Polaris (4ª ger. GCN)",
    };

    public static GpuSpec? Find(string vendorId, string deviceId, string? name)
    {
        if (!Db.TryGetValue($"{vendorId}:{deviceId}", out var specs)) return null;
        // RX 580 2048SP é variante distinta (2048 shaders) com o mesmo
        // Device ID da 580 comum (2304): casar pelo token "580" exibiria
        // especificação errada. Sem entrada própria confirmada, fora
        // do banco em vez de chutar.
        if (NameMatches(name, "2048SP")) return null;
        if (specs.Length == 1 && specs[0].NameMatch == null) return specs[0];
        // Mesmo Device ID cobre variantes (ex.: 67DF = RX 470/480/570/580/590):
        // só vale a variante cujo modelo aparece no nome, por tokens inteiros
        // ("570" não casa com "5700"). Sem confirmação, nada de chutar modelo:
        // a página mostra "fora do banco" em vez de especificação errada.
        return specs.FirstOrDefault(s => s.NameMatch != null && NameMatches(name, s.NameMatch));
    }

    /// <summary>Modelo aparece no nome como sequência de tokens inteiros (sem caixa).</summary>
    internal static bool NameMatches(string? name, string model)
    {
        var tokens = Tokens(name);
        var wanted = Tokens(model);
        if (wanted.Length == 0 || tokens.Length < wanted.Length) return false;
        for (int i = 0; i + wanted.Length <= tokens.Length; i++)
            if (tokens.Skip(i).Take(wanted.Length).SequenceEqual(wanted, StringComparer.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private static readonly char[] TokenSeparators = { ' ', '-', '_', '/', '(', ')' };

    private static string[] Tokens(string? text) =>
        (text ?? "").Split(TokenSeparators,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static string SubvendorName(string id) => id.ToUpperInvariant() switch
    {
        "1043" => "ASUS", "1458" => "Gigabyte", "1462" => "MSI", "3842" => "EVGA", "19DA" => "Zotac",
        "196E" => "PNY", "10DE" => "NVIDIA", "1002" => "AMD", "1DA2" => "Sapphire", "1682" => "XFX",
        "148C" => "PowerColor", "1849" => "ASRock", "7377" => "Colorful", "1569" => "Palit", "10B0" => "Gainward",
        "1B4C" => "Galax / KFA2", "8086" => "Intel", "1028" => "Dell", "103C" => "HP", "17AA" => "Lenovo",
        "1025" => "Acer", "144D" => "Samsung", "1D05" => "Tongfang", "1558" => "Clevo",
        _ => "Desconhecido"
    };
}
