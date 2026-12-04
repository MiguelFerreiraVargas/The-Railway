using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Fotos pela câmera do jogo com o Cândido em vários pontos dentro de cada casa (comando "casafotos"), para ver a
/// transparência das paredes andando de um cômodo para outro. Anota quantos pedaços estão transparentes em cada
/// foto. Fotos casa_[casa]_[n].png; relatório Temp/TheRailway/casafotos.txt.
/// </summary>
[InitializeOnLoad]
public static class CasaFotosTest
{
    private const string Key = "TheRailway.CasaFotos";
    private const string Relatorio = "Temp/TheRailway/casafotos.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, idx;
    private static float marca;
    private static readonly List<(string casa, Vector3 p)> pontos = new List<(string, Vector3)>();

    static CasaFotosTest()
    {
        EditorApplication.playModeStateChanged += Mudou;
        if (SessionState.GetBool(Key, false) && EditorApplication.isPlaying) Comecar();
    }

    public static void Start()
    {
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty) { File.WriteAllText(Relatorio, "PARADO: cena com mudanças"); return; }
        SessionState.SetBool(Key, true);
        SessionState.SetBool(Key + ".bg", PlayerSettings.runInBackground);
        PlayerSettings.runInBackground = true;
        SaveGameLoader.selectedSlot = -1; GameFlags.Clear();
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
            EditorApplication.update -= Tick; inicio = -1;
        }
    }

    private static void Comecar()
    {
        if (inicio >= 0) return;
        inicio = EditorApplication.timeSinceStartup; etapa = 0; idx = 0; marca = 0f;
        log.Clear(); pontos.Clear();
        log.AppendLine($"casafotos ({DateTime.Now:HH:mm:ss})");
        CameraIsometrica.SemOlharAdiante = true;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 200) { log.AppendLine("TEMPO ESGOTADO"); Fim(); return; }
        if (LoadingScreen.IsLoading) return;
        var jog = GameObject.FindWithTag("Player");
        if (jog == null) return;
        switch (etapa)
        {
            case 0:
                if (marca == 0f) { marca = t; return; }
                if (t - marca < 4f) return;
                foreach (var casa in UnityEngine.Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None).Where(e => e.name.StartsWith("Casa da") || e.name.StartsWith("Casa do") || e.name == "Dom").OrderBy(e => e.name))
                {
                    var pb = casa.pisos[0].bounds;
                    foreach (var (u, v) in new[] { (0.3f, 0.3f), (0.7f, 0.3f), (0.7f, 0.7f), (0.3f, 0.7f) })
                    {
                        var p = new Vector3(Mathf.Lerp(pb.min.x, pb.max.x, u), pb.max.y + 1f, Mathf.Lerp(pb.min.z, pb.max.z, v));
                        if (!Physics.Raycast(p, Vector3.down, out var h, 2f, ~0, QueryTriggerInteraction.Ignore) || !casa.pisos.Contains(h.collider)) continue;
                        if (Physics.CheckCapsule(h.point + Vector3.up * 0.5f, h.point + Vector3.up * 1.5f, 0.28f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        pontos.Add((casa.name, h.point));
                    }
                }
                etapa = 1; return;
            case 1:
            {
                if (idx >= pontos.Count) { Fim(); return; }
                var cc = jog.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                jog.transform.position = pontos[idx].p + Vector3.up * 0.05f;
                if (cc != null) cc.enabled = true;
                var cam = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>(); cam?.Recentrar();
                etapa = 2; marca = t; return;
            }
            case 2:
            {
                if (t - marca < 1.2f) return;
                var oc = UnityEngine.Object.FindFirstObjectByType<OcultarObstaculos>();
                int transp = oc != null ? oc.QuantosTransparentes : -1, esc = oc != null ? oc.QuantosEscondidos : -1;
                log.AppendLine($"  {pontos[idx].casa} ponto {idx}: {transp} pedaços transparentes, {esc} escondidos");
                CamTest.Foto($"casa_{pontos[idx].casa.Replace(' ', '_')}_{idx}");
                idx++; etapa = 1; return;
            }
        }
    }

    private static void Fim()
    {
        CameraIsometrica.SemOlharAdiante = false;
        File.WriteAllText(Relatorio, log.ToString() + "fim\n");
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false); inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
