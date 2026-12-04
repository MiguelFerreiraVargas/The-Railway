using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Prefabs dos móveis das casas (Assets/Prefabs/Moveis), para colocar na cena à mão: cada um com o modelo,
/// a colisão no próprio modelo (do tamanho dele, anda junto), o pivô no chão, no meio, e os componentes do
/// móvel (Recipiente para vasculhar, Lavatorio na pia...). O contorno com o mouse e o resto entram sozinhos
/// no jogo. Feitos a partir do primeiro móvel de cada tipo que está nas casas da cena aberta, sem mudar a
/// cena (só lê). Comando "moveis".
/// </summary>
public static class MoveisBuilder
{
    public const string Pasta = "Assets/Prefabs/Moveis";
    private static readonly string[] pastas = { "Moveis", "Do Lado de Fora" };

    public static void Montar(StringBuilder log)
    {
        if (Application.isPlaying) { log.AppendLine("PARADO: saia do Play primeiro."); return; }
        var feitos = new HashSet<string>();
        Directory.CreateDirectory(Pasta);
        foreach (var est in Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None).OrderBy(e => e.name))
            foreach (Transform pasta in est.transform)
            {
                if (System.Array.IndexOf(pastas, pasta.name) < 0) continue;
                foreach (Transform movel in pasta)
                {
                    if (!feitos.Add(movel.name)) continue;
                    if (movel.GetComponentInChildren<Renderer>(true) == null) continue;
                    string caminho = $"{Pasta}/{Arquivo(movel.name)}.prefab";
                    // salva uma cópia do móvel como prefab (o da cena não muda nem fica ligado ao prefab)
                    PrefabUtility.SaveAsPrefabAsset(movel.gameObject, caminho);
                    var raiz = PrefabUtility.LoadPrefabContents(caminho);
                    try
                    {
                        raiz.name = movel.name;
                        raiz.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        raiz.transform.localScale = Vector3.one;
                        // pivô no chão, no meio do modelo
                        var rs = raiz.GetComponentsInChildren<Renderer>(true);
                        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                        var desloca = new Vector3(-b.center.x, -b.min.y, -b.center.z);
                        foreach (Transform filho in raiz.transform) filho.position += desloca;
                        // colisão no próprio modelo
                        ColisoresDosMoveis.PassarParaOModelo(raiz.transform);
                        bool temColisao = raiz.GetComponentsInChildren<Collider>(true).Any(c => !c.isTrigger);
                        if (!temColisao)
                            foreach (Transform filho in raiz.transform)
                                if (filho.GetComponentInChildren<Renderer>(true) != null && b.size.y > 0.3f) ColisoresDosMoveis.Ajustar(filho);
                        PrefabUtility.SaveAsPrefabAsset(raiz, caminho);
                        var comps = raiz.GetComponents<MonoBehaviour>().Select(c => c.GetType().Name);
                        // a caixa no mundo (girada e escalada como o modelo) tem que cobrir o modelo, sem sobrar muito
                        var solidos = raiz.GetComponentsInChildren<BoxCollider>(true).Where(c => !c.isTrigger).ToList();
                        Bounds? bc = null;
                        foreach (var c in solidos)
                            for (int i = 0; i < 8; i++)
                            {
                                var canto = c.transform.TransformPoint(c.center + Vector3.Scale(c.size * 0.5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                                if (bc == null) bc = new Bounds(canto, Vector3.zero); else { var x = bc.Value; x.Encapsulate(canto); bc = x; }
                            }
                        b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                        string conf = bc == null ? "SEM COLISÃO" : (Vector3.Distance(bc.Value.center, b.center) < 0.1f && bc.Value.size.magnitude < b.size.magnitude * 1.25f + 0.05f && bc.Value.size.magnitude > b.size.magnitude * 0.6f) ? "ok" : "CONFERIR";
                        if (conf != "ok")
                        {
                            foreach (var c in solidos) log.AppendLine($"      colisor {c.name}: centro {c.center:F2} tamanho {c.size:F2} escala {c.transform.lossyScale:F3} giro {c.transform.eulerAngles:F0}");
                            foreach (var r in rs) log.AppendLine($"      render {r.name} {r.GetType().Name}: {r.bounds.size:F2} malha {(r.GetComponent<MeshFilter>()?.sharedMesh != null ? r.GetComponent<MeshFilter>().sharedMesh.name + " " + r.GetComponent<MeshFilter>().sharedMesh.bounds.size.ToString("F2") : r is SkinnedMeshRenderer sk ? "skin " + sk.localBounds.size.ToString("F2") : "-")}");
                        }
                        log.AppendLine($"  [{conf}] {Path.GetFileName(caminho)}: modelo {b.size:F2}, colisão {(bc != null ? bc.Value.size.ToString("F2") : "-")} em [{string.Join("; ", solidos.Select(c => c.name))}]{(comps.Any() ? ", " + string.Join(", ", comps) : "")}");
                    }
                    finally { PrefabUtility.UnloadPrefabContents(raiz); }
                }
            }
        AssetDatabase.SaveAssets();
        log.AppendLine($"{feitos.Count} prefabs de móveis em {Pasta}");
    }

    private static string Arquivo(string nome)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) nome = nome.Replace(c, '_');
        return nome;
    }
}
