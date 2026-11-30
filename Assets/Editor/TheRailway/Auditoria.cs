using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Auditoria (só leitura): o que as cenas do jogo usam de verdade, o tamanho de cada pasta e os
/// arquivos grandes que nada usa. Também conta o que pesa em tempo de jogo na cena principal.
/// Relatório: Temp/TheRailway/auditoria.txt.
/// </summary>
public static class Auditoria
{
    public static void Rodar()
    {
        var sb = new StringBuilder();
        var cenas = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var usados = new HashSet<string>(AssetDatabase.GetDependencies(cenas, true));
        // Resources entram sempre no build
        foreach (var r in Directory.GetDirectories("Assets", "Resources", SearchOption.AllDirectories))
            foreach (var f in Directory.GetFiles(r, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".meta")))
                foreach (var d in AssetDatabase.GetDependencies(f.Replace('\\', '/'), true)) usados.Add(d);
        // caminhos citados nos scripts de editor (os montadores carregam assets por caminho)
        var citados = new HashSet<string>();
        foreach (var cs in Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories))
            foreach (Match m in Regex.Matches(File.ReadAllText(cs), "\"(Assets/[^\"]+)\""))
                citados.Add(m.Groups[1].Value.TrimEnd('/'));

        sb.AppendLine($"cenas do build: {string.Join(", ", cenas)}");
        sb.AppendLine($"assets usados pelas cenas: {usados.Count}");
        var arquivos = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".meta")).Select(f => f.Replace('\\', '/')).ToList();
        var porPasta = new Dictionary<string, (long total, long usado)>();
        var grandesSemUso = new List<(string p, long tam)>();
        foreach (var f in arquivos)
        {
            long tam = new FileInfo(f).Length;
            var partes = f.Split('/');
            string pasta = partes.Length > 2 ? partes[1] : "(raiz)";
            if (pasta == "CalebeAssets3D" && partes.Length > 3) pasta += "/" + partes[2];
            if (pasta == "Packages" && partes.Length > 3) pasta += "/" + partes[2];
            if (pasta == "Models" && partes.Length > 3) pasta += "/" + partes[2];
            porPasta.TryGetValue(pasta, out var v);
            bool usado = usados.Contains(f) || f.EndsWith(".cs") || f.EndsWith(".asmdef") || citados.Any(c => f.StartsWith(c));
            porPasta[pasta] = (v.total + tam, v.usado + (usado ? tam : 0));
            if (!usado && tam > 300 * 1024) grandesSemUso.Add((f, tam));
        }
        sb.AppendLine("\n== pastas (MB total / MB usado pelo jogo) ==");
        foreach (var kv in porPasta.OrderByDescending(k => k.Value.total))
            sb.AppendLine($"  {kv.Key,-45} {kv.Value.total / 1048576f,8:0.0} / {kv.Value.usado / 1048576f,8:0.0}");
        sb.AppendLine("\n== arquivos grandes que nada usa (> 300 KB) ==");
        foreach (var (p, tam) in grandesSemUso.OrderByDescending(x => x.tam).Take(120))
            sb.AppendLine($"  {tam / 1048576f,7:0.0} MB  {p}");
        sb.AppendLine($"  total: {grandesSemUso.Sum(x => x.tam) / 1048576f:0.0} MB em {grandesSemUso.Count} arquivos");

        sb.AppendLine("\n== cenas fora do build ==");
        foreach (var c in Directory.GetFiles("Assets", "*.unity", SearchOption.AllDirectories).Select(c => c.Replace('\\', '/')).Where(c => !cenas.Contains(c)))
            sb.AppendLine($"  {c}");

        Directory.CreateDirectory("Temp/TheRailway");
        File.WriteAllText("Temp/TheRailway/auditoria.txt", sb.ToString());
    }
}
