using System.Text;

namespace ResetExplode;

/// <summary>Nó de um arquivo VDF/ACF da Valve (formato de texto da Steam). Mantém a ordem original das chaves.</summary>
public sealed class VdfNode
{
    public List<KeyValuePair<string, object>> Items { get; } = new();

    public string? Get(string key) =>
        Items.FirstOrDefault(i => i.Key.Equals(key, StringComparison.OrdinalIgnoreCase) && i.Value is string).Value as string;

    public VdfNode? Child(string key) =>
        Items.FirstOrDefault(i => i.Key.Equals(key, StringComparison.OrdinalIgnoreCase) && i.Value is VdfNode).Value as VdfNode;

    public IEnumerable<KeyValuePair<string, VdfNode>> Children =>
        Items.Where(i => i.Value is VdfNode).Select(i => new KeyValuePair<string, VdfNode>(i.Key, (VdfNode)i.Value));

    public VdfNode GetOrAddChild(string key)
    {
        var c = Child(key);
        if (c != null) return c;
        c = new VdfNode();
        Items.Add(new(key, c));
        return c;
    }

    public void Set(string key, string value)
    {
        for (int i = 0; i < Items.Count; i++)
            if (Items[i].Key.Equals(key, StringComparison.OrdinalIgnoreCase) && Items[i].Value is string)
            { Items[i] = new(Items[i].Key, value); return; }
        Items.Add(new(key, value));
    }

    public void Remove(string key) =>
        Items.RemoveAll(i => i.Key.Equals(key, StringComparison.OrdinalIgnoreCase) && i.Value is string);
}

public static class Vdf
{
    // Arquivo corrompido/malicioso com milhares de "{" derrubava o processo
    // com stack overflow (não capturável). Profundidade real da Steam é
    // pequena; acima do limite o bloco é pulado e o restante segue legível.
    internal const int MaxDepth = 64;
    internal const int MaxNodes = 100_000;
    internal const int MaxTokenChars = 65_536;

    public static VdfNode Parse(string text) => Parse(text, out _);

    /// <summary>
    /// Lê marcando perda: teto de nós/profundidade/token atingido
    /// significa árvore incompleta — quem reescreve o arquivo do
    /// usuário precisa recusar em vez de gravar a versão truncada.
    /// </summary>
    public static VdfNode Parse(string text, out bool lossy)
    {
        int i = 0;
        int nodes = 0;
        lossy = false;
        return Block(text ?? "", ref i, 0, ref nodes, ref lossy);
    }

    private static VdfNode Block(string s, ref int i, int depth, ref int nodes, ref bool lossy)
    {
        var node = new VdfNode();
        while (true)
        {
            string? key = Token(s, ref i, out bool close, ref lossy);
            if (close || key == null) return node;
            SkipSpace(s, ref i);
            if (++nodes > MaxNodes)
            {
                lossy = true;
                // Consome o restante sem guardar: arquivo hostil não
                // aloca nós sem limite nem trunca em silêncio o que já leu.
                if (i < s.Length && s[i] == '{') { i++; SkipBlock(s, ref i); }
                else Token(s, ref i, out _, ref lossy);
                continue;
            }
            if (i < s.Length && s[i] == '{')
            {
                i++;
                if (depth >= MaxDepth) { lossy = true; SkipBlock(s, ref i); }
                else node.Items.Add(new(key, Block(s, ref i, depth + 1, ref nodes, ref lossy)));
            }
            else
            {
                string? val = Token(s, ref i, out _, ref lossy);
                node.Items.Add(new(key, val ?? ""));
            }
        }
    }

    // Pula um bloco balanceado sem recursão, respeitando aspas/escapes.
    private static void SkipBlock(string s, ref int i)
    {
        int level = 1;
        while (i < s.Length && level > 0)
        {
            char c = s[i++];
            if (c == '"')
            {
                while (i < s.Length && s[i] != '"')
                {
                    if (s[i] == '\\' && i + 1 < s.Length) i++;
                    i++;
                }
                if (i < s.Length) i++;
            }
            else if (c == '{') level++;
            else if (c == '}') level--;
        }
    }

    private static void SkipSpace(string s, ref int i)
    {
        while (i < s.Length)
        {
            if (char.IsWhiteSpace(s[i])) i++;
            else if (s[i] == '/' && i + 1 < s.Length && s[i + 1] == '/')
            {
                while (i < s.Length && s[i] != '\n') i++;
            }
            else break;
        }
    }

    private static string? Token(string s, ref int i, out bool close, ref bool lossy)
    {
        close = false;
        SkipSpace(s, ref i);
        if (i >= s.Length) return null;
        if (s[i] == '}') { i++; close = true; return null; }
        if (s[i] == '"')
        {
            i++;
            var sb = new StringBuilder();
            while (i < s.Length && s[i] != '"')
            {
                char decoded;
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    i++;
                    decoded = s[i] switch { 'n' => '\n', 't' => '\t', '\\' => '\\', '"' => '"', var c => c };
                }
                else decoded = s[i];
                if (sb.Length < MaxTokenChars) sb.Append(decoded);
                else lossy = true;
                i++;
            }
            i++; // aspas finais
            return sb.ToString();
        }
        int start = i;
        while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '{' && s[i] != '}' && s[i] != '"') i++;
        if (i - start > MaxTokenChars) lossy = true;
        return s[start..Math.Min(i, start + MaxTokenChars)];
    }

    private static string Esc(string v) => v.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal).Replace("\t", "\\t", StringComparison.Ordinal);

    public static string Serialize(VdfNode root)
    {
        var sb = new StringBuilder();
        Write(sb, root, 0);
        return sb.ToString();
    }

    private static void Write(StringBuilder sb, VdfNode n, int depth)
    {
        if (depth > MaxDepth) return;
        string ind = new('\t', depth);
        foreach (var (k, v) in n.Items)
        {
            if (v is string str) sb.Append(ind).Append('"').Append(Esc(k)).Append("\"\t\t\"").Append(Esc(str)).Append("\"\n");
            else if (v is VdfNode child)
            {
                sb.Append(ind).Append('"').Append(Esc(k)).Append("\"\n").Append(ind).Append("{\n");
                Write(sb, child, depth + 1);
                sb.Append(ind).Append("}\n");
            }
        }
    }
}
