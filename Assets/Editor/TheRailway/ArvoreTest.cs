using System;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Teste em Play: o Cândido atrás de uma árvore na isométrica. Só a copa pode sumir; o tronco
/// (que tem colisor) fica à vista. Relatório: Temp/TheRailway/arvoretest.txt.
/// </summary>
[InitializeOnLoad]
public static class ArvoreTest
{
    private const string Key = "TheRailway.ArvoreTest";
    private const string Relatorio = "Temp/TheRailway/arvoretest.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca;
    private static Transform arvore;

    static ArvoreTest()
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
        etapa = 0; falhas = 0; marca = 0f; arvore = null;
        log.Clear();
        log.AppendLine($"arvoretest iniciado ({DateTime.Now:HH:mm:ss})");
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
        if (t - inicio > 90) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || ModoCamera.Instance == null || Camera.main == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca > 4f) { etapa++; marca = t; }
                break;

            case 1:
                {
                    // a isométrica só existe dentro das estruturas; aqui ela é ligada à mão para testar as árvores
                    ModoCamera.Instance.Definir(ModoCamera.Modo.Isometrico);
                    // árvore mais perto do Cândido, longe de casas
                    var p0 = fpc.transform.position;
                    arvore = UnityEngine.Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None)
                        .Where(c => c.name.StartsWith("tree0") && c.transform.childCount > 0 && c.GetComponentInParent<Estrutura>() == null)
                        .OrderBy(c => Vector3.Distance(c.transform.position, p0)).Select(c => c.transform).FirstOrDefault();
                    if (arvore == null)
                    {
                        if (t - marca < 20f) break; // espera o gerador espalhar as árvores
                        var sp = UnityEngine.Object.FindFirstObjectByType<ProceduralVegetationSpawner>();
                        var nomes = sp != null ? string.Join(", ", sp.GetComponentsInChildren<Transform>().Where(x => x.parent == sp.transform).Take(5).Select(x => x.name)) : "sem gerador";
                        log.AppendLine($"  nenhuma árvore achada (filhos do gerador: {(sp != null ? sp.transform.childCount : -1)}; ex.: {nomes}; colisores tree*: {UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Count(c => c.name.StartsWith("tree"))})");
                        Fim(); return;
                    }
                    // fica atrás da árvore em relação à câmera
                    Vector3 f = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
                    Vector3 pos = arvore.position + f * 1.2f;
                    pos.y = Terrain.activeTerrain.SampleHeight(pos) + Terrain.activeTerrain.transform.position.y + 0.1f;
                    CamTest.Teleportar(fpc, pos);
                    log.AppendLine($"  árvore {arvore.name} em {arvore.position:F0}");
                    etapa++; marca = t;
                }
                break;

            case 2:
                if (t - marca < 2f) break;
                {
                    var tronco = arvore.GetComponent<Renderer>();
                    var copa = arvore.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r != tronco);
                    Check(ModoCamera.Instance.Isometrico, "câmera isométrica");
                    Check(tronco != null && tronco.sharedMaterial != null && tronco.sharedMaterial.name.Contains("(transparente)"), $"tronco que tampa o Cândido fica transparente ({tronco?.sharedMaterial?.name})");
                    Check(copa != null && copa.sharedMaterial != null && copa.sharedMaterial.name.Contains("(transparente)"), "copa que tampa o Cândido fica transparente");
                    Check(tronco != null && tronco.enabled && tronco.shadowCastingMode != ShadowCastingMode.ShadowsOnly, "a árvore não some (continua desenhada)");
                    CamTest.Foto("arvore_atras");
                    // longe da árvore: a copa volta
                    Vector3 f = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
                    Vector3 pos = arvore.position - f * 6f;
                    pos.y = Terrain.activeTerrain.SampleHeight(pos) + Terrain.activeTerrain.transform.position.y + 0.1f;
                    CamTest.Teleportar(fpc, pos);
                    etapa++; marca = t;
                }
                break;

            case 3:
                if (t - marca < 2f) break;
                {
                    var tronco = arvore.GetComponent<Renderer>();
                    var copa = arvore.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r != tronco);
                    Check(copa != null && copa.sharedMaterial != null && !copa.sharedMaterial.name.Contains("(transparente)"), "na frente da árvore, ela volta ao normal");
                    CamTest.Foto("arvore_na_frente");
                    Fim();
                }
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
