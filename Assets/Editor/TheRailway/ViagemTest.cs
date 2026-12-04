using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Viagem automática de trem do começo ao fim da linha (comando "viagemtest"): enche o tênder, senta o Cândido,
/// acelera o tempo e anota cada parada (onde, por quê, a que distância do obstáculo e se ele aparece na tela).
/// A cada parada por obstáculo, resolve o evento pela marca dele e segue. Relatório: Temp/TheRailway/viagemtest.txt.
/// </summary>
[InitializeOnLoad]
public static class ViagemTest
{
    private const string Key = "TheRailway.ViagemTest";
    private const string Relatorio = "Temp/TheRailway/viagemtest.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas, paradas;
    private static float marca, ultimaVel;

    static ViagemTest()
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
        etapa = 0; falhas = 0; paradas = 0; marca = 0f; ultimaVel = 0f;
        log.Clear();
        log.AppendLine($"viagemtest ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Set(object o, string campo, object v) => o.GetType().GetField(campo, BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(o, v);

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 400) { log.AppendLine($"TEMPO ESGOTADO (etapa {etapa})"); Fim(); return; }
        if (LoadingScreen.IsLoading) return;
        var trem = UnityEngine.Object.FindFirstObjectByType<TrainInteraction>();
        var comb = trem != null ? trem.GetComponentInChildren<CombustivelTrem>() : null;
        if (trem == null) return;

        switch (etapa)
        {
            case 0:
                if (marca == 0f) { marca = t; return; }
                if (t - marca < 5f) return;
                log.AppendLine($"  eventos na linha: {EventoFerrovia.Todos.Count} em t = {string.Join(", ", EventoFerrovia.Todos.OrderBy(e => e.t).Select(e => $"{e.t:0.00} ({e.tipo})"))}");
                if (comb != null) comb.GetType().GetProperty("Carvao").SetValue(comb, (float)comb.Capacidade);
                trem.ToggleTrain();
                Time.timeScale = 6f;
                etapa = 1; marca = t;
                return;

            case 1:
            {
                float v = trem.VelocidadeAtual;
                if (ultimaVel > 0.05f && v < 0.001f && trem.IsInsideTrain)
                {
                    paradas++;
                    float tAqui = trem.PosicaoNoTrilho;
                    float tb = EventoFerrovia.ProximoBloqueio(tAqui, out var ev);
                    string motivo = ev != null && tb - tAqui < 0.02f ? $"obstáculo {ev.tipo} (t {ev.t:0.000}, {Vector3.Distance(ev.transform.position, trem.transform.position):0} m da locomotiva)"
                        : comb != null && !comb.TemCarvao ? "acabou o carvão" : "SEM MOTIVO";
                    bool visivel = ev != null && ev.GetComponentsInChildren<Renderer>().Any(r => r.enabled);
                    log.AppendLine($"  parada {paradas}: t {tAqui:0.000}, {motivo}, carvão {comb?.Carvao:0.0}, obstáculo com malha visível: {visivel}");
                    if (ev != null && tb - tAqui < 0.02f)
                    {
                        CamTest.Foto($"viagem_parada_{paradas}");
                        if (!string.IsNullOrEmpty(ev.flag)) GameFlags.Set(ev.flag); else Set(ev, "resolvido", true);
                    }
                    if (comb != null) comb.GetType().GetProperty("Carvao").SetValue(comb, (float)comb.Capacidade);
                    Set(trem, "accelerating", true);
                }
                ultimaVel = v;
                if (trem.PosicaoNoTrilho >= 0.999f || paradas > 20) { etapa = 2; return; }
                return;
            }

            case 2:
                log.AppendLine($"  chegou ao fim: t {trem.PosicaoNoTrilho:0.000}, {paradas} paradas em {t - marca:0} s reais (tempo x6)");
                Check(trem.PosicaoNoTrilho >= 0.999f, "a viagem chega ao fim da linha");
                Time.timeScale = 1f;
                Fim();
                return;
        }
    }

    private static void Fim()
    {
        Time.timeScale = 1f;
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
