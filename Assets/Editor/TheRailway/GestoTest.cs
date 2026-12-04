using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste dos gestos do corpo (comando "gestotest"): pegar do chão, pegar da mesa, vasculhar, abrir porta,
/// comer e beber. Fotografa cada um no meio, de lado, e confere que os pés não afundam ao abaixar.
/// Relatório: Temp/TheRailway/gestotest.txt (fotos gesto_*.png).
/// </summary>
[InitializeOnLoad]
public static class GestoTest
{
    private const string Key = "TheRailway.GestoTest";
    private const string Relatorio = "Temp/TheRailway/gestotest.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas, idx;
    private static float marca;
    private static GameObject camFoto;
    private static readonly (string nome, CorpoAnimado.Gestos g, float altura)[] gestos =
    {
        ("pegar_chao", CorpoAnimado.Gestos.Pegar, 0.05f), ("pegar_mesa", CorpoAnimado.Gestos.Pegar, 0.85f),
        ("vasculhar", CorpoAnimado.Gestos.Vasculhar, 0.9f), ("abrir", CorpoAnimado.Gestos.Abrir, 1f),
        ("comer", CorpoAnimado.Gestos.Comer, -1f), ("beber", CorpoAnimado.Gestos.Beber, -1f),
    };

    static GestoTest()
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
        etapa = 0; falhas = 0; idx = 0; marca = 0f;
        log.Clear();
        log.AppendLine($"gestotest ({DateTime.Now:HH:mm:ss})");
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
        if (t - inicio > 90) { log.AppendLine("TEMPO ESGOTADO"); Fim(); return; }
        if (LoadingScreen.IsLoading) return;
        var corpo = CorpoAnimado.DoJogador;
        if (corpo == null) return;
        var j = corpo.raiz;

        switch (etapa)
        {
            case 0:
                if (marca == 0f) { marca = t; return; }
                if (t - marca < 4f) return;
                etapa = 1;
                return;

            case 1:
            {
                if (idx >= gestos.Length) { Fim(); return; }
                var (nome, g, altura) = gestos[idx];
                if (altura >= 0f) corpo.Gesto(g, j.position + j.forward * 0.6f + Vector3.up * altura);
                else corpo.Gesto(g);
                etapa = 2; marca = t;
                return;
            }

            case 2:
            {
                if (t - marca < 0.42f) return;
                var (nome, g, altura) = gestos[idx];
                if (camFoto == null) { camFoto = new GameObject("cam gesto"); camFoto.AddComponent<Camera>().fieldOfView = 36f; }
                var c = camFoto.GetComponent<Camera>(); c.nearClipPlane = 0.05f;
                camFoto.transform.position = j.position + j.right * 2.4f + j.forward * 0.6f + Vector3.up * 1.2f;
                camFoto.transform.LookAt(j.position + Vector3.up * 0.8f);
                CamTest.Foto("gesto_" + nome, c);
                var smr = corpo.GetComponentInChildren<SkinnedMeshRenderer>();
                var m = new Mesh(); smr.BakeMesh(m, true);
                float minY = m.vertices.Select(v => smr.transform.TransformPoint(v).y).Min(), maxY = m.vertices.Select(v => smr.transform.TransformPoint(v).y).Max();
                UnityEngine.Object.DestroyImmediate(m);
                float chao = j.position.y;
                log.AppendLine($"  {nome}: corpo de {minY - chao:+0.00;-0.00} a {maxY - chao:0.00} m");
                Check(minY - chao > -0.08f, $"{nome}: nada afunda no chão");
                if (nome == "pegar_chao") Check(maxY - chao < 1.5f, $"pegar do chão: ele se abaixa ({maxY - chao:0.00} m)");
                idx++; etapa = 3; marca = t;
                return;
            }

            case 3:
                if (t - marca < 1.2f) return;
                etapa = 1;
                return;
        }
    }

    private static void Fim()
    {
        if (camFoto != null) UnityEngine.Object.Destroy(camFoto);
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
