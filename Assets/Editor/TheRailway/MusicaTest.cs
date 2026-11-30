using System;
using System.IO;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play da trilha sonora: a música certa para cada situação (fora, dentro de casa, combate,
/// perigo) e o tempo para gerar as faixas. Relatório: Temp/TheRailway/musicatest.txt.
/// </summary>
[InitializeOnLoad]
public static class MusicaTest
{
    private const string Key = "TheRailway.MusicaTest";
    private const string Relatorio = "Temp/TheRailway/musicatest.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca;

    static MusicaTest()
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
        log.AppendLine($"musicatest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static string Tocando()
    {
        var t = TrilhaSonora.Instance;
        if (t == null) return "sem trilha";
        string s = t.Atual.ToString();
        foreach (var a in t.GetComponents<AudioSource>()) if (a.isPlaying && a.clip != null) s += $" [{a.clip.name} vol {a.volume:0.00}]";
        return s;
    }

    private static Vector3 Fora(GameObject dom)
    {
        var en = dom.transform.Find("Entrada");
        var de = dom.transform.Find("Dentro");
        Vector3 p = en.position + (en.position - de.position).normalized * 8f;
        p.y = Terrain.activeTerrain.SampleHeight(p) + Terrain.activeTerrain.transform.position.y + 0.1f;
        return p;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 120) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var dom = GameObject.Find("Dom");
        var trilha = TrilhaSonora.Instance;

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || dom == null || trilha == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca > 2f)
                {
                    CamTest.Teleportar(fpc, Fora(dom));
                    etapa++; marca = t;
                }
                break;

            case 1:
                if (t - marca < 5f) break;
                Check(trilha.Atual == TrilhaSonora.Estado.Explorando, $"lá fora: música de explorar ({Tocando()})");
                CamTest.Teleportar(fpc, dom.transform.Find("Dentro").position + Vector3.up * 0.1f);
                etapa++; marca = t;
                break;

            case 2:
                if (t - marca < 5f) break;
                Check(trilha.Atual == TrilhaSonora.Estado.DentroDeCasa, $"dentro da casa: música de casa ({Tocando()})");
                CamTest.Teleportar(fpc, Fora(dom));
                ArmasDoJogador.MarcarCombate(1f);
                etapa++; marca = t;
                break;

            case 3:
                if (t - marca < 1f) break;
                Check(trilha.Atual == TrilhaSonora.Estado.Combate, $"em combate: música de combate na hora ({Tocando()})");
                // fim do combate e pouca vida
                typeof(ArmasDoJogador).GetField("emCombate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, false);
                var st = PlayerStats.Instance;
                st.vida.atual = st.vida.maximo * 0.15f;
                etapa++; marca = t;
                break;

            case 4:
                if (t - marca < 5f) break;
                Check(trilha.Atual == TrilhaSonora.Estado.Perigo, $"com pouca vida: música de perigo ({Tocando()})");
                PlayerStats.Instance.vida.atual = PlayerStats.Instance.vida.maximo;
                TrilhaSonora.Forcar(TrilhaSonora.Estado.NoTrem);
                etapa++; marca = t;
                break;

            case 5:
                if (t - marca < 1f) break;
                Check(trilha.Atual == TrilhaSonora.Estado.NoTrem, $"música do trem gerada e tocando ({Tocando()})");
                TrilhaSonora.Forcar(TrilhaSonora.Estado.Creditos);
                etapa++; marca = t;
                break;

            case 6:
                if (t - marca < 1f) break;
                Check(trilha.Atual == TrilhaSonora.Estado.Creditos, $"música dos créditos ({Tocando()})");
                // tempo para gerar uma faixa (as geradas ficam guardadas: mede uma nova)
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var clip = Sintetizador.Gerar(TrilhaSonora.Estado.Final);
                sw.Stop();
                log.AppendLine($"  gerar a faixa do final: {sw.ElapsedMilliseconds} ms ({clip.length:0.0} s de música)");
                Check(sw.ElapsedMilliseconds < 1500, "gera rápido o bastante para não travar o jogo");
                // exporta as faixas para ouvir fora do jogo
                Directory.CreateDirectory("Temp/TheRailway/musicas");
                foreach (TrilhaSonora.Estado e in Enum.GetValues(typeof(TrilhaSonora.Estado)))
                    if (e != TrilhaSonora.Estado.Nenhum) Wav($"Temp/TheRailway/musicas/{(int)e}_{e}.wav", Sintetizador.Amostras(e));
                log.AppendLine("  faixas exportadas em Temp/TheRailway/musicas");
                Fim();
                break;
        }
    }

    private static void Wav(string caminho, float[] amostras)
    {
        const int taxa = 22050;
        using (var w = new BinaryWriter(File.Create(caminho)))
        {
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + amostras.Length * 2); w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(taxa); w.Write(taxa * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(amostras.Length * 2);
            foreach (var v in amostras) w.Write((short)Mathf.Clamp(v * 32767f, -32768f, 32767f));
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
