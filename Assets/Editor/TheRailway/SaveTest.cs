using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play do sistema de save na CenaPrincipal: muda o mundo, salva no slot 3, muda de novo,
/// carrega e confere se voltou tudo. Depois roda o salvamento de jogo novo (JOGAR) no slot 2.
/// Os saves de verdade são guardados antes e devolvidos no fim. Relatório: Temp/TheRailway/savetest.txt.
/// </summary>
[InitializeOnLoad]
public static class SaveTest
{
    private const string Key = "TheRailway.SaveTest";
    private const string Folder = "Temp/TheRailway";
    private const string Relatorio = Folder + "/savetest.txt";
    private const string Backup = Folder + "/saves_backup";
    private const int SlotTeste = 2;   // índice 2 = Slot 3
    private const int SlotNovo = 1;    // índice 1 = Slot 2

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static float marca;
    private static int etapa, falhas;
    private static Vector3 posFaca;

    static SaveTest()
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

        // guarda os saves de verdade: o teste escreve nos slots
        Directory.CreateDirectory(Backup);
        foreach (var velho in Directory.GetFiles(Backup)) File.Delete(velho);
        foreach (var f in Directory.GetFiles(Application.persistentDataPath, "save_slot_*.json"))
            File.Copy(f, Path.Combine(Backup, Path.GetFileName(f)), true);

        SessionState.SetBool(Key, true);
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
        log.AppendLine($"savetest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Avanca(float t)
    {
        etapa++;
        marca = t;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Definir(object alvo, string propriedade, object valor) =>
        alvo.GetType().GetProperty(propriedade, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .GetSetMethod(true).Invoke(alvo, new[] { valor });

    private static void DefinirCampo(object alvo, string campo, object valor) =>
        alvo.GetType().GetField(campo, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .SetValue(alvo, valor);

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 240) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }

        var gsc = UnityEngine.Object.FindFirstObjectByType<GameSaveController>();
        var armas = ArmasDoJogador.Instance;
        var trem = UnityEngine.Object.FindFirstObjectByType<TrainInteraction>();
        var carvao = UnityEngine.Object.FindFirstObjectByType<CombustivelTrem>();
        var inv = PlayerInventory.Instance;

        switch (etapa)
        {
            case 0: // espera a cena montar
                if (LoadingScreen.IsLoading || gsc == null || armas == null || trem == null || carvao == null || inv == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca > 4f) Avanca(t);
                break;

            case 1: // monta o estado que vai pro save
                log.AppendLine("-- antes de salvar: carvão no tender, faca no chão, rifle na mão, pente e trilho");
                Definir(carvao, "Carvao", 2.5f);
                inv.AddItem("faca", 1);
                armas.Equipar("faca");
                armas.Largar();
                var faca = UnityEngine.Object.FindObjectsByType<LargadoNoChao>(FindObjectsSortMode.None);
                Check(faca.Length >= 1, $"a faca foi largada no chão ({faca.Length})");
                if (faca.Length >= 1) posFaca = faca[0].transform.position;
                inv.AddItem("rifle", 1);
                armas.Equipar("rifle");
                Definir(armas, "NoPente", 3);
                DefinirCampo(trem, "splinePosition", 0.4f);
                gsc.SaveGame(SlotTeste);
                Check(SaveManager.HasSave(SlotTeste), "save gravado no slot 3");
                Avanca(t);
                break;

            case 2: // muda tudo, para ver se o carregamento devolve
                Definir(carvao, "Carvao", 0f);
                armas.Equipar("");
                Definir(armas, "NoPente", 0);
                DefinirCampo(trem, "splinePosition", 0.9f);
                foreach (var l in UnityEngine.Object.FindObjectsByType<LargadoNoChao>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(l.gameObject);
                Avanca(t);
                break;

            case 3: // carrega o slot 3
                gsc.LoadGame(SlotTeste);
                Avanca(t);
                break;

            case 4: // confere depois do carregamento (o mundo volta uns frames depois)
                if (t - marca < 3f) break;
                log.AppendLine("-- depois de carregar");
                log.AppendLine($"  diag: frames {Time.frameCount}, timeScale {Time.timeScale}, pausado {EditorApplication.isPaused}, carregando {LoadingScreen.IsLoading}, pausa {PauseMenu.IsPaused}");
                Check(Math.Abs(carvao.Carvao - 2.5f) < 0.01f, $"carvão do tender voltou ({carvao.Carvao:0.00}, esperado 2,50)");
                Check(Math.Abs(trem.PosicaoNoTrilho - 0.4f) < 0.001f, $"trem voltou no trilho ({trem.PosicaoNoTrilho:0.000}, esperado 0,400)");
                Check(armas.Equipada == "rifle", $"arma na mão voltou (\"{armas.Equipada}\", esperado \"rifle\")");
                Check(armas.NoPente == 3, $"pente do rifle voltou ({armas.NoPente}, esperado 3)");
                var achados = UnityEngine.Object.FindObjectsByType<LargadoNoChao>(FindObjectsSortMode.None);
                var volta = Array.Find(achados, a => a.itemId == "faca");
                Check(volta != null, "a faca largada voltou ao chão");
                if (volta != null) Check(Vector3.Distance(volta.transform.position, posFaca) < 0.05f, $"a faca voltou no mesmo lugar ({Vector3.Distance(volta.transform.position, posFaca):0.000} m de diferença)");
                Avanca(t);
                break;

            case 5: // salvamento automático de jogo novo (o mesmo caminho do JOGAR), no slot 2
                File.Delete(Path.Combine(Application.persistentDataPath, $"save_slot_{SlotNovo}.json"));
                var metodo = typeof(GameSaveController).GetMethod("SalvarNovoJogo", BindingFlags.Instance | BindingFlags.NonPublic);
                gsc.StartCoroutine((IEnumerator)metodo.Invoke(gsc, new object[] { SlotNovo }));
                Avanca(t);
                break;

            case 6:
                if (t - marca < 3f) break;
                Check(SaveManager.HasSave(SlotNovo), "jogo novo salvou sozinho no slot 2");
                if (SaveManager.HasSave(SlotNovo))
                {
                    var d = SaveManager.Load(SlotNovo);
                    Check(d.versao >= 3, $"save novo tem a versão 3 do formato (versão {d.versao})");
                    Check(!string.IsNullOrEmpty(d.cena), $"save novo guardou a cena ({d.cena})");
                }
                Fim();
                break;
        }
    }

    private static void Fim()
    {
        // devolve os saves de verdade
        foreach (var f in Directory.GetFiles(Application.persistentDataPath, "save_slot_*.json")) File.Delete(f);
        foreach (var f in Directory.GetFiles(Backup))
            File.Copy(f, Path.Combine(Application.persistentDataPath, Path.GetFileName(f)), true);

        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
