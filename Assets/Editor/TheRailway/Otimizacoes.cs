using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Liga as otimizações de renderização nas configurações do projeto (comando "otimizar", ou "otimizar:desligar" para voltar):
///  - GPU Resident Drawer (Unity 6): desenha por instancing (BatchRendererGroup) todas as malhas repetidas
///    que usam o mesmo material (grama, flores, trilhos, carvão, latas...), sem trocar nenhum objeto da cena;
///  - mantém as variantes de shader do BatchRendererGroup no build (sem elas o Resident Drawer não funciona fora do editor).
/// Só mexe no pipeline do nível de qualidade "PC" (o que o jogo usa) e nas configurações gráficas.
/// </summary>
public static class Otimizacoes
{
    public static void Rodar(string arg, StringBuilder log)
    {
        if (arg == "cena") { Cena(log); return; }
        if (arg == "malhas") { Malhas(log); return; }
        if (arg == "lod" || arg == "lod:desligar") { Lod(arg == "lod", log); return; }
        bool ligar = arg != "desligar";
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        if (urp == null) { log.AppendLine("ERRO: PC_RPAsset não encontrado"); return; }

        urp.gpuResidentDrawerMode = ligar ? GPUResidentDrawerMode.InstancedDrawing : GPUResidentDrawerMode.Disabled;
        EditorUtility.SetDirty(urp);
        log.AppendLine($"  GPU Resident Drawer: {urp.gpuResidentDrawerMode} (SRP Batcher {urp.useSRPBatcher})");

        // Project Settings > Graphics > BatchRendererGroup Variants = Keep All (2)
        var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
        if (gs != null)
        {
            var so = new SerializedObject(gs);
            var p = so.FindProperty("m_BrgStripping");
            if (p != null)
            {
                p.intValue = ligar ? 2 : 0;
                so.ApplyModifiedPropertiesWithoutUndo();
                log.AppendLine($"  BatchRendererGroup Variants: {p.intValue} (2 = manter todas)");
            }
        }
        AssetDatabase.SaveAssets();
    }

    /// <summary>Modelos com malhas pesadas que ganham Mesh LOD (níveis de detalhe gerados na importação).</summary>
    public static readonly string[] ModelosComLod =
    {
        "Assets/Models/steam-train.fbx",                    // locomotiva: ~170 mil triângulos (138 mil só na cabine)
        "Assets/Models/freight-train-car/source/vagon.fbx", // vagão: 14,8 mil por malha, 4 na cena principal
    };

    // Mesh LOD (Unity 6.2): o importador gera versões mais simples dentro da mesma malha e o Unity escolhe
    // sozinho pelo tamanho na tela. Nada na cena muda (mesmas malhas, mesmos objetos).
    private static void Lod(bool ligar, StringBuilder log)
    {
        foreach (var caminho in ModelosComLod)
        {
            var imp = AssetImporter.GetAtPath(caminho) as ModelImporter;
            if (imp == null) { log.AppendLine($"  AVISO: {caminho} não é um modelo"); continue; }
            if (imp.generateMeshLods == ligar) { log.AppendLine($"  {caminho}: já está {(ligar ? "com" : "sem")} Mesh LOD"); continue; }
            imp.generateMeshLods = ligar;
            imp.SaveAndReimport();
            var malhas = AssetDatabase.LoadAllAssetsAtPath(caminho).OfType<Mesh>().ToList();
            log.AppendLine($"  {caminho}: Mesh LOD {(ligar ? "ligado" : "desligado")}; níveis por malha: {string.Join(", ", malhas.Where(m => Tris(m) > 3000).Select(m => $"{m.name} {m.lodCount}"))}");
        }
    }

    // lista as malhas pesadas das cenas (em edição, antes do lote estático), com o arquivo de origem
    private static void Malhas(StringBuilder log)
    {
        var ativa = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        if (ativa.isDirty) { log.AppendLine($"PARADO: a cena {ativa.name} tem mudanças não salvas."); return; }
        string voltar = ativa.path;
        foreach (var caminho in new[] { IsometricoBuilder.ScenePath, "Assets/Scenes/Prologo.unity" })
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(caminho, UnityEditor.SceneManagement.OpenSceneMode.Single);
            log.AppendLine("== " + caminho);
            var grupos = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(mf => mf.sharedMesh != null && mf.GetComponent<MeshRenderer>() != null)
                .GroupBy(mf => mf.sharedMesh)
                .Select(g => (mesh: g.Key, n: g.Count(), tris: Tris(g.Key), exemplo: g.First()))
                .Where(x => x.tris >= 3000)
                .OrderByDescending(x => (long)x.n * x.tris);
            foreach (var x in grupos.Take(20))
                log.AppendLine($"  {(long)x.n * x.tris / 1000,5}k  {x.n} x {x.tris}  {x.mesh.name}  <- {AssetDatabase.GetAssetPath(x.mesh)}  (ex.: {x.exemplo.transform.root.name}/{x.exemplo.name})");
        }
        if (!string.IsNullOrEmpty(voltar)) UnityEditor.SceneManagement.EditorSceneManager.OpenScene(voltar, UnityEditor.SceneManagement.OpenSceneMode.Single);
    }

    private static int Tris(Mesh m) { long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i); return (int)(n / 3); }

    /// <summary>
    /// Põe o InstanciaDeVegetacao no gerador de vegetação da CenaPrincipal (objeto de verdade, dá para
    /// desligar no Inspector) e salva a cena. Não roda com cena aberta com mudanças não salvas.
    /// </summary>
    private static void Cena(StringBuilder log)
    {
        var ativa = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        if (ativa.isDirty) { log.AppendLine($"PARADO: a cena {ativa.name} tem mudanças não salvas."); return; }
        string voltar = ativa.path;
        var cena = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(IsometricoBuilder.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
        foreach (var sp in Object.FindObjectsByType<ProceduralVegetationSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sp.GetComponent<InstanciaDeVegetacao>() != null) { log.AppendLine($"  {sp.name}: já tem InstanciaDeVegetacao"); continue; }
            sp.gameObject.AddComponent<InstanciaDeVegetacao>().celula = sp.chunkSize;
            log.AppendLine($"  {sp.name}: InstanciaDeVegetacao adicionado (célula {sp.chunkSize} m)");
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(cena);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(cena);
        log.AppendLine("cena salva: " + IsometricoBuilder.ScenePath);
        if (!string.IsNullOrEmpty(voltar) && voltar != IsometricoBuilder.ScenePath) UnityEditor.SceneManagement.EditorSceneManager.OpenScene(voltar, UnityEditor.SceneManagement.OpenSceneMode.Single);
    }
}
