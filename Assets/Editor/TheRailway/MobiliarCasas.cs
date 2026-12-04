using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Mobília as casas da CenaPrincipal por CONJUNTOS arrumados, como numa casa de verdade (comando "mobiliarcasas"):
///  - sala: sofá encostado na parede, mesinha de centro na frente dele, abajur do lado;
///  - cozinha: geladeira, bancada e fogão em fila na mesma parede;
///  - quarto: cama encostada pela cabeceira, criado-mudo do lado da cabeceira.
/// Cada conjunto vai para um canto diferente da casa. A primeira peça escolhe o lugar (encostada numa parede, longe
/// das portas, sem bater em nada: ArrumarCasas.MobiliarModelo); as outras são postas em relação a ela, alinhadas,
/// e só entram se couberem. A frente de cada móvel é o lado mais baixo (o encosto/cabeceira vai para a parede).
/// Nada de tralha solta no meio. A geladeira vira móvel de vasculhar. Tudo fica em "Moveis da Casa" (dá para
/// mexer no editor); rodar de novo apaga e refaz esse grupo — os móveis que a casa já tinha não são tocados.
/// </summary>
public static class MobiliarCasas
{
    private const string M = "Assets/Prefabs/Moveis/";
    private const string V = "Assets/CalebeAssets3D/VNB - Home Set/Prefabs/";

    public static void Rodar(StringBuilder log) => Rodar(true, log);

