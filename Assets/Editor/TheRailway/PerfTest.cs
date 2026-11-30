using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;

/// <summary>
/// Mede o jogo rodando na cena principal (tempo de quadro, desenho, triângulos, materiais, memória e lixo
/// de memória por quadro) perto da casa do começo e no meio dos trilhos, e compara desligando os
/// contornos e o LOD de malha. Relatório: Temp/TheRailway/perftest.txt.
/// </summary>
[InitializeOnLoad]
public static class PerfTest
{
    private const string Key = "TheRailway.PerfTest";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa;
    private static float marca;
    private static int quadros; private static double somaMs; private static long lixoIni; private static int gcIni;
    private static float maxMs;

    static PerfTest()
    {
        EditorApplication.playModeStateChanged += c =>
        {
            if (!SessionState.GetBool(Key, false)) return;
            if (c == PlayModeStateChange.EnteredPlayMode) { inicio = EditorApplication.timeSinceStartup; etapa = 0; marca = 0f; log.Clear(); EditorApplication.update += Tick; }
            if (c == PlayModeStateChange.EnteredEditMode) { SessionState.SetBool(Key, false); EditorApplication.update -= Tick; PlayerSettings.runInBackground = SessionState.GetBool(Key + ".bg", false); }
        };
    }

    public static void Start()
    {
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty) { File.WriteAllText("Temp/TheRailway/perftest.txt", "PARADO: há cena com mudanças não salvas."); return; }
        SessionState.SetBool(Key, true);
        SessionState.SetBool(Key + ".bg", PlayerSettings.runInBackground);
        PlayerSettings.runInBackground = true;
        EditorSceneManager.OpenScene(IsometricoBuilder.ScenePath, OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    private static void ComecarMedida() { quadros = 0; somaMs = 0; maxMs = 0f; lixoIni = Profiler.GetMonoUsedSizeLong(); gcIni = GC.CollectionCount(0); }

    private static void Amostra()
    {
        float ms = Time.unscaledDeltaTime * 1000f;
        quadros++; somaMs += ms; maxMs = Mathf.Max(maxMs, ms);
    }

    private static void Relatar(string nome)
    {
        int outl = UnityEngine.Object.FindObjectsByType<Outline>(FindObjectsSortMode.None).Count(o => o.enabled);
        int dest = UnityEngine.Object.FindObjectsByType<DestaqueItem>(FindObjectsSortMode.None).Count(d => d.enabled);
        int mats = Resources.FindObjectsOfTypeAll<Material>().Length;
        log.AppendLine($"[{nome}] {quadros} quadros, média {somaMs / Math.Max(1, quadros):0.0} ms (pior {maxMs:0}), " +
                       $"desenhos {UnityStats.batches}, setpass {UnityStats.setPassCalls}, triângulos {UnityStats.triangles / 1000}k, " +
                       $"materiais {mats}, destaques ativos {dest}, contornos ligados {outl}, " +
                       $"memória {Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB, GC {GC.CollectionCount(0) - gcIni}x");
    }

    // o que está sendo desenhado: grupos de objetos visíveis, sombras e luzes
    private static void Detalhar()
    {
        var rs = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.isVisible && !(r is ParticleSystemRenderer)).ToList();
        string Grupo(Renderer r)
        {
            var t = r.transform;
            while (t.parent != null && t.parent.parent != null) t = t.parent;
            string n = t.parent == null ? t.name : t.parent.name + "/" + System.Text.RegularExpressions.Regex.Replace(t.name, @"[\s_]*(\(\d+\)|\(Clone\)|\d+)$", "");
            return n;
        }
        int Tri(Renderer r)
        {
            Mesh m = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
            if (m == null) return 0;
            int x = 0; for (int i = 0; i < m.subMeshCount; i++) x += (int)m.GetIndexCount(i) / 3; return x;
        }
        log.AppendLine($"  renderizadores visíveis: {rs.Count}; projetando sombra: {rs.Count(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)}; materiais por renderizador (soma): {rs.Sum(r => r.sharedMaterials.Length)}");
        foreach (var g in rs.GroupBy(Grupo).OrderByDescending(g => g.Sum(r => r.sharedMaterials.Length)).Take(14))
            log.AppendLine($"    {g.Sum(r => r.sharedMaterials.Length),5} desenhos, {g.Count(),4} objetos, {g.Sum(Tri) / 1000,5}k tri, sombra {g.Count(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off),4}  {g.Key}");
        var luzes = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.activeInHierarchy).ToList();
        log.AppendLine($"  luzes ligadas: {luzes.Count} (com sombra {luzes.Count(l => l.shadows != LightShadows.None)}): " + string.Join(", ", luzes.GroupBy(l => l.type + (l.shadows != LightShadows.None ? "+sombra" : "")).Select(g => $"{g.Count()} {g.Key}")));
        var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        log.AppendLine($"  pipeline {(urp != null ? urp.name : "-")}; distância da sombra {QualitySettings.shadowDistance}; qualidade '{QualitySettings.names[QualitySettings.GetQualityLevel()]}'");
        if (urp != null)
            foreach (var n in new[] { "shadowDistance", "supportsCameraDepthTexture", "supportsCameraOpaqueTexture", "msaaSampleCount", "mainLightShadowmapResolution", "additionalLightsShadowmapResolution", "shadowCascadeCount", "supportsHDR", "useSRPBatcher" })
            {
                var pr = urp.GetType().GetProperty(n, BindingFlags.Public | BindingFlags.Instance);
                if (pr != null) log.AppendLine($"    {n} = {pr.GetValue(urp)}");
            }
    }

    private static void Ir(FirstPersonController fpc, Vector3 p)
    {
        var ter = Terrain.activeTerrain;
        p.y = ter.SampleHeight(p) + ter.transform.position.y + 0.1f;
        CamTest.Teleportar(fpc, p);
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 150) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var dom = GameObject.Find("Dom");
        if (etapa > 0) Amostra();

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || dom == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 4f) break;
                log.AppendLine($"perftest ({DateTime.Now:HH:mm:ss}); destaques na cena {UnityEngine.Object.FindObjectsByType<DestaqueItem>(FindObjectsSortMode.None).Length}, contornos {UnityEngine.Object.FindObjectsByType<Outline>(FindObjectsSortMode.None).Length}");
                Ir(fpc, dom.transform.Find("Entrada").position + dom.transform.forward * -3f);
                etapa++; marca = t;
                break;

            case 1: if (t - marca < 2f) break; ComecarMedida(); etapa++; marca = t; break;
            case 2: if (t - marca < 4f) break; Relatar("perto das casas, normal"); Detalhar(); etapa++; marca = t; break;

            case 3:
                // andando entre a casa e longe dela: liga e desliga os contornos
                Ir(fpc, dom.transform.position + Vector3.right * (Mathf.FloorToInt((t - marca) * 2f) % 2 == 0 ? 6f : 16f));
                if (quadros == 0) ComecarMedida();
                if (t - marca < 4f) break;
                Relatar("indo e voltando da casa (contornos ligando/desligando)");
                // sem nenhum destaque
                foreach (var d in UnityEngine.Object.FindObjectsByType<DestaqueItem>(FindObjectsSortMode.None)) d.enabled = false;
                foreach (var o in UnityEngine.Object.FindObjectsByType<Outline>(FindObjectsSortMode.None)) o.enabled = false;
                Ir(fpc, dom.transform.Find("Entrada").position + dom.transform.forward * -3f);
                etapa++; marca = t;
                break;

            case 4: if (t - marca < 2f) break; ComecarMedida(); etapa++; marca = t; break;
            case 5: if (t - marca < 4f) break; Relatar("perto das casas, SEM contornos"); etapa++; marca = t; break;

            case 6:
                {
                    // LOD de malha desligado (força a malha cheia)
                    var p = typeof(QualitySettings).GetProperty("meshLodThreshold", BindingFlags.Public | BindingFlags.Static);
                    log.AppendLine(p != null ? $"  meshLodThreshold era {p.GetValue(null)}" : "  (sem meshLodThreshold neste Unity)");
                    if (p != null) p.SetValue(null, 0f);
                    ComecarMedida(); etapa++; marca = t;
                }
                break;
            case 7: if (t - marca < 4f) break; Relatar("perto das casas, sem contornos e LOD desligado"); Fim(); break;
        }
    }

    private static void Fim()
    {
        Directory.CreateDirectory("Temp/TheRailway");
        File.WriteAllText("Temp/TheRailway/perftest.txt", log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
