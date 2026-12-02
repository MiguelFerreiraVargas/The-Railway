using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play: árvores do mato (com e sem colisor) entre a câmera isométrica e o Cândido ficam
/// transparentes, copa e tronco. Põe o Cândido logo atrás de várias árvores e confere.
/// Comando "copatest". Relatório: Temp/TheRailway/copatest.txt (+ fotos copatest_*.png).
/// </summary>
[InitializeOnLoad]
public static class CopaTest
{
    private const string Key = "TheRailway.CopaTest";
    private const string Relatorio = "Temp/TheRailway/copatest.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas, idx;
    private static float marca;
    private static List<Transform> arvores = new List<Transform>();

    static CopaTest()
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
        etapa = 0; falhas = 0; marca = 0f; idx = 0;
        log.Clear();
        log.AppendLine($"copatest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static string Caminho(Transform t)
    {
        var partes = new List<string>();
        for (var x = t; x != null && partes.Count < 4; x = x.parent) partes.Insert(0, System.Text.RegularExpressions.Regex.Replace(x.name, @"[ _(]*\d+\)?$", ""));
        return string.Join("/", partes);
    }

    private static Bounds Caixa(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 150) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var cam = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || cam == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 10f) break;
                {
                    var matos = UnityEngine.Object.FindObjectsByType<ProceduralVegetationSpawner>(FindObjectsSortMode.None);
                    log.AppendLine($"  spawners: {string.Join(", ", matos.Select(m => $"{m.name} ({m.transform.childCount})"))}");
                    var filhos = matos.SelectMany(m => m.transform.Cast<Transform>()).Where(a => a.GetComponentInChildren<Renderer>() != null).ToList();
                    foreach (var grupo in filhos.GroupBy(a => a.name).OrderByDescending(g => g.Count()).Take(12))
                        log.AppendLine($"    {grupo.Key}: {grupo.Count()}x, altura {Caixa(grupo.First()).size.y:0.0} m, colisor {grupo.First().GetComponentInChildren<Collider>() != null}, renderers {grupo.First().GetComponentsInChildren<Renderer>().Length}, ativos {grupo.Count(x => x.gameObject.activeInHierarchy)}");
                    // árvores de verdade: qualquer coisa alta com folhas ("leaf"/"folha"/"tree"/"arvore") na cena
                    var altas = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                        .Where(r => r.bounds.size.y > 3f && r.GetComponentInParent<Estrutura>() == null && r.GetComponentInParent<TrainInteraction>() == null)
                        .ToList();
                    foreach (var g in altas.GroupBy(r => Caminho(r.transform)).OrderByDescending(g => g.Count()).Take(12))
                        log.AppendLine($"    alto: {g.Key}: {g.Count()}x, mat {g.First().sharedMaterial?.name} ({g.First().sharedMaterial?.shader.name}), colisor perto {(g.First().GetComponentInParent<Collider>() != null || g.First().transform.parent?.GetComponentInChildren<Collider>() != null)}");
                    var tree = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(x => x.name.StartsWith("tree0") && x.parent != null && !x.parent.name.StartsWith("tree0") && x.GetComponentInParent<EventoFerrovia>() == null).ToList();
                    foreach (var g in tree.GroupBy(x => Caminho(x.parent)).Take(6)) log.AppendLine($"    tree0*: pai {g.Key}: {g.Count()}x, altura {Caixa(g.First()).size.y:0.0}, colisor {g.First().GetComponentInChildren<Collider>() != null}");
                    var todas = tree.Concat(altas.Select(r => r.transform.parent != null ? r.transform.parent : r.transform)).Where(x => x.GetComponentInParent<EventoFerrovia>() == null && x.GetComponentInParent<Estrutura>() == null && !x.name.StartsWith("Base") && !x.name.StartsWith("Vagao")).Distinct().ToList();
                    var semCol = todas.Where(a => a.GetComponentInChildren<Collider>() == null).ToList();
                    var comCol = todas.Where(a => a.GetComponentInChildren<Collider>() != null).ToList();
                    log.AppendLine($"  árvores altas carregadas: {todas.Count} ({semCol.Count} sem colisor, {comCol.Count} com)");
                    var rnd = new System.Random(5);
                    arvores = semCol.OrderBy(_ => rnd.Next()).Take(3).Concat(comCol.OrderBy(_ => rnd.Next()).Take(3)).ToList();
                }
                etapa = 1; marca = t;
                break;

            case 1:
                if (idx >= arvores.Count) { Fim(); break; }
                {
                    // o Cândido 2,5 m atrás da árvore, olhando da câmera
                    var a = arvores[idx];
                    var b = Caixa(a);
                    Vector3 f = Vector3.ProjectOnPlane(cam.Rotacao * Vector3.forward, Vector3.up).normalized;
                    Vector3 p = new Vector3(a.position.x, 0f, a.position.z) + f * 2.5f;
                    var ter = Terrain.activeTerrain;
                    p.y = ter.SampleHeight(p) + ter.transform.position.y + 0.1f;
                    CamTest.Teleportar(fpc, p);
                    cam.Recentrar();
                }
                etapa = 2; marca = t;
                break;

            case 2:
                if (t - marca < 1.2f) break;
                {
                    var a = arvores[idx];
                    var rs = a.GetComponentsInChildren<Renderer>();
                    // transparente de verdade: URP Lit com superfície transparente (shader próprio não conta)
                    int transp = rs.Count(r => r.sharedMaterials.All(m => m != null && m.shader.name.StartsWith("Universal Render Pipeline/Lit") && m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f && m.renderQueue >= 3000));
                    foreach (var r in rs) log.AppendLine($"     {r.name}: {string.Join(", ", r.sharedMaterials.Select(m => m == null ? "null" : $"{m.name} [{m.shader.name}]"))}");
                    bool col = a.GetComponentInChildren<Collider>() != null;
                    Check(transp == rs.Length, $"árvore {idx + 1} ({a.name}, {(col ? "com" : "sem")} colisor, {Caixa(a).size.y:0} m): {transp}/{rs.Length} partes transparentes");
                    CamTest.Foto($"copatest_{idx + 1}");
                }
                idx++;
                etapa = 1; marca = t;
                break;
        }
    }

    private static void Fim()
    {
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
