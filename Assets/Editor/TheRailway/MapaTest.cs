using System;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play do mapa (M): leva o Cândido para dentro de uma casa e para perto de um canteiro de flores,
/// abre o mapa e confere as anotações (casa riscada, flores vistas, trilho, legenda). Comando "mapatest".
/// Relatório: Temp/TheRailway/mapatest.txt (+ foto mapatest_1.png).
/// </summary>
[InitializeOnLoad]
public static class MapaTest
{
    private const string Key = "TheRailway.MapaTest";
    private const string Relatorio = "Temp/TheRailway/mapatest.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca;
    private static Estrutura casa;
    private static Camera camFoto;

    static MapaTest()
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
        etapa = 0; falhas = 0; marca = 0f; casa = null;
        log.Clear();
        log.AppendLine($"mapatest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Ir(FirstPersonController fpc, CameraIsometrica cam, Vector3 p)
    {
        var ter = Terrain.activeTerrain;
        p.y = ter.SampleHeight(p) + ter.transform.position.y + 0.1f;
        CamTest.Teleportar(fpc, p);
        cam.Recentrar();
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 120) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var cam = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();
        var mapa = MapaDoMundo.Instance;

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || cam == null || mapa == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 3f) break;
                // uma casa com piso de verdade: entra nela
                casa = UnityEngine.Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None)
                    .Where(e => e.GetComponentInParent<TrainInteraction>() == null)
                    .OrderBy(e => e.name).FirstOrDefault();
                Check(casa != null, $"casa para visitar: {casa?.name}");
                if (casa == null) { Fim(); break; }
                Ir(fpc, cam, casa.transform.position);
                etapa = 1; marca = t;
                break;

            case 1:
                if (t - marca < 2f) break;
                log.AppendLine($"  dentro de: {Estrutura.ComJogador?.name ?? "nenhuma"}");
                // a contagem sai só do que o Cândido viu: perto de um canteiro de flores
                var v = VirusVioleta.Instance;
                if (v != null && v.Canteiros.Count > 0) Ir(fpc, cam, v.Canteiros[0] + new Vector3(30f, 0f, 0f));
                etapa = 2; marca = t;
                break;

            case 2:
                if (t - marca < 2f) break;
                mapa.Mostrar(true);
                etapa = 3; marca = t;
                break;

            case 3:
                if (t - marca < 1.2f) break;
                {
                    var tela = mapa.GetComponentsInChildren<Canvas>(true).First(c => c.name == "Mapa (tela)");
                    // câmera só da tela do mapa, em 1920x1080 (a foto normal é pequena e passa pelo efeito PSX)
                    if (camFoto == null)
                    {
                        var go = new GameObject("Foto do Mapa");
                        camFoto = go.AddComponent<Camera>();
                        camFoto.clearFlags = CameraClearFlags.SolidColor; camFoto.backgroundColor = Color.black;
                        camFoto.cullingMask = 1 << tela.gameObject.layer;
                        camFoto.targetTexture = new RenderTexture(1920, 1080, 24);
                        camFoto.enabled = false;
                        tela.renderMode = RenderMode.ScreenSpaceCamera; tela.worldCamera = camFoto; tela.planeDistance = 1f;
                    }
                    if (t - marca < 1.8f) break;
                    Canvas.ForceUpdateCanvases();
                    camFoto.Render();
                    RenderTexture.active = camFoto.targetTexture;
                    var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes("Temp/TheRailway/mapatest_1.png", tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex);
                    tela.renderMode = RenderMode.ScreenSpaceOverlay;
                    camFoto.targetTexture.Release();
                    UnityEngine.Object.Destroy(camFoto.gameObject);
                    camFoto = null;

                    var textos = tela.GetComponentsInChildren<TMPro.TMP_Text>(true);
                    string Tx(string nome) => string.Join(" | ", textos.Where(x => x.name == nome && x.gameObject.activeInHierarchy).Select(x => x.text));
                    log.AppendLine($"  falta: {Tx("Falta")}");
                    log.AppendLine($"  legenda: {Tx("Item")}");
                    log.AppendLine($"  rodapé: {Tx("Rodape")}");
                    log.AppendLine($"  casas: {Tx("Casa")}");
                    Check(casa != null && GameFlags.Has(MapaDoMundo.FlagVisitou + casa.name), $"casa {casa?.name} anotada como visitada");
                    Check(textos.Any(x => x.name == "Casa" && x.text.Contains("<s>")), "nome da casa riscado no mapa");
                    Check(textos.Any(x => x.name == "Nome" && x.text == "flores!" && x.gameObject.activeInHierarchy), "canteiro de flores visto aparece no mapa");
                    Check(textos.Any(x => x.name == "km"), $"marcos de km no trilho ({textos.Count(x => x.name == "km")})");
                    Check(textos.Any(x => x.name == "Falta" && x.text.Contains("km")), "quanto falta de trilho");
                    Check(textos.Any(x => x.name == "Inicio"), "INÍCIO da linha");
                }
                mapa.Mostrar(false);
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
