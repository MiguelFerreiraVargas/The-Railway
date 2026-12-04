using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Diagnóstico de desempenho em Play: "perfdiag:principal" ou "perfdiag:prologo".
/// 1) Inventário do que está carregado (renderers, malhas repetidas, materiais, shaders, luzes, sombras,
///    LODGroups, lotes estáticos, scripts ativos, densidade por área).
/// 2) Medição em vários pontos da cena (o jogador é levado até lá): batches, draw calls, SetPass,
///    triângulos, sombras e tempo de quadro (média de ~90 quadros).
/// Relatório: Temp/TheRailway/perf_[cena].txt. Não muda nada na cena.
/// </summary>
[InitializeOnLoad]
public static class PerfDiag
{
    private const string Key = "TheRailway.PerfDiag";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, idx, amostras;
    private static float marca;
    private static readonly List<(string nome, Vector3 p)> pontos = new List<(string, Vector3)>();
    private static double somaMs, somaBatches, somaDraw, somaSetPass, somaTris, somaSombras, somaVisiveis;
    private static float piorMs;
    private static readonly string[] marcadores =
    {
        "PlayerLoop", "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate", "FixedUpdate.PhysicsFixedUpdate",
        "PostLateUpdate.FinishFrameRendering", "Inl_UniversalRenderPipeline.RenderSingleCameraInternal", "UniversalRenderPipeline.RenderSingleCameraInternal",
        "CullScriptable", "Culling", "Inl_ScriptableRenderer.Execute", "RenderLoop.ScheduleDraw", "Terrain.Details.Render", "Terrain.Trees.Render",
        "TerrainRenderer.Render", "Terrain.Heightmap.RenderStep1", "Gfx.WaitForPresentOnGfxThread", "Gfx.WaitForGfxCommandsFromMainThread",
        "Update.DirectorUpdate", "PreUpdate.SendMouseEvents", "Physics.Processing", "Physics.Simulate", "PostLateUpdate.UpdateAllRenderers",
        "UGUI.Rendering.UpdateBatches", "Canvas.SendWillRenderCanvases",
    };
    private static readonly List<string> scripts = new List<string>();
    private static readonly Dictionary<string, double> somaMarc = new Dictionary<string, double>();
    private static double somaCpu, somaGpu; private static int nTiming;
    private static readonly FrameTiming[] timings = new FrameTiming[1];
    private static readonly List<string> tabela = new List<string>();

    static PerfDiag()
    {
        EditorApplication.playModeStateChanged += Mudou;
        if (SessionState.GetBool(Key, false) && EditorApplication.isPlaying) Comecar();
    }

    private static string Cena => SessionState.GetString(Key + ".cena", "principal");
    private static string Relatorio => $"Temp/TheRailway/perf_{Cena}{SessionState.GetString(Key + ".sufixo", "")}.txt";

