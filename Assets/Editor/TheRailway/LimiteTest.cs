using System;
using System.IO;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play dos limites do mapa: andar contra a borda não deixa sair, e cair no vazio traz de volta.
/// Relatório: Temp/TheRailway/limitetest.txt.
/// </summary>
[InitializeOnLoad]
public static class LimiteTest
{
    private const string Key = "TheRailway.LimiteTest";
    private const string Relatorio = "Temp/TheRailway/limitetest.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca;

    static LimiteTest()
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
            ModoCamera.MoverTeste = null;
            inicio = -1;
        }
    }

    private static void Comecar()
    {
        if (inicio >= 0) return;
        inicio = EditorApplication.timeSinceStartup;
        etapa = 0; falhas = 0; marca = 0f;
        log.Clear();
        log.AppendLine($"limitetest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static Vector3 Chao(Vector3 p)
    {
        var ter = Terrain.activeTerrain;
        p.y = ter.SampleHeight(p) + ter.transform.position.y + 0.2f;
        return p;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 90) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var lim = LimitesDoMapa.Instance;

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || ModoCamera.Instance == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 3f) break;
                Check(lim != null, "limites do mapa instalados");
                if (lim == null) { Fim(); return; }
                log.AppendLine($"  área: {lim.Area.min:F0} a {lim.Area.max:F0}; paredes: {lim.transform.childCount}");
                Check(lim.transform.childCount == 4, "quatro paredes em volta");
                // perto da borda oeste, andando para fora (na isométrica o movimento é pela tela: gira o corpo para fora)
                var a = lim.Area;
                CamTest.Teleportar(fpc, Chao(new Vector3(a.min.x + 3f, 0f, a.center.z)));
                ModoCamera.MoverTeste = null;
                etapa++; marca = t;
                break;

            case 1:
                {
                    // empurra para fora durante 4 s com o próprio controlador
                    var cc = fpc.GetComponent<CharacterController>();
                    cc.Move(Vector3.left * 6f * 0.02f + Vector3.down * 0.05f);
                    if (t - marca < 4f) break;
                    float x = fpc.transform.position.x;
                    Check(x >= lim.Area.min.x - 0.6f, $"andando contra a borda não sai do mapa (x = {x:0.0}, borda {lim.Area.min.x:0.0})");
                    // cai no vazio
                    cc.enabled = false;
                    fpc.transform.position = new Vector3(lim.Area.center.x, lim.Area.min.y - 60f, lim.Area.center.z);
                    cc.enabled = true;
                    etapa++; marca = t;
                }
                break;

            case 2:
                if (t - marca < 1.5f) break;
                {
                    var p = fpc.transform.position;
                    var ter = Terrain.activeTerrain;
                    float chao = ter.SampleHeight(p) + ter.transform.position.y;
                    Check(lim.Resgates >= 1 && p.y > chao - 1f, $"caiu no vazio e voltou para o chão (resgates {lim.Resgates}, altura {p.y - chao:0.0} m do chão)");
                    Fim();
                }
                break;
        }
    }

    private static void Fim()
    {
        ModoCamera.MoverTeste = null;
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
