using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Corta as malhas grandes das casas (paredes e telhado inteiros numa malha só) em blocos de 2,5 m x 1,25 m de
/// altura, salvos como objetos da cena (comando "fatiarcasas"). Por quê: com a parede inteira numa peça só, a
/// transparência (OcultarObstaculos) só conseguia apagar a casa inteira — as paredes do fundo também ficavam
/// fantasmas. Em blocos, como no Project Zomboid, somem só os pedaços entre a câmera e o Cândido, e a parte
/// alta das paredes some junto com o telhado quando ele está dentro; o fundo fica sólido.
/// Por fora a casa fica idêntica (é a mesma malha, só dividida). O renderer original fica desligado (o colisor
/// dele continua). "fatiarcasas:desfazer" apaga as fatias e religa os originais.
/// </summary>
public static class FatiarCasas
{
    public const float Celula = 2.5f, Faixa = 1.25f;
    private const string Pasta = "Assets/Models/Fatias";

    public static void Rodar(bool desfazer, StringBuilder log) => Rodar(desfazer, "", log);

    /// <summary>"filtro": só as casas com esse pedaço no nome (vazio = todas).</summary>
    public static void Rodar(bool desfazer, string filtro, StringBuilder log)
    {
        var ativa = EditorSceneManager.GetActiveScene();
        if (ativa.isDirty) { log.AppendLine($"PARADO: a cena {ativa.name} tem mudanças não salvas."); return; }
        string voltar = ativa.path;
        foreach (var caminho in new[] { IsometricoBuilder.ScenePath, "Assets/Scenes/Prologo.unity" })
        {
            var cena = EditorSceneManager.OpenScene(caminho, OpenSceneMode.Single);
            log.AppendLine("== " + cena.name);
            foreach (var casa in Object.FindObjectsByType<Estrutura>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(e => e.name))
            {
                if (casa.GetComponentInParent<TrainInteraction>() != null || casa.transform.root.GetComponentInChildren<TrainInteraction>(true) != null) continue;
                if (!string.IsNullOrEmpty(filtro) && !casa.name.ToLowerInvariant().Contains(filtro)) continue;
                // casas que já têm as paredes em pedaços (as casas velhas, com "Paredes") não precisam
                bool jaEmPedacos = casa.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Paredes");
                if (desfazer || jaEmPedacos) Desfazer(casa, log); else Fatiar(casa, cena.name, log);
            }
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
        }
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(voltar)) EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
    }

    private static void Desfazer(Estrutura casa, StringBuilder log)
    {
        int n = 0;
        foreach (var f in casa.GetComponentsInChildren<FatiaDeParede>(true).Select(f => f.transform.parent).Distinct().ToList())
        {
            if (f == null || f.name != "Fatias") continue;
            var dono = f.parent != null ? f.parent.GetComponent<MeshRenderer>() : null;
            if (dono != null) dono.enabled = true;
            Object.DestroyImmediate(f.gameObject);
            n++;
        }
        string asset = $"{Pasta}/{casa.gameObject.scene.name} - {casa.name}.asset";
        if (AssetDatabase.LoadAssetAtPath<Object>(asset) != null) AssetDatabase.DeleteAsset(asset);
        if (n > 0) log.AppendLine($"  {casa.name}: {n} malhas voltaram inteiras");
    }

    private static void Fatiar(Estrutura casa, string cena, StringBuilder log)
    {
        if (casa.GetComponentInChildren<FatiaDeParede>(true) != null) { log.AppendLine($"  {casa.name}: já fatiada"); return; }
        var pisos = new HashSet<Collider>(casa.pisos ?? new Collider[0]);
        var alvos = new List<MeshRenderer>();
        foreach (var mr in casa.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mr.enabled) continue;
            var b = mr.bounds;
            if (Mathf.Max(b.size.x, b.size.z) < 4f || b.size.y < 0.5f) continue;           // só as peças grandes (paredes, telhado)
            if (mr.GetComponentInParent<Interagivel>() != null) continue;                     // portas, móveis de vasculhar
            if (mr.GetComponent<Collider>() is Collider c && pisos.Contains(c)) continue;      // o piso fica inteiro
            if (mr.GetComponentInParent<FatiaDeParede>() != null) continue;
            alvos.Add(mr);
        }
        if (alvos.Count == 0) { log.AppendLine($"  {casa.name}: nada grande para fatiar"); return; }

        if (!AssetDatabase.IsValidFolder(Pasta)) AssetDatabase.CreateFolder("Assets/Models", "Fatias");
        string asset = $"{Pasta}/{cena} - {casa.name}.asset";
        Object principal = AssetDatabase.LoadAssetAtPath<Object>(asset);
        int total = 0;
        foreach (var mr in alvos)
        {
            var mf = mr.GetComponent<MeshFilter>();
            var pedacos = Cortar(mf.sharedMesh, mr.transform.localToWorldMatrix);
            if (pedacos.Count <= 1) continue;
            var pai = new GameObject("Fatias");
            pai.transform.SetParent(mr.transform, false);
            pai.layer = mr.gameObject.layer;
            GameObjectUtility.SetStaticEditorFlags(pai, GameObjectUtility.GetStaticEditorFlags(mr.gameObject));
            int k = 0;
            foreach (var m in pedacos)
            {
                m.name = $"{casa.name} - {mr.name} - {k}";
                if (principal == null) { AssetDatabase.CreateAsset(m, asset); principal = m; }
                else AssetDatabase.AddObjectToAsset(m, principal);
                var go = new GameObject($"Fatia {k}", typeof(MeshFilter), typeof(MeshRenderer), typeof(FatiaDeParede));
                go.transform.SetParent(pai.transform, false);
                go.layer = mr.gameObject.layer;
                GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(mr.gameObject));
                go.GetComponent<MeshFilter>().sharedMesh = m;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterials = mr.sharedMaterials;
                r.shadowCastingMode = mr.shadowCastingMode; r.receiveShadows = mr.receiveShadows;
                r.lightProbeUsage = mr.lightProbeUsage; r.reflectionProbeUsage = mr.reflectionProbeUsage;
                k++;
            }
            mr.enabled = false; // o colisor (se tiver) continua no objeto original
            total += k;
            log.AppendLine($"  {casa.name}/{mr.name}: {k} fatias");
        }
        log.AppendLine($"  {casa.name}: {total} fatias no total");
    }

    // divide os triângulos pela célula do centro de cada um (no mundo); cada pedaço vira uma malha compacta
    private static List<Mesh> Cortar(Mesh m, Matrix4x4 paraMundo)
    {
        var v = m.vertices; var nrm = m.normals; var tg = m.tangents; var cor = m.colors;
        var uv = new List<Vector2>(); m.GetUVs(0, uv);
        var uv2 = new List<Vector2>(); m.GetUVs(1, uv2);
        var grupos = new Dictionary<Vector3Int, List<int>[]>();
        for (int s = 0; s < m.subMeshCount; s++)
        {
            var tri = m.GetTriangles(s);
            for (int i = 0; i < tri.Length; i += 3)
            {
                Vector3 c = paraMundo.MultiplyPoint3x4((v[tri[i]] + v[tri[i + 1]] + v[tri[i + 2]]) / 3f);
                var chave = new Vector3Int(Mathf.FloorToInt(c.x / Celula), Mathf.FloorToInt(c.y / Faixa), Mathf.FloorToInt(c.z / Celula));
                if (!grupos.TryGetValue(chave, out var porSub)) { porSub = new List<int>[m.subMeshCount]; grupos[chave] = porSub; }
                if (porSub[s] == null) porSub[s] = new List<int>();
                porSub[s].Add(tri[i]); porSub[s].Add(tri[i + 1]); porSub[s].Add(tri[i + 2]);
            }
        }
        var saida = new List<Mesh>();
        foreach (var porSub in grupos.Values)
        {
            var mapa = new Dictionary<int, int>();
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nt = new List<Vector4>(); var nc = new List<Color>();
            var nu = new List<Vector2>(); var nu2 = new List<Vector2>();
            var subs = new List<int>[porSub.Length];
            for (int s = 0; s < porSub.Length; s++)
            {
                subs[s] = new List<int>();
                if (porSub[s] == null) continue;
                foreach (int idx in porSub[s])
                {
                    if (!mapa.TryGetValue(idx, out int novo))
                    {
                        novo = nv.Count; mapa[idx] = novo;
                        nv.Add(v[idx]);
                        if (nrm.Length == v.Length) nn.Add(nrm[idx]);
                        if (tg.Length == v.Length) nt.Add(tg[idx]);
                        if (cor.Length == v.Length) nc.Add(cor[idx]);
                        if (uv.Count == v.Length) nu.Add(uv[idx]);
                        if (uv2.Count == v.Length) nu2.Add(uv2[idx]);
                    }
                    subs[s].Add(novo);
                }
            }
            var p = new Mesh();
            if (nv.Count > 65000) p.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            p.SetVertices(nv);
            if (nn.Count == nv.Count) p.SetNormals(nn);
            if (nt.Count == nv.Count) p.SetTangents(nt);
            if (nc.Count == nv.Count) p.SetColors(nc);
            if (nu.Count == nv.Count) p.SetUVs(0, nu);
            if (nu2.Count == nv.Count) p.SetUVs(1, nu2);
            p.subMeshCount = subs.Length;
            for (int s = 0; s < subs.Length; s++) p.SetTriangles(subs[s], s);
            p.RecalculateBounds();
            saida.Add(p);
        }
        return saida;
    }
}
