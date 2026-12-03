using System;
using System.IO;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play da câmera (isométrica sempre; mais perto dentro da casa) e do gesto
/// de sacar a arma na isométrica. Tira fotos da câmera. Relatório: Temp/TheRailway/camtest.txt.
/// </summary>
[InitializeOnLoad]
public static class CamTest
{
    private const string Key = "TheRailway.CamTest";
    private const string Pasta = "Temp/TheRailway";
    private const string Relatorio = Pasta + "/camtest.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca, distFora;

    static CamTest()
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
        etapa = 0; falhas = 0; marca = 0f;
        log.Clear();
        CameraIsometrica.SemOlharAdiante = true;
        log.AppendLine($"camtest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Avanca(float t) { etapa++; marca = t; }

    internal static void Teleportar(FirstPersonController p, Vector3 pos)
    {
        var cc = p.GetComponent<CharacterController>();
        cc.enabled = false;
        p.transform.position = pos;
        cc.enabled = true;
        Physics.SyncTransforms();
    }

    internal static void Foto(string nome, Camera cam = null)
    {
        cam = cam != null ? cam : Camera.main;
        if (cam == null) return;
        var rt = new RenderTexture(960, 540, 24);
        var antes = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = antes;
        RenderTexture.active = rt;
        var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes($"{Pasta}/{nome}.png", tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        log.AppendLine($"  foto: {nome}.png");
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 120) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }

        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var modo = ModoCamera.Instance;
        var armas = ArmasDoJogador.Instance;
        var corpo = UnityEngine.Object.FindFirstObjectByType<CorpoAnimado>();
        var dom = GameObject.Find("Dom");
        var inv = PlayerInventory.Instance;

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || modo == null || armas == null || corpo == null || dom == null || inv == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca > 3f) Avanca(t);
                break;

            case 1: // fora, longe da casa
                {
                    var en = dom.transform.Find("Entrada");
                    var de = dom.transform.Find("Dentro");
                    Vector3 fora = en.position + (en.position - de.position).normalized * 7f;
                    fora.y = Terrain.activeTerrain.SampleHeight(fora) + Terrain.activeTerrain.transform.position.y + 0.1f;
                    Teleportar(fpc, fora);
                    Avanca(t);
                }
                break;

            case 2:
                if (t - marca < 2f) break;
                log.AppendLine($"  diag: frames {Time.frameCount}, time {Time.time:0.0}");
                Check(!Estrutura.AlgumaComJogador && modo.Isometrico, "fora da casa: isométrica");
                distFora = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>().distancia;
                inv.AddItem("faca", 1);
                armas.Equipar("faca");
                Avanca(t);
                break;

            case 3: // começo do gesto: ainda sem a arma na mão
                if (t - marca < 0.05f) break;
                Check(corpo.Segurando, "corpo sabe que tem arma na mão");
                Avanca(t);
                break;

            case 4:
                if (t - marca < 1.2f) break;
                var naCorpo = GameObject.Find("Arma no Corpo (faca)");
                Check(naCorpo != null && naCorpo.activeInHierarchy, "faca aparece na mão do corpo depois de sacar");
                if (naCorpo != null && corpo.MaoDireita != null)
                    log.AppendLine($"  faca a {Vector3.Distance(naCorpo.GetComponentInChildren<Renderer>().bounds.center, corpo.MaoDireita.position):0.00} m da mão");
                Foto("camtest_1_fora_faca");
                Teleportar(fpc, dom.transform.Find("Dentro").position + Vector3.up * 0.1f);
                Avanca(t);
                break;

            case 5:
                if (t - marca < 2f) break;
                Check(Estrutura.AlgumaComJogador, "teleportado para dentro da casa");
                Check(modo.Atual == ModoCamera.Modo.Isometrico, "dentro da casa: isométrica");
                {
                    var ci = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();
                    Check(ci.Interior && ci.distancia < distFora, $"dentro da casa: câmera chega mais perto ({distFora:0.0} -> {ci.distancia:0.0})");
                }
                Foto("camtest_2_dentro");
                var en2 = dom.transform.Find("Entrada");
                var de2 = dom.transform.Find("Dentro");
                Vector3 fora2 = en2.position + (en2.position - de2.position).normalized * 7f;
                fora2.y = Terrain.activeTerrain.SampleHeight(fora2) + Terrain.activeTerrain.transform.position.y + 0.1f;
                Teleportar(fpc, fora2);
                Avanca(t);
                break;

            case 6:
                if (t - marca < 2f) break;
                {
                    var ci = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();
                    Check(modo.Isometrico && !ci.Interior && Mathf.Approximately(ci.distancia, distFora), "saiu da casa: continua isométrica e volta a distância de fora");
                }
                Fim();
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
