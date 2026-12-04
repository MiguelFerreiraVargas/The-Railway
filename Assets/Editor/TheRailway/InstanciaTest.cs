using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste A/B do GPU Instancing da vegetação (comando "instanciatest"): na CenaPrincipal, com o tempo parado,
/// mede batches/draw calls e fotografa a câmera do jogo com o instancing ligado e desligado (MeshRenderers
/// normais), compara as fotos pixel a pixel e confere que desligar devolve todos os renderers.
/// Relatório: Temp/TheRailway/instanciatest.txt.
/// </summary>
[InitializeOnLoad]
public static class InstanciaTest
{
    private const string Key = "TheRailway.InstanciaTest";
    private const string Relatorio = "Temp/TheRailway/instanciatest.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas, quadros;
    private static float marca;
    private static double somaA, somaB, somaDrawA, somaDrawB;
    private static MeshRenderer[] lods = new MeshRenderer[0];
    private static System.Collections.Generic.List<int> antes = new System.Collections.Generic.List<int>();

    static InstanciaTest()
    {
        EditorApplication.playModeStateChanged += Mudou;
        if (SessionState.GetBool(Key, false) && EditorApplication.isPlaying) Comecar();
    }

    public static void Start()
    {
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty) { File.WriteAllText(Relatorio, "PARADO: há cena com mudanças não salvas."); return; }
        SessionState.SetBool(Key, true);
        SessionState.SetBool(Key + ".bg", PlayerSettings.runInBackground);
        PlayerSettings.runInBackground = true;
        SaveGameLoader.selectedSlot = -1;
        GameFlags.Clear();
        EditorSceneManager.OpenScene(IsometricoBuilder.ScenePath, OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    private static void Mudou(PlayModeStateChange c)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (c == PlayModeStateChange.EnteredPlayMode) Comecar();
        if (c == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key, false);
            PlayerSettings.runInBackground = SessionState.GetBool(Key + ".bg", false);
            EditorApplication.update -= Tick;
            inicio = -1;
        }
    }

    private static void Comecar()
    {
        if (inicio >= 0) return;
        inicio = EditorApplication.timeSinceStartup;
        etapa = 0; falhas = 0; marca = 0f;
        log.Clear();
        log.AppendLine($"instanciatest ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 120) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        if (LoadingScreen.IsLoading) return;
        var inst = UnityEngine.Object.FindFirstObjectByType<InstanciaDeVegetacao>();
        var sp = UnityEngine.Object.FindFirstObjectByType<ProceduralVegetationSpawner>();

        switch (etapa)
        {
            case 0:
                if (marca == 0f) { marca = t; return; }
                if (t - marca < 6f) return;
                Check(inst != null, "InstanciaDeVegetacao no gerador de vegetação");
                if (inst == null || sp == null) { Fim(); return; }
                int filhos = sp.transform.childCount;
                int desligados = sp.GetComponentsInChildren<MeshRenderer>(true).Count(r => !r.enabled);
                log.AppendLine($"  vegetação: {filhos} objetos, {inst.Instancias} por instancing em {inst.Celulas} células, {desligados} MeshRenderers desligados");
                Check(inst.Instancias > 100 && inst.Instancias == desligados, "a grama é desenhada por instancing (renderers próprios desligados)");
                Time.timeScale = 0f; // vento parado para a foto
                sp.enabled = false;  // nada nasce entre a foto A e a B
                etapa = 1; quadros = -5; somaA = somaDrawA = 0;
                return;

            case 1: // com instancing
                if (quadros++ < 0) return;
                somaA += UnityStats.batches; somaDrawA += UnityStats.drawCalls;
                if (quadros < 30) return;
                CamTest.Foto("instancia_A_ligado");
                log.AppendLine($"  células desenhadas no quadro: {inst.Desenhadas} de {inst.Celulas}");
                antes = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled).Select(r => r.GetInstanceID()).ToList();
                inst.ligado = false;
                etapa = 2; quadros = -5; somaB = somaDrawB = 0;
                return;

            case 2: // sem instancing (MeshRenderers normais)
                if (quadros++ < 0) return;
                somaB += UnityStats.batches; somaDrawB += UnityStats.drawCalls;
                if (quadros < 30) return;
                CamTest.Foto("instancia_B_desligado");
                var novos = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && !antes.Contains(r.GetInstanceID())).ToList();
                log.AppendLine($"  renderers que só aparecem sem instancing: {novos.Count}; não-grama: " + string.Join(", ", novos.Where(r => !r.name.StartsWith("grass_bush")).Take(10).Select(r => $"{r.name} (pai {r.transform.parent?.name}, malha {r.GetComponent<MeshFilter>()?.sharedMesh?.name}, {string.Join("/", r.sharedMaterials.Select(m => m?.shader.name))})")));
                int ligados = sp.GetComponentsInChildren<MeshRenderer>(true).Count(r => r.enabled);
                Check(ligados >= sp.transform.childCount - 5 && inst.Instancias == 0, $"desligar devolve os MeshRenderers ({ligados} ligados de {sp.transform.childCount})");
                log.AppendLine($"  batches: com instancing {somaA / 30:0}, sem {somaB / 30:0}  |  draw calls: com {somaDrawA / 30:0}, sem {somaDrawB / 30:0}");
                Check(somaA < somaB, "instancing reduz os batches");
                Comparar();
                inst.ligado = true;
                etapa = 3; marca = t;
                return;

            case 3:
                if (t - marca < 1f) return;
                Check(inst.Instancias > 100, $"religado: volta ao instancing ({inst.Instancias})");
                // Mesh LOD: triângulos com todos no nível mais detalhado x escolha automática
                lods = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => { var mf = r.GetComponent<MeshFilter>(); return mf != null && mf.sharedMesh != null && mf.sharedMesh.lodCount > 1; }).ToArray();
                log.AppendLine($"  renderers com Mesh LOD na cena: {lods.Length}");
                foreach (var r in lods) r.forceMeshLod = 0;
                etapa = 4; quadros = -5; somaA = 0;
                return;

            case 4:
                if (quadros++ < 0) return;
                somaA += UnityStats.triangles;
                if (quadros < 20) return;
                foreach (var r in lods) if (r != null) r.forceMeshLod = -1;
                etapa = 5; quadros = -5; somaB = 0;
                return;

            case 5:
                if (quadros++ < 0) return;
                somaB += UnityStats.triangles;
                if (quadros < 20) return;
                log.AppendLine($"  triângulos desenhados: LOD 0 forçado {somaA / 20 / 1000:0}k, LOD automático {somaB / 20 / 1000:0}k");
                Check(lods.Length == 0 || somaB <= somaA, "Mesh LOD não aumenta triângulos");
                sp.enabled = true;
                Time.timeScale = 1f;
                Fim();
                return;
        }
    }

    private static void Comparar()
    {
        var a = new Texture2D(2, 2); a.LoadImage(File.ReadAllBytes("Temp/TheRailway/instancia_A_ligado.png"));
        var b = new Texture2D(2, 2); b.LoadImage(File.ReadAllBytes("Temp/TheRailway/instancia_B_desligado.png"));
        var pa = a.GetPixels32(); var pb = b.GetPixels32();
        double soma = 0; int diferentes = 0;
        for (int i = 0; i < pa.Length; i++)
        {
            int d = Math.Abs(pa[i].r - pb[i].r) + Math.Abs(pa[i].g - pb[i].g) + Math.Abs(pa[i].b - pb[i].b);
            soma += d; if (d > 24) diferentes++;
        }
        double media = soma / pa.Length / 3.0;
        log.AppendLine($"  fotos A x B: diferença média {media:0.00} (0-255), pixels bem diferentes {diferentes * 100.0 / pa.Length:0.00}%");
        Check(media < 2.0 && diferentes * 100.0 / pa.Length < 1.0, "mesma imagem com e sem instancing");
        UnityEngine.Object.DestroyImmediate(a); UnityEngine.Object.DestroyImmediate(b);
    }

    private static void Fim()
    {
        Time.timeScale = 1f;
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
