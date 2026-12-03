using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Diagnóstico (só leitura, na cena aberta, sem salvar): móveis das casas sem colisor, itens que o
/// mouse não alcança (algo sólido na frente vindo da câmera isométrica) e portas.
/// Comando "diagcasas". Saída: Temp/TheRailway/diagcasas.txt.
/// </summary>
public static class DiagCasas
{
    public static void Rodar()
    {
        var sb = new StringBuilder();
        var cena = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!cena.path.Contains("CenaPrincipal") && !cena.isDirty)
            cena = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/CenaPrincipal.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
        Physics.SyncTransforms();
        sb.AppendLine($"cena {cena.path} suja {cena.isDirty}");
        foreach (var pi in Object.FindObjectsByType<PlayerInteractor>(FindObjectsSortMode.None))
        {
            var so = new SerializedObject(pi);
            int m = so.FindProperty("camadas").intValue;
            sb.AppendLine($"PlayerInteractor camadas: {string.Join(",", Enumerable.Range(0, 32).Where(i => (m & (1 << i)) != 0).Select(LayerMask.LayerToName))}");
        }
        var rot = Quaternion.Euler(64f, 45f, 0f);
        Vector3 daCamera = rot * Vector3.forward;

        foreach (var e in Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None).OrderBy(e => e.name))
        {
            sb.AppendLine($"== {e.name}");
            // móveis: filhos (qualquer nível) com renderer e sem colisor em si/no pai até a estrutura
            var semCol = e.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.bounds.size.y > 0.35f && r.GetComponentInParent<ItemColetavel>() == null)
                .Where(r => !TemColisor(r.transform, e.transform))
                .GroupBy(r => Raiz(r.transform, e.transform))
                .ToList();
            foreach (var g in semCol)
            {
                var b = g.First().bounds; foreach (var r in g) b.Encapsulate(r.bounds);
                sb.AppendLine($"  SEM COLISOR: {Caminho(g.Key, e.transform)} ({g.Count()} malhas) tam {b.size:F2}");
            }
            // móveis cujo colisor é só gatilho ou está desligado (o Cândido atravessa)
            foreach (var r in e.GetComponentsInChildren<MeshRenderer>().Where(r => r.bounds.size.y > 0.35f && r.GetComponentInParent<ItemColetavel>() == null))
            {
                var cs = r.GetComponentsInChildren<Collider>(true).Concat(r.GetComponentsInParent<Collider>(true).Where(c => c.transform != e.transform && !(c.transform.IsChildOf(e.transform) && e.transform.IsChildOf(c.transform)))).Distinct().ToList();
                if (cs.Count == 0) continue;
                if (cs.All(c => c.isTrigger || !c.enabled))
                    sb.AppendLine($"  SÓ GATILHO/DESLIGADO: {Caminho(r.transform, e.transform)} tam {r.bounds.size:F2} [{string.Join(", ", cs.Select(c => c.GetType().Name + (c.isTrigger ? " trig" : "") + (c.enabled ? "" : " off") + " em " + c.name))}]");
                else if (cs.All(c => c.isTrigger || !c.enabled || c.bounds.size.y < r.bounds.size.y * 0.3f))
                    sb.AppendLine($"  COLISOR BAIXO: {Caminho(r.transform, e.transform)} tam {r.bounds.size:F2}");
            }
            foreach (var it in e.GetComponentsInChildren<ItemColetavel>(true))
            {
                var cols = it.GetComponentsInChildren<Collider>();
                if (cols.Length == 0) { sb.AppendLine($"  item {it.name}: SEM COLISOR"); continue; }
                var c = cols[0];
                Vector3 alvo = c.bounds.center;
                var hits = Physics.RaycastAll(alvo - daCamera * 30f, daCamera, 30.5f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance).ToList();
                var antes = hits.TakeWhile(h => h.collider.GetComponentInParent<ItemColetavel>() != it).Where(h => !h.collider.isTrigger).Select(h => $"{h.collider.name}<{LayerMask.LayerToName(h.collider.gameObject.layer)} y{h.point.y:0.0}>").ToList();
                bool achou = hits.Any(h => h.collider.GetComponentInParent<ItemColetavel>() == it);
                var dentro = Physics.OverlapSphere(alvo, 0.02f, ~0, QueryTriggerInteraction.Ignore).Where(x => !x.transform.IsChildOf(it.transform)).Select(x => x.name).ToList();
                if (!it.gameObject.activeInHierarchy || antes.Count > 0 || !achou || dentro.Count > 0)
                    sb.AppendLine($"  item {it.name} ({it.ItemId}) ativo {it.gameObject.activeInHierarchy} trigger {c.isTrigger} tam {c.bounds.size:F2}: na frente [{string.Join(", ", antes.Distinct())}] dentro de [{string.Join(", ", dentro)}] raio acha {achou}");
            }
            foreach (var p in e.GetComponentsInChildren<PortaAutomatica>(true))
                sb.AppendLine($"  porta {Caminho(p.transform, e.transform)} dist {p.distanciaAbrir} trancada {p.trancada} cols {p.GetComponents<Collider>().Length}");
        }
        var soltos = Object.FindObjectsByType<ItemColetavel>(FindObjectsSortMode.None).Where(i => i.GetComponentInParent<Estrutura>() == null).ToList();
        sb.AppendLine($"itens fora de estruturas: {soltos.Count}");
        File.WriteAllText("Temp/TheRailway/diagcasas.txt", sb.ToString());
    }

    /// <summary>O que tem dentro do trem com cara de cama (comando "diagtrem").</summary>
    public static void Trem()
    {
        var sb = new StringBuilder();
        foreach (var t in Object.FindObjectsByType<TrainInteraction>(FindObjectsSortMode.None))
        {
            var raiz = t.transform.root;
            sb.AppendLine($"trem {t.name} raiz {raiz.name} escala {t.transform.lossyScale}");
            foreach (var r in raiz.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name.ToLowerInvariant();
                string cam = "";
                for (var x = r.transform; x != null && x != raiz; x = x.parent) cam = x.name + "/" + cam;
                string c = cam.ToLowerInvariant();
                if (!(c.Contains("cama") || c.Contains("bed") || c.Contains("colch") || c.Contains("mattress") || c.Contains("beliche") || c.Contains("travesseiro") || c.Contains("pillow"))) continue;
                sb.AppendLine($"  {cam} tam {r.bounds.size:F2} pos {r.bounds.center:F1} colisor {r.GetComponentInParent<Collider>() != null || r.GetComponentInChildren<Collider>() != null}");
            }
        }
        // qualquer cama perto de um trem/vagão (até 25 m) ou dentro de algo com "vag"/"trem"/"train" no caminho
        var trens = Object.FindObjectsByType<TrainInteraction>(FindObjectsSortMode.None).Select(t => t.transform.position).ToList();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string cam = "";
            for (var x = r.transform; x != null; x = x.parent) cam = x.name + "/" + cam;
            string c = cam.ToLowerInvariant();
            if (!(c.Contains("cama") || c.Contains("bed") || c.Contains("colch") || c.Contains("mattress") || c.Contains("beliche") || c.Contains("sleep") || c.Contains("tent"))) continue;
            float dmin = trens.Count > 0 ? trens.Min(p => Vector3.Distance(p, r.bounds.center)) : 999f; bool perto = dmin < 25f || c.Contains("sleep") || c.Contains("tent");
            if (!perto && !(c.Contains("vag") || c.Contains("trem") || c.Contains("train") || c.Contains("locomot"))) continue;
            sb.AppendLine($"  CAMA: {cam} tam {r.bounds.size:F2} pos {r.bounds.center:F1} colisor {r.GetComponentInParent<Collider>() != null || r.GetComponentInChildren<Collider>() != null} est {r.GetComponentInParent<Estrutura>()?.name} dist trem {dmin:F1}");
        }
        File.WriteAllText("Temp/TheRailway/diagtrem.txt", sb.ToString());
    }

    private static bool TemColisor(Transform t, Transform topo)
    {
        if (t.GetComponentInChildren<Collider>() != null) return true;
        for (var x = t; x != null && x != topo; x = x.parent) if (x.GetComponent<Collider>() != null) return true;
        return false;
    }

    // o objeto logo abaixo de um agrupador (filho de "Moveis", "Decoracao" etc.)
    private static Transform Raiz(Transform t, Transform topo)
    {
        var x = t;
        while (x.parent != null && x.parent != topo && x.parent.parent != topo) x = x.parent;
        return x;
    }

    private static string Caminho(Transform t, Transform topo)
    {
        string s = t.name;
        for (var x = t.parent; x != null && x != topo; x = x.parent) s = x.name + "/" + s;
        return s;
    }
}
