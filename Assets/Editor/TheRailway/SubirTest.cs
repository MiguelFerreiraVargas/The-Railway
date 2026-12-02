using System;
using System.IO;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play do Prologo: cair atrás da plataforma e subir andando contra a beirada (sem pulo),
/// e entrar no banheiro pela porta. Comando "subirtest". Relatório: Temp/TheRailway/subirtest.txt.
/// </summary>
[InitializeOnLoad]
public static class SubirTest
{
    private const string Key = "TheRailway.SubirTest";
    private const string Relatorio = "Temp/TheRailway/subirtest.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca;

    static SubirTest()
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
        EditorSceneManager.OpenScene(PrologoBuilder.ScenePath, OpenSceneMode.Single);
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
            EditorSceneManager.OpenScene("Assets/Scenes/CenaPrincipal.unity", OpenSceneMode.Single);
        }
    }

    private static void Comecar()
    {
        if (inicio >= 0) return;
        inicio = EditorApplication.timeSinceStartup;
        etapa = 0; falhas = 0; marca = 0f;
        log.Clear();
        log.AppendLine($"subirtest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Andar(FirstPersonController p, Vector3 pos, Vector3 olhar)
    {
        CamTest.Teleportar(p, pos);
        p.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(olhar, Vector3.up).normalized);
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 90) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }

        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var inp = fpc != null ? fpc.GetComponent<StarterAssetsInputs>() : null;
        var sub = fpc != null ? fpc.GetComponent<SubirBeirada>() : null;

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || inp == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 2f) break;
                Check(sub != null, "jogador tem SubirBeirada");
                // no chão, atrás da plataforma, de frente para ela
                Andar(fpc, new Vector3(-10f, 0.05f, -7.2f), Vector3.forward);
                etapa++; marca = t;
                break;

            case 1:
                if (t - marca < 0.5f) break;
                log.AppendLine($"  atrás da plataforma: y {fpc.transform.position.y:0.00}");
                inp.MoveInput(new Vector2(0f, 1f));
                etapa++; marca = t;
                break;

            case 2:
                inp.MoveInput(new Vector2(0f, 1f));
                if (fpc.transform.position.y < 0.8f && t - marca < 8f) break;
                inp.MoveInput(Vector2.zero);
                Check(fpc.transform.position.y > 0.8f, $"subiu na plataforma andando contra a beirada (y {fpc.transform.position.y:0.00}, {t - marca:0.0}s)");
                etapa++; marca = t;
                break;

            case 3:
                if (t - marca < 1f) break;
                CamTest.Foto("subirtest_1_plataforma");
                // na frente da porta do banheiro, de frente para ela
                Andar(fpc, new Vector3(-26f, 0.05f, -8.0f), Vector3.back);
                etapa++; marca = t;
                break;

            case 4:
                if (t - marca < 0.5f) break;
                inp.MoveInput(new Vector2(0f, 1f));
                etapa++; marca = t;
                break;

            case 5:
                inp.MoveInput(new Vector2(0f, 1f));
                if (fpc.transform.position.z > -10.7f && t - marca < 10f) break;
                inp.MoveInput(Vector2.zero);
                Check(fpc.transform.position.z <= -10.7f, $"entrou no banheiro pela porta (z {fpc.transform.position.z:0.00}, {t - marca:0.0}s)");
                etapa++; marca = t;
                break;

            case 6:
                if (t - marca < 0.8f) break;
                CamTest.Foto("subirtest_2_banheiro");
                Fim();
                break;
        }
    }

    private static void Fim()
    {
        SubirBeirada.ForcarFrente = false;
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