    /// <summary>"principal", "prologo"; com "+sufixo" o relatório ganha o sufixo (ex.: principal+depois).</summary>
    public static void Start(string arg)
    {
        var partes = arg.Split('+');
        SessionState.SetString(Key + ".cena", partes[0]);
        SessionState.SetString(Key + ".sufixo", partes.Length > 1 ? "_" + partes[1] : "");
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty) { File.WriteAllText(Relatorio, "PARADO: há cena com mudanças não salvas."); return; }
        SessionState.SetBool(Key, true);
        SessionState.SetBool(Key + ".bg", PlayerSettings.runInBackground);
        PlayerSettings.runInBackground = true;
        SaveGameLoader.selectedSlot = -1;
        GameFlags.Clear();
        EditorSceneManager.OpenScene(partes[0] == "prologo" ? PrologoBuilder.ScenePath : IsometricoBuilder.ScenePath, OpenSceneMode.Single);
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
        etapa = 0; idx = 0; marca = 0f;
        pontos.Clear(); tabela.Clear(); scripts.Clear();
        log.Clear();
        log.AppendLine($"perfdiag {Cena} ({DateTime.Now:HH:mm:ss}), Unity {Application.unityVersion}, {SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}");
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 240) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var jogador = GameObject.FindGameObjectWithTag("Player");
        if (LoadingScreen.IsLoading || jogador == null) return;

        switch (etapa)
        {
            case 0:
                if (marca == 0f) { marca = t; return; }
                if (t - marca < 4f) return; // deixa os instaladores de Play terminarem
                Inventario();
                MontarPontos(jogador.transform);
                etapa = 1; marca = t;
                return;

            case 1: // leva o jogador até o ponto
            {
                if (idx >= pontos.Count) { etapa = 3; return; }
                var cc = jogador.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                jogador.transform.position = pontos[idx].p;
                if (cc != null) cc.enabled = true;
                ModoCamera.Travado = true;
                foreach (var rc in UnityEngine.Object.FindObjectsByType<RailPieceCulling>(FindObjectsInactive.Include, FindObjectsSortMode.None)) rc.enabled = !pontos[idx].nome.Contains("sem RailPieceCulling");
                etapa = 2; marca = t; amostras = -1;
                somaMs = somaBatches = somaDraw = somaSetPass = somaTris = somaSombras = somaVisiveis = 0; piorMs = 0f;
                somaMarc.Clear(); somaCpu = somaGpu = 0; nTiming = 0;
                if (scripts.Count == 0)
                {
                    // marcadores de cada script ("Classe.Update() [Invoke]") que existem neste Play
                    var hs = new List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
                    Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(hs);
                    foreach (var h in hs)
                    {
                        var d = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h);
                        if (d.Name.EndsWith("[Invoke]") || d.Name.EndsWith("[Coroutine]")) scripts.Add(d.Name);
                    }
                }
                foreach (var m in marcadores.Concat(scripts)) { var r = UnityEngine.Profiling.Recorder.Get(m); if (r.isValid) r.enabled = true; }
                return;
            }

            case 2: // espera a câmera assentar e mede
            {
                if (t - marca < 2f) return;
                if (amostras < 0) { amostras = 0; UnityEditorInternal.ProfilerDriver.ClearAllFrames(); UnityEditorInternal.ProfilerDriver.profileEditor = false; UnityEditorInternal.ProfilerDriver.enabled = true; return; }
                float ms = Time.unscaledDeltaTime * 1000f;
                somaMs += ms; piorMs = Mathf.Max(piorMs, ms);
                somaBatches += UnityStats.batches; somaDraw += UnityStats.drawCalls; somaSetPass += UnityStats.setPassCalls;
                somaTris += UnityStats.triangles; somaSombras += UnityStats.shadowCasters;
                foreach (var m in marcadores.Concat(scripts))
                {
                    var r = UnityEngine.Profiling.Recorder.Get(m);
                    if (!r.isValid) continue;
                    somaMarc.TryGetValue(m, out var v); somaMarc[m] = v + r.elapsedNanoseconds / 1e6;
                }
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].gpuFrameTime > 0) { somaCpu += timings[0].cpuMainThreadFrameTime; somaGpu += timings[0].gpuFrameTime; nTiming++; }
                if (amostras % 15 == 0) somaVisiveis += UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Count(r => r.isVisible) * 15;
                amostras++;
                if (amostras < 90) return;
                int n = amostras;
                tabela.Add($"  {pontos[idx].nome,-28} {somaMs / n,6:0.0} ms (pior {piorMs,5:0.0})  batches {somaBatches / n,6:0}  draw {somaDraw / n,6:0}  setpass {somaSetPass / n,5:0}  tris {somaTris / n / 1000,7:0}k  sombras {somaSombras / n,5:0}  visíveis {somaVisiveis / n,5:0}");
                tabela.Add("      " + (nTiming > 0 ? $"CPU principal {somaCpu / nTiming:0.0} ms, GPU {somaGpu / nTiming:0.0} ms | " : "sem FrameTiming | ")
                    + string.Join(", ", somaMarc.Where(kv => !scripts.Contains(kv.Key) && kv.Value / n > 0.05).OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value / n:0.00}")));
                tabela.Add("      scripts (ms/quadro): " + PorScript());
                var vis = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.isVisible && r.enabled).ToList();
                tabela.Add("      visíveis por grupo: " + string.Join(", ", vis.GroupBy(r => r.transform.root.name).OrderByDescending(g => g.Count()).Take(8).Select(g => $"{g.Key} {g.Count()}")));
                CamTest.Foto($"perf_{Cena}_{idx}");
                idx++; etapa = 1;
                return;
            }

            case 3:
                log.AppendLine();
                log.AppendLine("== medição por ponto (média de 90 quadros, editor) ==");
                foreach (var l in tabela) log.AppendLine(l);
                ModoCamera.Travado = false;
                Fim();
                return;
        }
    }

    // soma o tempo de cada "Classe.Metodo() [Invoke]" nos quadros gravados pelo Profiler
    private static string PorScript()
    {
        UnityEditorInternal.ProfilerDriver.enabled = false;
        int a = UnityEditorInternal.ProfilerDriver.firstFrameIndex, b = UnityEditorInternal.ProfilerDriver.lastFrameIndex;
        if (a < 0 || b < a) return "(sem quadros)";
        var soma = new Dictionary<string, double>();
        int quadros = 0;
        for (int f = a; f <= b; f++)
        {
            using (var v = UnityEditorInternal.ProfilerDriver.GetRawFrameDataView(f, 0))
            {
                if (v == null || !v.valid) continue;
                quadros++;
                for (int i = 0; i < v.sampleCount; i++)
                {
                    string nome = v.GetSampleName(i);
                    if (nome.Contains("RailPieceCulling.Update"))
                    {
                        int nd = v.GetSampleChildrenCountRecursive(i);
                        for (int j = i + 1; j <= i + nd; j++)
                        {
                            string sub = "  > " + v.GetSampleName(j);
                            soma.TryGetValue(sub, out var y); soma[sub] = y + v.GetSampleTimeMs(j);
                        }
                    }
                    if (!nome.EndsWith("[Invoke]") && !nome.EndsWith("[Coroutine]")) continue;
                    soma.TryGetValue(nome, out var x); soma[nome] = x + v.GetSampleTimeMs(i);
                }
            }
        }
        UnityEditorInternal.ProfilerDriver.ClearAllFrames();
        if (quadros == 0) return "(sem quadros)";
        return $"[{quadros} quadros] " + string.Join(", ", soma.OrderByDescending(kv => kv.Value).Take(22).Select(kv => $"{kv.Key.Replace(" [Invoke]", "")} {kv.Value / quadros:0.00}"));
    }

    private static void MontarPontos(Transform jogador)
    {
        pontos.Add(("início", jogador.position));
        pontos.Add(("início sem RailPieceCulling", jogador.position));
        foreach (var e in UnityEngine.Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None).OrderBy(e => e.name).Take(5))
        {
            var b = e.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
            var fora = b.center + new Vector3(b.extents.x + 3f, 0f, 0f);
            float y = Physics.Raycast(new Vector3(fora.x, b.max.y + 20f, fora.z), Vector3.down, out var h, 200f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : jogador.position.y;
            pontos.Add(("perto de " + e.name, new Vector3(fora.x, y + 0.1f, fora.z)));
        }
        var acamp = UnityEngine.Object.FindFirstObjectByType<AcampamentoDaBase>();
        if (acamp != null)
        {
            var p = acamp.transform.position;
            float y = Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var h, 100f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : p.y;
            pontos.Add(("acampamento", new Vector3(p.x, y + 0.1f, p.z)));
        }
    }

    private static void Inventario()
    {
        var rs = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToList();
        var mrs = rs.OfType<MeshRenderer>().ToList();
        var smrs = rs.OfType<SkinnedMeshRenderer>().ToList();
        var ps = rs.OfType<ParticleSystemRenderer>().ToList();
        log.AppendLine("== inventário ==");
        log.AppendLine($"  renderers ativos {rs.Count}: MeshRenderer {mrs.Count}, Skinned {smrs.Count}, partículas {ps.Count}, outros {rs.Count - mrs.Count - smrs.Count - ps.Count}");
        log.AppendLine($"  em lote estático {mrs.Count(r => r.isPartOfStaticBatch)}, projetam sombra {rs.Count(r => r.shadowCastingMode != ShadowCastingMode.Off)}, LODGroups {UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Length}, terrenos {Terrain.activeTerrains.Length}");
        int estaticos = mrs.Count(r => (GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.BatchingStatic) != 0);
        int oclusores = mrs.Count(r => (GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.OccluderStatic) != 0);
        log.AppendLine($"  marcados Batching Static {estaticos}, Occluder Static {oclusores}");

        // malhas
        var porMalha = mrs.Select(r => (r, mf: r.GetComponent<MeshFilter>())).Where(x => x.mf != null && x.mf.sharedMesh != null)
            .GroupBy(x => x.mf.sharedMesh).Select(g => (mesh: g.Key, n: g.Count(), tris: TrisDe(g.Key))).ToList();
        long trisTotal = porMalha.Sum(m => (long)m.n * m.tris);
        log.AppendLine($"  malhas únicas {porMalha.Count}, triângulos na cena {trisTotal / 1000}k");
        log.AppendLine("  malhas mais repetidas (instâncias x triângulos):");
        foreach (var m in porMalha.OrderByDescending(m => m.n).Take(15))
            log.AppendLine($"    {m.n,5} x {m.tris,6}  {m.mesh.name}");
        log.AppendLine("  malhas que mais pesam (instâncias * triângulos):");
        foreach (var m in porMalha.OrderByDescending(m => (long)m.n * m.tris).Take(12))
            log.AppendLine($"    {(long)m.n * m.tris / 1000,6}k  ({m.n} x {m.tris})  {m.mesh.name}");

        log.AppendLine("  renderers por objeto raiz (filhos diretos da cena):");
        foreach (var g in mrs.GroupBy(r => r.transform.root).OrderByDescending(g => g.Count()).Take(12))
        {
            var tris = g.Sum(r => { var mf = r.GetComponent<MeshFilter>(); return mf != null && mf.sharedMesh != null ? (long)TrisDe(mf.sharedMesh) : 0; });
            var nomes = g.Select(r => r.GetComponent<MeshFilter>()?.sharedMesh?.name ?? "?").GroupBy(x => x).OrderByDescending(x => x.Count()).Take(4).Select(x => $"{x.Key}x{x.Count()}");
            log.AppendLine($"    {g.Count(),5} renderers, {tris / 1000,5}k tris  {g.Key.name}  [{string.Join(", ", nomes)}]");
        }
        var rails = UnityEngine.Object.FindObjectsByType<RailPieceCulling>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        log.AppendLine($"  RailPieceCulling: {rails.Length} no total, {rails.Count(r => r.isActiveAndEnabled)} ativos, renderers somados {rails.Sum(r => r.GetComponentsInChildren<Renderer>(true).Length)}, pais: {string.Join(", ", rails.GroupBy(r => r.transform.parent != null ? r.transform.parent.name : "-").Select(g => $"{g.Key} x{g.Count()}").Take(6))}");
        // materiais e shaders
        var mats = rs.SelectMany(r => r.sharedMaterials).Where(m => m != null).ToList();
        var unicos = mats.Distinct().ToList();
        log.AppendLine($"  materiais únicos {unicos.Count} (com GPU instancing ligado: {unicos.Count(m => m.enableInstancing)})");
        log.AppendLine("  shaders (materiais usando / compatível SRP Batcher):");
        foreach (var g in unicos.GroupBy(m => m.shader).OrderByDescending(g => g.Count()))
            log.AppendLine($"    {g.Count(),4}  {g.Key.name}  {Compat(g.Key)}");
        var porMat = mrs.SelectMany(r => r.sharedMaterials).Where(m => m != null).GroupBy(m => m).OrderByDescending(g => g.Count()).Take(10);
        log.AppendLine("  materiais mais usados:");
        foreach (var g in porMat) log.AppendLine($"    {g.Count(),5}  {g.Key.name} ({g.Key.shader.name})");

        // luzes
        var luzes = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.activeInHierarchy).ToList();
        log.AppendLine($"  luzes {luzes.Count}: " + string.Join(", ", luzes.GroupBy(l => (l.type, l.lightmapBakeType, l.shadows != LightShadows.None)).Select(g => $"{g.Count()} {g.Key.type}/{g.Key.lightmapBakeType}{(g.Key.Item3 ? "/sombra" : "")}")));

        // área e densidade
        var tudo = mrs.Select(r => r.bounds.center).ToList();
        if (tudo.Count > 0)
        {
            var b = new Bounds(tudo[0], Vector3.zero); foreach (var c in tudo) b.Encapsulate(c);
            log.AppendLine($"  área dos renderers: {b.size.x:0} x {b.size.z:0} m");
            var celulas = tudo.GroupBy(c => (Mathf.FloorToInt(c.x / 50f), Mathf.FloorToInt(c.z / 50f))).Select(g => g.Count()).OrderByDescending(n => n).ToList();
            log.AppendLine($"  células de 50 m com coisa: {celulas.Count}; renderers por célula: máx {celulas[0]}, mediana {celulas[celulas.Count / 2]}");
        }

        // scripts
        var mbs = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m.isActiveAndEnabled).ToList();
        log.AppendLine($"  scripts ativos {mbs.Count}; os mais numerosos:");
        foreach (var g in mbs.GroupBy(m => m.GetType()).OrderByDescending(g => g.Count()).Take(15))
        {
            bool temUpdate = g.Key.GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) != null
                || g.Key.GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) != null;
            log.AppendLine($"    {g.Count(),5}  {g.Key.Name}{(temUpdate ? "  (Update)" : "")}");
        }
        foreach (var te in Terrain.activeTerrains)
        {
            var d = te.terrainData;
            log.AppendLine($"  terreno {te.name}: {d.size.x:0}x{d.size.z:0} m, heightmap {d.heightmapResolution}, pixelError {te.heightmapPixelError}, basemap {te.basemapDistance}, drawInstanced {te.drawInstanced}");
            log.AppendLine($"    árvores {d.treeInstanceCount} ({d.treePrototypes.Length} tipos: {string.Join(", ", d.treePrototypes.Select(tp => tp.prefab != null ? tp.prefab.name + (tp.prefab.GetComponent<LODGroup>() != null ? "[LOD]" : "") : "?"))}), distância {te.treeDistance}, billboard {te.treeBillboardDistance}, malha cheia máx {te.treeMaximumFullLODCount}");
            log.AppendLine($"    detalhes {d.detailPrototypes.Length} tipos, resolução {d.detailResolution} ({d.detailResolutionPerPatch}/patch), distância {te.detailObjectDistance}, densidade {te.detailObjectDensity}, sombras árvores {te.shadowCastingMode}");
            int tot = 0; for (int i = 0; i < d.detailPrototypes.Length; i++) tot += d.GetSupportedLayers(0, 0, d.detailWidth, d.detailHeight).Length > 0 ? 0 : 0;
            foreach (var dp in d.detailPrototypes) log.AppendLine($"      detalhe {(dp.usePrototypeMesh ? dp.prototype?.name : dp.prototypeTexture?.name)} modo {dp.renderMode} instanced {dp.useInstancing} tamanho {dp.minWidth:0.0}-{dp.maxWidth:0.0}");
        }
        var cam = Camera.main;
        if (cam != null) log.AppendLine($"  câmera: {(cam.orthographic ? $"ortográfica tamanho {cam.orthographicSize:0.0}" : $"perspectiva fov {cam.fieldOfView:0}")}, perto {cam.nearClipPlane}, longe {cam.farClipPlane}, occlusion culling {cam.useOcclusionCulling}");
        log.AppendLine($"  qualidade {QualitySettings.names[QualitySettings.GetQualityLevel()]}, pipeline {GraphicsSettings.currentRenderPipeline?.name}, vSync {QualitySettings.vSyncCount}, alvo fps {Application.targetFrameRate}");
    }

    private static int TrisDe(Mesh m)
    {
        try { long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i); return (int)(n / 3); }
        catch { return 0; }
    }

    private static string Compat(Shader s)
    {
        try
        {
            var mi = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityCode", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (mi == null) return "";
            var r = mi.Invoke(null, new object[] { s, 0 });
            return r.ToString() == "0" ? "sim" : "não (" + r + ")";
        }
        catch { return "?"; }
    }

    private static void Fim()
    {
        File.WriteAllText(Relatorio, log.ToString() + "\nFIM\n");
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