    public static void Rodar(bool refazer, StringBuilder log)
    {
        var ativa = EditorSceneManager.GetActiveScene();
        if (ativa.isDirty) { log.AppendLine($"PARADO: a cena {ativa.name} tem mudanças não salvas."); return; }
        string voltar = ativa.path;
        var cena = EditorSceneManager.OpenScene(IsometricoBuilder.ScenePath, OpenSceneMode.Single);
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t != null && t.name == "Moveis da Casa").ToList())
            Object.DestroyImmediate(t.gameObject);
        Physics.SyncTransforms();
        int total = 0;
        foreach (var casa in Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None).OrderBy(e => e.name))
        {
            if (casa.GetComponentInParent<TrainInteraction>() != null || casa.transform.root.GetComponentInChildren<TrainInteraction>(true) != null) continue;
            if (casa.pisos == null || casa.pisos.Length == 0 || casa.pisos[0] == null) continue;
            if (casa.name.ToLowerInvariant().Contains("mercad")) continue; // a loja já tem as prateleiras dela
            total += Mobiliar(casa, log);
        }
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        log.AppendLine($"{total} peças; cena salva");
        if (!string.IsNullOrEmpty(voltar) && voltar != IsometricoBuilder.ScenePath) EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
    }

    private static int Mobiliar(Estrutura casa, StringBuilder log)
    {
        var pb = casa.pisos[0].bounds;
        var pai = new GameObject("Moveis da Casa").transform;
        pai.SetParent(casa.transform, false);
        // o que a casa já tem (pelo nome), para não repetir o conjunto
        var tem = new HashSet<string>(casa.GetComponentsInChildren<Transform>(true).Where(t => !t.IsChildOf(pai)).Select(t => Limpo(t.name).ToLowerInvariant()));
        Vector3 Canto(float u, float v) => new Vector3(Mathf.Lerp(pb.min.x, pb.max.x, u), pb.max.y, Mathf.Lerp(pb.min.z, pb.max.z, v));
        int n = 0;

        // sala
        if (!tem.Contains("sofa de sala") && !tem.Contains("sofa"))
        {
            var sofa = Principal(casa, M + "Sofa de Sala.prefab", pai, Canto(0.25f, 0.25f));
            if (sofa != null)
            {
                n++;
                if (Junto(casa, M + "Mesinha de Centro.prefab", pai, sofa, frente: 1f, lado: 0f) != null) n++;
                if (Junto(casa, V + "Decoration/Lamp 1.prefab", pai, sofa, frente: 0f, lado: 1f, encostado: true) != null
                    || Junto(casa, V + "Decoration/Lamp 1.prefab", pai, sofa, frente: 0f, lado: -1f, encostado: true) != null) n++;
            }
        }
        // cozinha: geladeira, bancada e fogão em fila
        if (!tem.Contains("geladeira velha") && !tem.Contains("fridge"))
        {
            var geladeira = Principal(casa, M + "Geladeira Velha.prefab", pai, Canto(0.75f, 0.25f));
            if (geladeira != null)
            {
                n++;
                Vasculhar(geladeira, casa, "geladeira", Recipiente.Tipo.Geladeira);
                foreach (float s in new[] { 1f, -1f })
                {
                    var bancada = Junto(casa, V + "Kitchen/Counter (Separated).prefab", pai, geladeira, 0f, s, encostado: true);
                    if (bancada == null) continue;
                    n++;
                    if (Junto(casa, V + "Kitchen/Oven.prefab", pai, bancada, 0f, s, encostado: true) != null) n++;
                    break;
                }
            }
        }
        // quarto: cama e criado-mudo do lado da cabeceira
        if (!tem.Contains("cama") && !tem.Contains("colchao"))
        {
            var cama = Principal(casa, M + "Cama.prefab", pai, Canto(0.75f, 0.75f));
            if (cama != null)
            {
                n++;
                if (Junto(casa, M + "Criado-mudo.prefab", pai, cama, frente: 0f, lado: 1f, encostado: true) != null
                    || Junto(casa, M + "Criado-mudo.prefab", pai, cama, frente: 0f, lado: -1f, encostado: true) != null) n++;
            }
        }
        foreach (Transform c in pai)
            if (c.GetComponentInChildren<Collider>() == null)
                foreach (var mf in c.GetComponentsInChildren<MeshFilter>()) ColisoresDosMoveis.Ajustar(mf.transform);
        Physics.SyncTransforms();
        log.AppendLine($"  {casa.name}: {n} peças em conjunto");
        return n;
    }

    // a primeira peça do conjunto: encostada numa parede, com a frente (lado mais baixo) para o cômodo
    private static GameObject Principal(Estrutura casa, string caminho, Transform pai, Vector3 perto)
    {
        var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
        if (modelo == null) return null;
        var go = ArrumarCasas.MobiliarModelo(casa, modelo, pai, perto, Frente(modelo), null);
        if (go != null && go.GetComponentInChildren<Collider>() == null)
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) ColisoresDosMoveis.Ajustar(mf.transform);
        Physics.SyncTransforms();
        return go;
    }

    /// <summary>
    /// Põe uma peça em relação a outra (a "base"): "frente" e "lado" em múltiplos do tamanho das duas (1 = encostada
    /// na frente / do lado direito). Mesma direção da base; "encostado" alinha as costas na mesma parede.
    /// Só entra se couber (sem bater em nada, em cima do piso da casa).
    /// </summary>
    private static GameObject Junto(Estrutura casa, string caminho, Transform pai, GameObject baseGo, float frente, float lado, bool encostado = false)
    {
        var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
        if (modelo == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(modelo, pai);
        var ep = pai.lossyScale;
        go.transform.localScale = new Vector3(1f / ep.x, 1f / ep.y, 1f / ep.z);
        // a frente da peça nova para o mesmo lado da frente da base
        float fBase = FrenteDe(baseGo), fNovo = Frente(modelo);
        Vector3 frenteBase = Quaternion.Euler(0f, baseGo.transform.eulerAngles.y, 0f) * Vector3.forward * fBase;
        go.transform.rotation = Quaternion.LookRotation(frenteBase * fNovo, Vector3.up) * modelo.transform.rotation;
        Physics.SyncTransforms();
        var bb = ArrumarCasas.Limites(baseGo);
        var nb = ArrumarCasas.Limites(go);
        Vector3 direita = Vector3.Cross(Vector3.up, frenteBase).normalized;
        float largBase = Mathf.Abs(Vector3.Dot(bb.size, direita)), largNovo = Mathf.Abs(Vector3.Dot(nb.size, direita));
        float profBase = Mathf.Abs(Vector3.Dot(bb.size, frenteBase)), profNovo = Mathf.Abs(Vector3.Dot(nb.size, frenteBase));
        Vector3 c = bb.center;
        c += direita * lado * ((largBase + largNovo) * 0.5f + 0.04f);
        c += frenteBase * frente * ((profBase + profNovo) * 0.5f + 0.35f); // na frente, com espaço para as pernas
        if (encostado) c += frenteBase * ((profNovo - profBase) * 0.5f);   // as costas na mesma linha da base
        float y = casa.pisos[0].bounds.max.y;
        go.transform.position += new Vector3(c.x - nb.center.x, y - nb.min.y + 0.005f, c.z - nb.center.z);
        Physics.SyncTransforms();
        nb = ArrumarCasas.Limites(go);
        // cabe? em cima do piso desta casa e sem bater em nada (fora ela mesma)
        bool piso = Physics.Raycast(new Vector3(nb.center.x, y + 0.5f, nb.center.z), Vector3.down, out var h, 1.2f, ~0, QueryTriggerInteraction.Ignore) && casa.pisos.Contains(h.collider);
        bool bate = Physics.OverlapBox(nb.center + Vector3.up * 0.03f, nb.extents - new Vector3(0.04f, 0.06f, 0.04f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
            .Any(col => !col.transform.IsChildOf(go.transform) && !casa.pisos.Contains(col));
        if (!piso || bate) { Object.DestroyImmediate(go); return null; }
        if (go.GetComponentInChildren<Collider>() == null)
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) ColisoresDosMoveis.Ajustar(mf.transform);
        Physics.SyncTransforms();
        return go;
    }

    // de que lado é a frente: o lado mais baixo do modelo (encosto de sofá, cabeceira e costas ficam do lado alto)
    private static float Frente(GameObject modelo)
    {
        float altoMais = 0f, altoMenos = 0f;
        foreach (var mf in modelo.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var m = mf.transform.localToWorldMatrix;
            Vector3[] vs;
            try { vs = mf.sharedMesh.vertices; } catch { continue; }
            foreach (var v in vs)
            {
                var p = modelo.transform.InverseTransformPoint(m.MultiplyPoint3x4(v));
                if (p.z > 0.05f) altoMais = Mathf.Max(altoMais, p.y); else if (p.z < -0.05f) altoMenos = Mathf.Max(altoMenos, p.y);
            }
        }
        if (Mathf.Abs(altoMais - altoMenos) < 0.08f) return 1f;
        return altoMais > altoMenos ? -1f : 1f;
    }

    private static float FrenteDe(GameObject go)
    {
        var src = PrefabUtility.GetCorrespondingObjectFromSource(go);
        return src != null ? Frente(src) : 1f;
    }

    private static void Vasculhar(GameObject go, Estrutura casa, string nome, Recipiente.Tipo tipo)
    {
        if (go.GetComponentInChildren<Recipiente>() != null) return;
        var r = go.AddComponent<Recipiente>();
        r.tipo = tipo;
        r.flag = $"casa.{casa.name}.{nome}".ToLowerInvariant().Replace(' ', '_');
        r.semente = Mathf.Abs((casa.name + nome).GetHashCode()) % 100000;
        r.minimo = 0; r.maximo = 2;
        if (go.GetComponent<Collider>() == null)
        {
            var b = ArrumarCasas.Limites(go);
            var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true;
            bc.center = go.transform.InverseTransformPoint(b.center);
            var e = go.transform.lossyScale;
            bc.size = new Vector3(b.size.x / Mathf.Abs(e.x), b.size.y / Mathf.Abs(e.y), b.size.z / Mathf.Abs(e.z));
        }
    }

    private static string Limpo(string n)
    {
        int i = n.IndexOf(" ("); if (i > 0) n = n.Substring(0, i);
        return n.Trim();
    }
}
