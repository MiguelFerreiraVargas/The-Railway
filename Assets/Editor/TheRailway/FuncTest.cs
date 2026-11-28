using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play de três coisas novas: o tênder não aceita carvão quando a barra mostra cheio,
/// o item tirado da mochila aparece no chão, e a fogueira assa a carne (crua, mal passada, passada, queimada).
/// Relatório: Temp/TheRailway/funcs.txt.
/// </summary>
[InitializeOnLoad]
public static class FuncTest
{
    private const string Key = "TheRailway.FuncTest";
    private const string Relatorio = "Temp/TheRailway/funcs.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca;

    static FuncTest()
    {
        EditorApplication.playModeStateChanged += Mudou;
        if (SessionState.GetBool(Key, false) && EditorApplication.isPlaying) Comecar();
    }

    public static void Start()
    {
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty)
            {
                File.WriteAllText(Relatorio, "PARADO: há cena com mudanças não salvas.");
                return;
            }
        SessionState.SetBool(Key, true);
        SessionState.SetBool(Key + ".bg", PlayerSettings.runInBackground);
        PlayerSettings.runInBackground = true; // o jogo segue rodando mesmo com a janela sem foco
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
        log.AppendLine($"funcs iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Definir(object alvo, string prop, object valor) =>
        alvo.GetType().GetProperty(prop, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .GetSetMethod(true).Invoke(alvo, new[] { valor });

    private static void DefinirCampo(object alvo, string campo, object valor) =>
        alvo.GetType().GetField(campo, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(alvo, valor);

    private static T Campo<T>(object alvo, string campo) =>
        (T)alvo.GetType().GetField(campo, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(alvo);

    private static int Qtd(string id) => PlayerInventory.Instance != null ? PlayerInventory.Instance.GetQuantity(id) : -1;

    private static void Avanca(float t)
    {
        etapa++;
        marca = t;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 120) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }

        var inv = PlayerInventory.Instance;
        var tender = UnityEngine.Object.FindFirstObjectByType<CombustivelTrem>();
        var mochila = UnityEngine.Object.FindFirstObjectByType<TelaMochila>(FindObjectsInactive.Include);
        var fogo = UnityEngine.Object.FindFirstObjectByType<Fogueira>();

        switch (etapa)
        {
            case 0: // espera a cena
                if (LoadingScreen.IsLoading || inv == null || tender == null || mochila == null || fogo == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca > 3f) Avanca(t);
                break;

            case 1: // tênder: fica com 9,2 (a barra mostra 10/10) e tenta pôr uma pedra
                log.AppendLine("-- tênder");
                inv.AddItem("carvao", 1);
                Definir(tender, "Carvao", 9.2f);
                Check(tender.Cheio, "tênder com 9,2 conta como cheio (barra mostra 10/10)");
                tender.Interagir();
                Check(Math.Abs(tender.Carvao - 9.2f) < 0.001f, $"não aceitou carvão ({tender.Carvao:0.00})");
                Check(Qtd("carvao") == 1, "a pedra continua na mão");
                Avanca(t);
                break;

            case 2: // item tirado da mochila vai pro chão
                log.AppendLine("-- mochila");
                inv.AddItem("agua", 1);
                int antes = Qtd("agua");
                var m = typeof(TelaMochila).GetMethod("Largar", BindingFlags.Instance | BindingFlags.NonPublic);
                m.Invoke(mochila, new object[] { "agua" });
                Check(Qtd("agua") == antes - 1, "a água saiu da mochila");
                var largados = UnityEngine.Object.FindObjectsByType<LargadoNoChao>(FindObjectsSortMode.None);
                Check(Array.Exists(largados, l => l.itemId == "agua"), "a água apareceu no chão");
                Avanca(t);
                break;

            case 3: // fogueira: acende com fósforo
                log.AppendLine("-- fogueira");
                inv.AddItem("fosforos", 1);
                fogo.Interagir();
                Check(fogo.Acesa, "acendeu com fósforo");
                inv.AddItem("carne_crua", 4);
                fogo.Interagir();
                Check(fogo.TemCarne, "pôs a carne no espeto");
                Check(Qtd("carne_crua") == 3, "a carne saiu da mochila");
                Avanca(t);
                break;

            case 4: // o tempo passa de verdade
                if (t - marca < 3f) break;
                float s = Campo<float>(fogo, "segundos");
                log.AppendLine($"  diag: timeScale {Time.timeScale}, deltaTime {Time.deltaTime}, frames {Time.frameCount}, ativo {fogo.isActiveAndEnabled}, temCarne {fogo.TemCarne}");
                Check(s > 2.5f, $"o tempo da carne anda ({s:0.0} s)");
                Check(fogo.Texto.Contains("TIRAR"), $"aviso mostra para tirar a carne (\"{fogo.Texto}\")");
                DefinirCampo(fogo, "segundos", 25f);
                fogo.Interagir();
                Check(Qtd("carne_mal") == 1, "aos 25 s tirou carne mal passada");
                Avanca(t);
                break;

            case 5: // segunda carne: passada
                DefinirCampo(fogo, "segundos", 0f);
                fogo.Interagir(); // pôe a crua
                DefinirCampo(fogo, "segundos", 40f);
                fogo.Interagir();
                Check(Qtd("carne_passada") == 1, "aos 40 s tirou carne passada");
                Avanca(t);
                break;

            case 6: // terceira: queimada
                DefinirCampo(fogo, "segundos", 0f);
                fogo.Interagir();
                DefinirCampo(fogo, "segundos", 57f);
                fogo.Interagir();
                Check(Qtd("carne_queimada") == 1, "aos 57 s tirou carne queimada");
                Avanca(t);
                break;

            case 7: // crua: se tirar cedo, sai crua
                DefinirCampo(fogo, "segundos", 0f);
                fogo.Interagir();
                fogo.Interagir();
                Check(Qtd("carne_crua") >= 1, "tirar cedo devolve carne crua");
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
