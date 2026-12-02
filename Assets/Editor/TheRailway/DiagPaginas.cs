using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Diagnóstico (só leitura): onde estão as páginas de Stephenson e os jornais nas cenas, o que encosta
/// nelas e se ficam embaixo de algo. Comando "paginas". Saída: Temp/TheRailway/paginas.txt + fotos.
/// </summary>
public static class DiagPaginas
{
    public static void Rodar()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Stephenson: {Stephenson.Paginas.Length} páginas na lista, total {Stephenson.TotalPaginas}");
        foreach (var cena in new[] { "Assets/Scenes/CenaPrincipal.unity", "Assets/Scenes/Prologo.unity" })
        {
            EditorSceneManager.OpenScene(cena, OpenSceneMode.Single);
            var jornais = Object.FindObjectsByType<Jornal>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            sb.AppendLine($"== {cena}: {jornais.Length} jornais/páginas");
            int i = 0;
            foreach (var j in jornais.OrderBy(j => j.name))
            {
                var so = new SerializedObject(j);
                string flag = so.FindProperty("flag").stringValue, data = so.FindProperty("data").stringValue;
                var p = j.transform.position;
                var est = j.GetComponentInParent<Estrutura>();
                var encosta = Physics.OverlapBox(p, new Vector3(0.2f, 0.12f, 0.2f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => !c.transform.IsChildOf(j.transform)).Select(c => c.name).Distinct().ToList();
                var acima = Physics.RaycastAll(p + Vector3.up * 0.05f, Vector3.up, 1.6f, ~0, QueryTriggerInteraction.Ignore).Select(h => $"{h.collider.name}@{h.distance:0.00}").ToList();
                sb.AppendLine($"  {j.name} [{flag}] {data} ativo {j.gameObject.activeInHierarchy} em {p:F1} casa {(est != null ? est.name : "-")} encosta: {string.Join(", ", encosta)} | acima (1,6 m): {string.Join(", ", acima)}");
                if (cena.Contains("CenaPrincipal") && j.name.StartsWith("Pagina") && i < 9)
                {
                    PrologoFotos.Foto($"pagina_{i + 1}", p + new Vector3(0.05f, 1.1f, -0.25f), p);
                    var chao = Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).Select(h => $"{h.collider.name} y={h.point.y:0.00}").ToList();
                    sb.AppendLine($"     página y={p.y:0.00}, folha y={p.y - 0.06f:0.00}; de cima para baixo: {string.Join(", ", chao)}");
                    i++;
                }
            }
        }
        File.WriteAllText("Temp/TheRailway/paginas.txt", sb.ToString());
        EditorSceneManager.OpenScene("Assets/Scenes/CenaPrincipal.unity", OpenSceneMode.Single);
    }
}
