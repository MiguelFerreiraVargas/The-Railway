using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// Diagnóstico (só lê, não muda nem salva nada): cada colisor de uma casa da cena aberta, em que objeto
/// está e se a caixa dele bate com os modelos daquele objeto. Comando "diagcolisores:NomeDaCasa".
/// </summary>
public static class DiagColisores
{
    public static void Rodar(string raizNome, StringBuilder log)
    {
        var raiz = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => string.Equals(t.name, raizNome, System.StringComparison.OrdinalIgnoreCase) && t.parent == null)
                   ?? Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => string.Equals(t.name, raizNome, System.StringComparison.OrdinalIgnoreCase));
        if (raiz == null) { log.AppendLine("não achei " + raizNome); return; }
        log.AppendLine($"{raiz.name} em {raiz.position:F2}, cena {raiz.gameObject.scene.name}, jogando {Application.isPlaying}");
        int ruins = 0, total = 0;
        foreach (var c in raiz.GetComponentsInChildren<Collider>(true))
        {
            total++;
            var rs = c.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
            string caminho = Caminho(c.transform, raiz);
            var bc = c.bounds;
            if (rs.Length == 0)
            {
                log.AppendLine($"  [sem modelo] {caminho} ({c.GetType().Name}{(c.isTrigger ? ", gatilho" : "")}) caixa {bc.center:F2} {bc.size:F2}");
                continue;
            }
            var br = rs[0].bounds; foreach (var r in rs) br.Encapsulate(r.bounds);
            float d = Vector3.Distance(bc.center, br.center);
            var inter = bc; bool cruza = inter.Intersects(br);
            float vol(Bounds b) => b.size.x * b.size.y * b.size.z;
            bool ruim = !cruza || d > 0.3f + 0.25f * br.extents.magnitude || vol(bc) > vol(br) * 3f + 0.05f;
            if (ruim) ruins++;
            if (ruim || c is BoxCollider)
                log.AppendLine($"  {(ruim ? "[FORA] " : "")}{caminho} ({c.GetType().Name}{(c.isTrigger ? ", gatilho" : "")}): colisor {bc.center:F2} {bc.size:F2} | modelo {br.center:F2} {br.size:F2} | distância {d:0.00}");
        }
        log.AppendLine($"total {total} colisores, {ruins} fora do modelo");
        // os móveis de todas as casas: componentes e filhos
        var tipos = new System.Collections.Generic.Dictionary<string, int>();
        foreach (var est in Object.FindObjectsByType<Estrutura>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (Transform pasta in est.transform)
                if (pasta.name == "Moveis" || pasta.name == "Do Lado de Fora")
                    foreach (Transform m in pasta)
                    {
                        string chave = m.name;
                        tipos[chave] = tipos.TryGetValue(chave, out var n) ? n + 1 : 1;
                        if (n > 0) continue;
                        var comps = string.Join(", ", m.GetComponents<Component>().Select(x => x.GetType().Name));
                        var filhos = string.Join(", ", m.Cast<Transform>().Select(x => x.name + (x.GetComponent<Collider>() != null ? "[col]" : "")));
                        log.AppendLine($"  móvel {est.name}/{pasta.name}/{m.name}: {comps} | filhos: {filhos}");
                    }
        log.AppendLine("  tipos: " + string.Join(", ", tipos.Select(kv => kv.Key + " x" + kv.Value)));
    }

    private static string Caminho(Transform t, Transform raiz)
    {
        string s = t.name;
        while (t.parent != null && t != raiz) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }
}

/// <summary>Diagnóstico: a árvore de um objeto de uma cena (abre a cena se não estiver aberta, sem salvar) com materiais e shaders. Comando "arvore:Cena:Objeto".</summary>
public static class DiagArvore
{
    public static void Rodar(string cenaNome, string objeto, StringBuilder log)
    {
        string caminho = $"Assets/Scenes/{cenaNome}.unity";
        var ativa = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        if (!string.Equals(ativa.path, caminho, System.StringComparison.OrdinalIgnoreCase))
        {
            if (ativa.isDirty) { log.AppendLine("PARADO: cena aberta com mudanças"); return; }
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(caminho);
        }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(t => string.Equals(t.name, objeto, System.StringComparison.OrdinalIgnoreCase) || t.name.ToLowerInvariant().Contains(objeto.ToLowerInvariant())).Take(3))
            Dump(t, 0, log);
    }

    private static void Dump(Transform t, int d, StringBuilder log)
    {
        if (d > 6) return;
        var r = t.GetComponent<Renderer>();
        string m = r != null ? " | " + string.Join("; ", r.sharedMaterials.Where(x => x != null).Select(x => $"{x.name}/{x.shader.name}{(x.HasProperty("_BaseMap") && x.GetTexture("_BaseMap") == null && x.HasProperty("_MainTex") && x.GetTexture("_MainTex") == null ? " SEM TEXTURA" : "")}")) + $" caixa {r.bounds.size:F1}" : "";
        var comps = string.Join(",", t.GetComponents<Component>().Where(c => c != null && !(c is Transform) && !(c is Renderer) && !(c is MeshFilter)).Select(c => c.GetType().Name));
        log.AppendLine($"{new string(' ', d * 2)}{t.name}{(t.gameObject.activeInHierarchy ? "" : " (inativo)")} pos{t.position:F1}{(comps.Length > 0 ? " [" + comps + "]" : "")}{m}");
        foreach (Transform c in t) Dump(c, d + 1, log);
    }
}
