using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ferramentas de editor usadas pelas arrumações do prólogo e da cena principal (tudo vira objeto de
/// verdade na cena, para o grupo mexer depois):
///  - portas: só ficam as que dão para fora; as de dentro são desligadas (o vão fica aberto; dá para
///    religar no Inspector);
///  - móveis: põe um prefab de Assets/Prefabs/Moveis encostado numa parede de dentro da casa, sem
///    tampar porta nem outro móvel;
///  - corpo: troca o corpo antigo (male_casual) do jogador pelo prefab do Cândido novo.
/// </summary>
public static class ArrumarCasas
{
    public const string PastaMoveis = "Assets/Prefabs/Moveis";

    // ------------------------------------------------------------------ portas

    /// <summary>Desliga as portas de dentro da casa. Retorna (ficaram, desligadas).</summary>
    public static (int, int) SoPortasDeFora(Estrutura casa, StringBuilder log)
    {
        if (casa.pisos == null || casa.pisos.Length == 0 || casa.pisos[0] == null) return (0, 0);
        var pb = casa.pisos[0].bounds;
        int fora = 0, dentro = 0;
        foreach (var porta in casa.GetComponentsInChildren<PortaAutomatica>(true))
        {
            var r = porta.GetComponent<Renderer>();
            if (r == null) continue;
            var b = r.bounds;
            // o eixo fino da folha é o que atravessa a porta
            Vector3 n = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
            // de fora: de um dos lados da folha, o chão não é o piso da casa (é a escada, a varanda ou o terreno)
            bool daFora = false;
            foreach (float s in new[] { -1f, 1f })
            {
                var q = new Vector3(b.center.x, b.min.y, b.center.z) + n * s * 1.0f;
                if (!Physics.Raycast(q + Vector3.up * 1.2f, Vector3.down, out var h, 3f, ~0, QueryTriggerInteraction.Ignore)) { daFora = true; continue; }
                bool doPiso = false;
                foreach (var p in casa.pisos) if (p != null && h.collider == p) doPiso = true;
                if (!doPiso) daFora = true;
            }
            // porta trancada é parte do jogo (forçar, achar a chave): fica sempre
            if (porta.GetComponent<PortaTrancada>() != null) daFora = true;
            if (daFora) { fora++; if (!porta.gameObject.activeSelf) { Undo.RecordObject(porta.gameObject, "porta"); porta.gameObject.SetActive(true); } }
            else
            {
                dentro++;
                if (porta.gameObject.activeSelf) { Undo.RecordObject(porta.gameObject, "porta"); porta.gameObject.SetActive(false); }
            }
        }
        // casa sem nenhuma porta para fora: a(s) que tem é a entrada; ficam todas
        if (fora == 0 && dentro > 0)
        {
            foreach (var porta in casa.GetComponentsInChildren<PortaAutomatica>(true)) porta.gameObject.SetActive(true);
            log?.AppendLine($"  {casa.name}: nenhuma porta dá para fora pelo piso; as {dentro} ficam");
            return (dentro, 0);
        }
        log?.AppendLine($"  {casa.name}: {fora} porta(s) para fora, {dentro} de dentro desligada(s)");
        return (fora, dentro);
    }

    // ------------------------------------------------------------------ móveis

    public static GameObject PrefabMovel(string nome) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PastaMoveis}/{nome}.prefab");

    /// <summary>
    /// Põe um móvel encostado numa parede de dentro da casa. frente = para onde o modelo "olha"
    /// (+1 = +Z do prefab, -1 = -Z, 0 = tanto faz). Prefere lugares perto de "perto". Retorna o objeto.
    /// </summary>
    public static GameObject Mobiliar(Estrutura casa, string prefab, Transform pai, Vector3? perto, float frente, StringBuilder log, bool noMeio = false, string nome = null)
    {
        var modelo = PrefabMovel(prefab);
        if (modelo == null) { log?.AppendLine($"  AVISO: prefab {prefab} não existe"); return null; }
        return MobiliarModelo(casa, modelo, pai, perto, frente, log, noMeio, nome);
    }

    /// <summary>O mesmo que Mobiliar, com qualquer prefab (não só os da pasta Moveis).</summary>
    public static GameObject MobiliarModelo(Estrutura casa, GameObject modelo, Transform pai, Vector3? perto, float frente, StringBuilder log, bool noMeio = false, string nome = null)
    {
        string prefab = modelo.name;
        var piso = casa.pisos[0];
        var pb = piso.bounds;
        float y = pb.max.y;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(modelo, pai);
        if (nome != null) go.name = nome;
        // a rotação de base do prefab (modelos que precisam de um giro para ficar em pé) é mantida
        var baseRot = modelo.transform.rotation;
        go.transform.rotation = baseRot;
        // o tamanho de verdade, mesmo que a casa tenha escala
        var ep = pai != null ? pai.lossyScale : Vector3.one;
        go.transform.localScale = new Vector3(1f / Mathf.Max(1e-4f, ep.x), 1f / Mathf.Max(1e-4f, ep.y), 1f / Mathf.Max(1e-4f, ep.z));
        Physics.SyncTransforms();
        var bb = Limites(go);
        Vector3 tam = bb.size;
        // longe enquanto procura o lugar (a colisão dele não pode ocupar o próprio lugar)
        go.transform.position += Vector3.down * 1000f;
        Physics.SyncTransforms();
        var portas = casa.GetComponentsInChildren<PortaAutomatica>(true).Select(p => p.GetComponent<Renderer>() != null ? p.GetComponent<Renderer>().bounds.center : p.transform.position).ToList();

        float melhor = float.MaxValue; Vector3 melhorP = Vector3.zero; float melhorGiro = 0f;
        int nPiso = 0, nOcupado = 0, nPorta = 0, nParede = 0, nFrente = 0, nTotal = 0;
        var quem = new Dictionary<string, int>();
        foreach (float giro in new[] { 0f, 90f, 180f, 270f })
        {
            var rot = Quaternion.Euler(0f, giro, 0f);
            Vector3 meia = new Vector3(giro % 180f == 0f ? tam.x : tam.z, tam.y, giro % 180f == 0f ? tam.z : tam.x) * 0.5f;
            Vector3 tras = rot * Vector3.back * (frente >= 0f ? 1f : -1f);
            for (float x = pb.min.x + meia.x + 0.05f; x < pb.max.x - meia.x - 0.05f; x += 0.2f)
                for (float z = pb.min.z + meia.z + 0.05f; z < pb.max.z - meia.z - 0.05f; z += 0.2f)
                {
                    var c = new Vector3(x, y, z);
                    nTotal++;
                    // dentro da casa (o piso embaixo) e sem nada no lugar
                    if (!Physics.Raycast(c + Vector3.up * 0.5f, Vector3.down, out var hp, 1f, ~0, QueryTriggerInteraction.Ignore) || hp.collider != piso) { nPiso++; continue; }
                    var ocup = Physics.OverlapBox(c + Vector3.up * (meia.y + 0.06f), new Vector3(meia.x - 0.02f, meia.y - 0.04f, meia.z - 0.02f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    if (ocup.Length > 0) { nOcupado++; foreach (var o in ocup) quem[o.name] = quem.TryGetValue(o.name, out var q) ? q + 1 : 1; continue; }
                    // longe das portas e dos vãos
                    // da porta (ou vão) até a borda do móvel: 0,9 m livre para passar
                    float dPorta = 99f;
                    foreach (var p in portas)
                    {
                        float dx = Mathf.Max(0f, Mathf.Abs(p.x - x) - meia.x), dz = Mathf.Max(0f, Mathf.Abs(p.z - z) - meia.z);
                        dPorta = Mathf.Min(dPorta, Mathf.Sqrt(dx * dx + dz * dz));
                    }
                    if (dPorta < 0.9f) { nPorta++; continue; }
                    float nota;
                    if (noMeio)
                    {
                        // no meio do cômodo: espaço livre em volta para andar
                        if (Physics.CheckBox(c + Vector3.up * 0.9f, new Vector3(meia.x + 0.45f, 0.8f, meia.z + 0.45f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                        nota = 0f;
                    }
                    else
                    {
                        // as costas encostadas na parede e a frente livre para usar
                        float fundo = (giro % 180f == 0f ? meia.z : meia.x);
                        if (!Physics.Raycast(c + Vector3.up * 1.0f, tras, out var hw, fundo + 0.18f, ~0, QueryTriggerInteraction.Ignore)) { nParede++; continue; }
                        if (hw.collider == piso || hw.normal.y > 0.5f) { nParede++; continue; }
                        if (frente != 0f && Physics.CheckBox(c - tras * (fundo + 0.45f) + Vector3.up * 0.9f, new Vector3(0.3f, 0.7f, 0.3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) { nFrente++; continue; }
                        nota = hw.distance;
                    }
                    if (perto.HasValue) nota += Vector2.Distance(new Vector2(perto.Value.x, perto.Value.z), new Vector2(x, z)) * 0.5f;
                    if (nota < melhor) { melhor = nota; melhorP = c; melhorGiro = giro; }
                }
        }
        if (melhor == float.MaxValue)
        {
            log?.AppendLine($"  AVISO: sem lugar para {prefab} em {casa.name} (tamanho {tam:F2}; de {nTotal} pontos: fora do piso {nPiso}, ocupado {nOcupado}, porta {nPorta}, sem parede {nParede}, frente tampada {nFrente}; quem ocupa: {string.Join(", ", quem.OrderByDescending(kv => kv.Value).Take(6).Select(kv => kv.Key + " " + kv.Value))})");
            Object.DestroyImmediate(go);
            return null;
        }
        go.transform.rotation = Quaternion.Euler(0f, melhorGiro, 0f) * baseRot;
        Physics.SyncTransforms();
        bb = Limites(go);
        go.transform.position += new Vector3(melhorP.x - bb.center.x, melhorP.y - bb.min.y + 0.005f, melhorP.z - bb.center.z);
        Physics.SyncTransforms();
        log?.AppendLine($"  {go.name} em {melhorP:F1}, giro {melhorGiro}");
        return go;
    }

    public static Bounds Limites(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    /// <summary>Põe um objeto em cima de outro (no tampo), num ponto do tampo de 0 a 1.</summary>
    public static void EmCima(Transform item, GameObject movel, Vector2 ondeNoTampo)
    {
        var bm = Limites(movel);
        var bi = Limites(item.gameObject);
        var alvo = new Vector3(Mathf.Lerp(bm.min.x + 0.12f, bm.max.x - 0.12f, ondeNoTampo.x), bm.max.y, Mathf.Lerp(bm.min.z + 0.12f, bm.max.z - 0.12f, ondeNoTampo.y));
        // o tampo de verdade: raio de cima
        if (Physics.Raycast(alvo + Vector3.up * 1f, Vector3.down, out var h, 2f, ~0, QueryTriggerInteraction.Ignore)) alvo.y = h.point.y;
        float baseItem = bi.min.y - item.position.y;
        item.position = new Vector3(alvo.x, alvo.y - baseItem + 0.005f, alvo.z) + (item.position - new Vector3(bi.center.x, item.position.y, bi.center.z));
        Physics.SyncTransforms();
    }

    // ------------------------------------------------------------------ corpo

    /// <summary>Troca o corpo antigo do jogador (male_casual) pelo prefab do Cândido novo, na cena aberta.</summary>
    public static bool TrocarCorpo(StringBuilder log)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CandidoBuilder.Prefab);
        bool mudou = false;
        foreach (var fpc in Object.FindObjectsByType<StarterAssets.FirstPersonController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var velho = fpc.GetComponentInChildren<CorpoAnimado>(true);
            if (velho == null || TrocaDoCorpo.EhNovo(velho.gameObject)) continue;
            var novo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, velho.transform.parent);
            novo.name = "Corpo";
            novo.transform.localPosition = new Vector3(velho.transform.localPosition.x, 0f, velho.transform.localPosition.z);
            novo.transform.localRotation = velho.transform.localRotation;
            int camada = velho.gameObject.layer;
            foreach (var t in novo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = camada;
            foreach (var smr in novo.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            var anim = novo.GetComponent<CorpoAnimado>() ?? novo.AddComponent<CorpoAnimado>();
            anim.raiz = velho.raiz != null ? velho.raiz : velho.transform.parent;
            anim.velocidadeAndar = velho.velocidadeAndar; anim.velocidadeCorrer = velho.velocidadeCorrer;
            anim.passadaAndar = velho.passadaAndar; anim.passadaCorrer = velho.passadaCorrer;
            novo.transform.SetSiblingIndex(velho.transform.GetSiblingIndex());
            Object.DestroyImmediate(velho.gameObject);
            log?.AppendLine($"  corpo do jogador trocado pelo Cândido novo ({fpc.name})");
            mudou = true;
        }
        return mudou;
    }
}
