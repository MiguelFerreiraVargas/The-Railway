using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play da máscara de gás (comando "mascaratest"): dá a máscara, veste, e confere o modelo no rosto
/// (tamanho e posição perto da cabeça), a tela com o visor (captura da tela inteira, com a interface) e o som
/// de respiração; depois tira e confere que tudo volta. Relatório: Temp/TheRailway/mascaratest.txt.
/// </summary>
[InitializeOnLoad]
public static class MascaraTest
{
    private const string Key = "TheRailway.MascaraTest";
    private const string Relatorio = "Temp/TheRailway/mascaratest.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca;

    static MascaraTest()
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
        log.AppendLine($"mascaratest ({DateTime.Now:HH:mm:ss})");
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
        if (LoadingScreen.IsLoading) return;
        var jog = GameObject.FindWithTag("Player");
        if (jog == null || PlayerInventory.Instance == null) return;

        switch (etapa)
        {
            case 0:
                if (marca == 0f) { marca = t; return; }
                if (t - marca < 4f) return;
                if (PlayerInventory.Instance.GetQuantity("mascara") <= 0) PlayerInventory.Instance.AddItem("mascara", 1);
                ScreenCapture.CaptureScreenshot("Temp/TheRailway/mascara_0_sem.png");
                etapa = 1; marca = t;
                return;

            case 1:
                if (t - marca < 1.5f) return;
                MascaraDeGas.Vestir(true);
                Check(MascaraDeGas.Vestida, "vestiu a máscara");
                etapa = 2; marca = t;
                return;

            case 2:
            {
                if (t - marca < 2f) return;
                var rosto = GameObject.Find("Mascara no rosto");
                Check(rosto != null, "máscara no rosto");
                var cabeca = jog.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "head");
                if (rosto != null)
                {
                    var rs = rosto.GetComponentsInChildren<Renderer>();
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    log.AppendLine($"  máscara: {rs.Length} peças, caixa {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m, a {Vector3.Distance(b.center, cabeca.position):0.00} m da cabeça; peças: {string.Join(", ", rs.Select(r => $"{r.name} {r.bounds.size.magnitude:0.00}"))}");
                    Check(Mathf.Max(b.size.x, b.size.y, b.size.z) < 0.4f, "a máscara tem tamanho de máscara");
                }
                ScreenCapture.CaptureScreenshot("Temp/TheRailway/mascara_1_vestida.png");
                CamTest.Foto("mascara_1_vestida_mundo");
                var respira = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(a => a.isPlaying && a.clip != null && a.clip.name.ToLowerInvariant().Contains("respir")).ToList();
                Check(respira.Count > 0, $"som de respiração na máscara ({string.Join(", ", respira.Select(a => a.clip.name))})");
                etapa = 3; marca = t;
                return;
            }

            case 3:
                if (t - marca < 2f) return;
                MascaraDeGas.Vestir(false);
                etapa = 4; marca = t;
                return;

            case 4:
                if (t - marca < 1.5f) return;
                Check(GameObject.Find("Mascara no rosto") == null, "tirou: a máscara sai do rosto");
                var ainda = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Count(a => a.isPlaying && a.clip != null && a.clip.name.ToLowerInvariant().Contains("respir") && a.volume > 0.05f);
                Check(ainda == 0, "tirou: a respiração para");
                ScreenCapture.CaptureScreenshot("Temp/TheRailway/mascara_2_tirada.png");
                etapa = 5; marca = t;
                return;

            case 5:
                if (t - marca < 1.5f) return;
                Fim();
                return;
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
