using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Páginas 10 a 13 do almanaque de George Stephenson: uma em cada acampamento dos vagões tombados
/// (perto do saco de dormir) e a última no vagão do trem, ao lado da barraca. Montadas quando a cena da
/// viagem carrega (sem mexer na cena), e as páginas antigas passam a dizer "de 13".
/// </summary>
public static class PaginasExtras
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AoIniciar()
    {
        Instalar();
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
    }

    private static void AoCarregar(Scene s, LoadSceneMode m) => Instalar();

    private static void Instalar()
    {
        if (Object.FindFirstObjectByType<ChegadaBase>(FindObjectsInactive.Include) == null) return;
        var paginas = Object.FindObjectsByType<Jornal>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(j => j.PaginaStephenson).ToList();
        if (paginas.Any(j => j.name.StartsWith("Pagina Extra"))) return;

        // as antigas foram montadas quando eram 9
        foreach (var j in paginas)
            if (j.Data != null && j.Data.EndsWith(" de 9")) j.Data = j.Data.Substring(0, j.Data.Length - 1) + Stephenson.TotalPaginas;

        // o papel das páginas antigas (mesmo material)
        Material papel = null;
        foreach (var j in paginas) { var r = j.GetComponentInChildren<Renderer>(); if (r != null) { papel = r.sharedMaterial; break; } }

        var lugares = new List<(Transform onde, string nome)>();
        foreach (var vag in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("Vagao Tombado") && t.parent != null && t.parent.name == "Estruturas").OrderBy(t => t.name))
        {
            var saco = vag.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "sleeping_bag") ?? vag.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.StartsWith("sleeping_bag"));
            lugares.Add((saco != null ? saco : vag, "acampamento do " + vag.name.ToLowerInvariant().Replace("vagao", "vagão")));
        }
        var trem = Object.FindFirstObjectByType<TrainInteraction>();
        if (trem != null)
        {
            var saco = trem.transform.root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "sleeping_bag");
            if (saco != null) lugares.Add((saco, "vagão do trem"));
        }

        for (int i = 0; i < Stephenson.PaginasExtras.Length && i < lugares.Count; i++)
        {
            int numero = 10 + i;
            var (onde, nome) = lugares[i];
            bool noTrem = trem != null && onde.IsChildOf(trem.transform.root);
            Vector3? p = noTrem ? NoVagao(onde) : NoChao(onde);
            if (p == null) continue;

            var pag = Stephenson.PaginasExtras[i];
            var go = new GameObject("Pagina Extra " + numero);
            // no vagão (não dentro da cama: senão o E escolheria DORMIR no lugar de LER)
            if (noTrem)
            {
                var vagon = trem.transform.root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "vagon");
                go.transform.SetParent(vagon != null ? vagon : trem.transform.root, true);
            }
            go.transform.SetPositionAndRotation(p.Value + Vector3.up * 0.07f, Quaternion.Euler(0f, (numero * 47f) % 360f, 0f));
            // no trem o pai tem escala de modelo: a página fica no tamanho certo no mundo
            var esc = go.transform.lossyScale;
            go.transform.localScale = new Vector3(go.transform.localScale.x / esc.x, go.transform.localScale.y / esc.y, go.transform.localScale.z / esc.z);
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true; bc.size = new Vector3(0.5f, 0.15f, 0.4f);
            var folha = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(folha.GetComponent<Collider>());
            folha.name = "Folha";
            folha.transform.SetParent(go.transform, false);
            folha.transform.localPosition = new Vector3(0f, -0.06f, 0f);
            folha.transform.localScale = new Vector3(0.3f, 0.01f, 0.4f);
            if (papel != null) folha.GetComponent<Renderer>().sharedMaterial = papel;
            var j = go.AddComponent<Jornal>();
            j.Configurar(Stephenson.Almanaque, $"George Stephenson — página {numero} de {Stephenson.TotalPaginas}", pag.manchete, pag.corpo, Stephenson.Flag(numero), pag.fala);
            j.Lugar = nome;
            go.AddComponent<DestaqueItem>();
        }
    }

    // no chão, perto do saco de dormir do acampamento, num lugar livre
    private static Vector3? NoChao(Transform perto)
    {
        Vector3 c = perto.position;
        for (float r = 1.0f; r < 4f; r += 0.4f)
            for (int k = 0; k < 12; k++)
            {
                float a = k * 30f * Mathf.Deg2Rad + r;
                var q = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (!Physics.Raycast(q + Vector3.up * 3f, Vector3.down, out var h, 8f, ~0, QueryTriggerInteraction.Ignore) || h.normal.y < 0.8f) continue;
                // no chão mesmo (não em cima do vagão tombado ou da barraca)
                var ter = Terrain.activeTerrain;
                float chao = ter != null ? ter.SampleHeight(h.point) + ter.transform.position.y : c.y;
                if (h.point.y > chao + 0.35f) continue;
                if (Physics.CheckBox(h.point + Vector3.up * 0.3f, new Vector3(0.3f, 0.25f, 0.3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                return h.point;
            }
        return null;
    }

    // em cima do saco de dormir do vagão (o piso do vagão anda com o trem)
    private static Vector3? NoVagao(Transform saco)
    {
        var r = saco.GetComponentInChildren<Renderer>();
        if (r == null) return saco.position;
        var b = r.bounds;
        return new Vector3(b.center.x, b.max.y, b.center.z);
    }
}
