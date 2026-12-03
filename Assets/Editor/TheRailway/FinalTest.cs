using System;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play do conteúdo de George Stephenson (páginas, objetivo) e do final do jogo: entra na base,
/// fotografa a cena final em cada momento e confere os créditos. Relatório: Temp/TheRailway/finaltest.txt.
/// </summary>
[InitializeOnLoad]
public static class FinalTest
{
    private const string Key = "TheRailway.FinalTest";
    private const string Relatorio = "Temp/TheRailway/finaltest.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca;
    private static string ultimoMomento = "";
    private static float inicioCreditos = -1f;
    private static int fotosCreditos;

    static FinalTest()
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
            ChegadaBase.Momento = null;
            ChegadaBase.Velocidade = 1f;
            inicio = -1;
        }
    }

    private static void Comecar()
    {
        if (inicio >= 0) return;
        inicio = EditorApplication.timeSinceStartup;
        etapa = 0; falhas = 0; marca = 0f; ultimoMomento = ""; inicioCreditos = -1f; fotosCreditos = 0;
        log.Clear();
        log.AppendLine($"finaltest iniciado ({DateTime.Now:HH:mm:ss})");
        ChegadaBase.Velocidade = 2.5f;
        ChegadaBase.Momento = Momento;
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Momento(string nome)
    {
        ultimoMomento = nome;
        log.AppendLine($"  momento: {nome} ({EditorApplication.timeSinceStartup - inicio:0} s)");
        var cam = GameObject.Find("Camera do Final")?.GetComponent<Camera>();
        if (nome == "de joelhos" || nome == "chorando" || nome == "grito")
        {
            if (cam != null) CamTest.Foto("final_" + nome.Replace(' ', '_'), cam);
            var corpo = GameObject.FindWithTag("Player")?.GetComponentInChildren<CorpoAnimado>(true);
            Check(corpo != null && corpo.Ajoelhar > 0.9f, $"{nome}: Cândido de joelhos ({(corpo != null ? corpo.Ajoelhar : -1f):0.00})");
            // foto de perto do corpo
            if (corpo != null)
            {
                var go = new GameObject("cam corpo"); var c = go.AddComponent<Camera>(); c.fieldOfView = 40f; c.depth = 200;
                var alvo = corpo.transform.position + Vector3.up * 0.75f;
                var f = corpo.transform.forward;
                go.transform.position = alvo + f * 2.6f + corpo.transform.right * 1.4f + Vector3.up * 0.4f;
                go.transform.LookAt(alvo);
                CamTest.Foto("final_corpo_" + nome.Replace(' ', '_'), c);
                UnityEngine.Object.DestroyImmediate(go);
            }
            if (nome == "de joelhos") { Wav(SomDoFinal.Choro(), "Temp/TheRailway/final_choro.wav"); Wav(SomDoFinal.Grito(), "Temp/TheRailway/final_grito.wav"); }
        }
        if (nome == "base vazia" || nome == "sozinho" || nome == "fim da cena")
        {
            if (cam != null) CamTest.Foto("final_" + nome.Replace(' ', '_'), cam);
            else log.AppendLine("    sem câmera do final");
        }
        if (nome == "fim da cena")
        {
            // não resta ninguém: só o Cândido na base
            int gente = UnityEngine.Object.FindObjectsByType<CorpoAnimado>(FindObjectsSortMode.None).Length;
            Check(gente == 1, $"no final só resta o Cândido ({gente} corpo(s) na cena)");
        }
        if (nome == "creditos") inicioCreditos = (float)EditorApplication.timeSinceStartup;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 240) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa} (último momento: {ultimoMomento})"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || ChegadaBase.Instance == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca > 4f) { etapa++; marca = t; }
                break;

            case 1:
                {
                    // conteúdo de Stephenson
                    var paginas = UnityEngine.Object.FindObjectsByType<Jornal>(FindObjectsSortMode.None).Where(j => j.name == "Pagina Stephenson").ToList();
                    Check(paginas.Count == 8, $"páginas 2 a 9 espalhadas pelas casas ({paginas.Count})");
                    var extras = UnityEngine.Object.FindObjectsByType<Jornal>(FindObjectsSortMode.None).Where(j => j.name.StartsWith("Pagina Extra")).ToList();
                    Check(extras.Count == 4, $"páginas 10 a 13 nos acampamentos e no trem ({string.Join("; ", extras.Select(j => j.name + " em " + j.Lugar + " " + j.transform.position.ToString("F1")))})");
                    var todas = UnityEngine.Object.FindObjectsByType<Jornal>(FindObjectsSortMode.None).Where(j => j.PaginaStephenson).ToList();
                    Check(todas.All(j => j.Data.EndsWith("de " + Stephenson.TotalPaginas) || j.Flag == Stephenson.Flag(1)), $"todas dizem \"de {Stephenson.TotalPaginas}\" ({string.Join(", ", todas.Select(j => j.Data).Distinct().Take(4))})");
                    Check(UnityEngine.Object.FindFirstObjectByType<ViagemStephenson>() != null, "a história de Stephenson está ativa na cena");
                    Check(GameObject.Find("Diario do Radio") != null, "diário do rádio na frente da base");
                    Check(GameObject.Find("Pichacao") != null, "placa pichada na base");
                    var luzes = GameObject.Find("Base dos Sobreviventes").GetComponentsInChildren<Light>().Length;
                    Check(luzes == 0, $"a base está apagada ({luzes} luzes)");
                    // vai até o portão e entra
                    var b = ChegadaBase.Instance.transform;
                    var fora = b.position + b.parent.forward * 2.5f;
                    var ter = Terrain.activeTerrain;
                    fora.y = ter.SampleHeight(fora) + ter.transform.position.y + 0.1f;
                    CamTest.Teleportar(fpc, fora);
                    ChegadaBase.Instance.Interagir();
                    etapa++; marca = t;
                }
                break;

            case 2:
                if (inicioCreditos > 0f && fotosCreditos < 2 && t - inicioCreditos > 3.5f + fotosCreditos * 3f)
                {
                    fotosCreditos++;
                    ScreenCapture.CaptureScreenshot(Path.GetFullPath($"Temp/TheRailway/final_creditos_{fotosCreditos}.png"));
                }
                if (ultimoMomento != "fim") break;
                Check(true, "a cena final chegou ao fim (créditos e volta ao menu)");
                Fim();
                break;
        }
    }

    private static void Wav(AudioClip c, string caminho)
    {
        var d = new float[c.samples * c.channels];
        c.GetData(d, 0);
        using (var w = new BinaryWriter(File.Create(caminho)))
        {
            int bytes = d.Length * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)c.channels); w.Write(c.frequency); w.Write(c.frequency * c.channels * 2); w.Write((short)(c.channels * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (var v in d) w.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32767f));
        }
        log.AppendLine($"  som salvo: {caminho} ({c.length:0.0} s)");
    }

    private static void Fim()
    {
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        ChegadaBase.Momento = null;
        ChegadaBase.Velocidade = 1f;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
