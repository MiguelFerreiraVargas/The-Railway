using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Passeio de fotos pela câmera do jogo: no prólogo ("passeio:prologo") ou na cena principal
/// ("passeio:principal"), leva o Cândido a cada lugar importante, espera a câmera assentar e fotografa.
/// Também anota a câmera, a névoa e a luz de cada cena, para comparar. Relatório: passeio_[cena].txt.
/// </summary>
[InitializeOnLoad]
public static class PasseioTest
{
    private const string Key = "TheRailway.PasseioTest";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, idx;
    private static float marca;
    private static string cena = "prologo";
    private static readonly List<(string nome, Vector3 p)> lugares = new List<(string, Vector3)>();

    static PasseioTest()
    {
        EditorApplication.playModeStateChanged += Mudou;
        if (SessionState.GetBool(Key, false) && EditorApplication.isPlaying) Comecar();
    }

    private static string Relatorio => $"Temp/TheRailway/passeio_{SessionState.GetString(Key + ".cena", "prologo")}.txt";

    public static void Start(string qual)
    {
        SessionState.SetString(Key + ".cena", qual);
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty) { File.WriteAllText(Relatorio, "PARADO: há cena com mudanças não salvas."); return; }
        SessionState.SetBool(Key, true);
        SessionState.SetBool(Key + ".bg", PlayerSettings.runInBackground);
        PlayerSettings.runInBackground = true;
        EditorSceneManager.OpenScene(qual == "principal" ? IsometricoBuilder.ScenePath : "Assets/Scenes/Prologo.unity", OpenSceneMode.Single);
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
        cena = SessionState.GetString(Key + ".cena", "prologo");
        etapa = 0; idx = 0; marca = 0f;
        lugares.Clear();
        log.Clear();
        log.AppendLine($"passeio {cena} iniciado ({DateTime.Now:HH:mm:ss})");
        CameraIsometrica.SemOlharAdiante = true;
        EditorApplication.update += Tick;
    }

    // chão livre mais baixo perto do ponto (o piso de dentro ou o terreno, nunca o telhado)
    private static Vector3 Livre(Vector3 perto)
    {
        for (float r = 0f; r < 7f; r += 0.5f)
            for (int k = 0; k < 12; k++)
            {
                float a = k * 30f * Mathf.Deg2Rad;
                var q = perto + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                var hits = Physics.RaycastAll(new Vector3(q.x, perto.y + 30f, q.z), Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h.normal.y > 0.7f && h.point.y < perto.y).OrderByDescending(h => h.point.y);
                foreach (var h in hits)
                {
                    var p = h.point + Vector3.up * 0.05f;
                    if (!Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) return p;
                    break;
                }
            }
        return perto;
    }

    private static Vector3 Centro(string nome)
    {
        var t = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == nome);
        if (t == null) return Vector3.positiveInfinity;
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return t.position;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b.center;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 200) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var iso = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();

        switch (etapa)
        {
            case 0:
            {
                if (LoadingScreen.IsLoading || fpc == null || iso == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < (cena == "prologo" ? 7f : 3f)) break; // o prólogo começa acordando
                var c = Camera.main;
                log.AppendLine($"  câmera: {c.name}, ortográfica {c.orthographic}, tamanho {c.orthographicSize:0.0}, fov {c.fieldOfView:0}, giro {c.transform.eulerAngles:F0}, longe do Cândido {Vector3.Distance(c.transform.position, fpc.transform.position):0.0} m");
                log.AppendLine($"  CameraIsometrica: distancia {iso.distancia:0.0}, giro {iso.giro:0}, interior {iso.Interior}");
                var vcam = iso.GetComponent<CinemachineCamera>();
                if (vcam != null) log.AppendLine($"  cinemachine: prioridade {vcam.Priority.Value}, lente orto {vcam.Lens.Orthographic}, tamanho {vcam.Lens.OrthographicSize:0.0}, perto {vcam.Lens.NearClipPlane:0.00}, longe {vcam.Lens.FarClipPlane:0}");
                foreach (var v in UnityEngine.Object.FindObjectsByType<CinemachineVirtualCameraBase>(FindObjectsSortMode.None))
                    log.AppendLine($"    vcam {v.name} prioridade {v.Priority.Value} ativa {v.isActiveAndEnabled}");
                log.AppendLine($"  névoa {RenderSettings.fog} {RenderSettings.fogMode} densidade {RenderSettings.fogDensity:0.000} cor {RenderSettings.fogColor}, ambiente {RenderSettings.ambientMode} {RenderSettings.ambientLight} intensidade {RenderSettings.ambientIntensity:0.00}");
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional))
                    log.AppendLine($"  sol {l.name}: {l.intensity:0.00} cor {l.color} giro {l.transform.eulerAngles:F0} sombra {l.shadows}");
                foreach (var v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                    log.AppendLine($"  volume {v.name}: global {v.isGlobal}, peso {v.weight:0.00}, perfil {(v.sharedProfile != null ? v.sharedProfile.name + " [" + string.Join(", ", v.sharedProfile.components.Where(x => x.active).Select(x => x.GetType().Name)) + "]" : "-")}");
                var modo = ModoCamera.Instance;
                log.AppendLine($"  modo: isométrico {modo?.Isometrico}");

                // lugares
                if (cena == "prologo")
                {
                    lugares.Add(("inicio", fpc.transform.position));
                    foreach (var n in new[] { "Banco e Jornais", "Casa da Estacao", "Escritorio da Estacao", "Caixa d'Agua", "Galpao de Carvao", "Banheiro", "Trem Parado", "Vagao Tombado" })
                    {
                        var p = Centro(n);
                        if (!float.IsInfinity(p.x)) lugares.Add((n, p));
                    }
                }
                else
                {
                    lugares.Add(("inicio", fpc.transform.position));
                    var trem = UnityEngine.Object.FindFirstObjectByType<TrainInteraction>();
                    if (trem != null) lugares.Add(("trem", trem.transform.position + trem.transform.right * 3f));
                    foreach (var e in UnityEngine.Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None).Where(e => e.GetComponentInParent<TrainInteraction>() == null).OrderBy(e => e.name).Take(5))
                        lugares.Add((e.name, e.transform.position));
                }
                CamTest.Foto($"passeio_{cena}_0_inicio");
                idx = 1;
                etapa = 1;
                break;
            }

            case 1:
                if (idx >= lugares.Count) { Fim(); break; }
                CamTest.Teleportar(fpc, Livre(lugares[idx].p));
                iso.Recentrar();
                etapa = 2; marca = t;
                break;

            case 2:
                if (t - marca < 1.6f) break;
                var dentro = Estrutura.ComJogador;
                log.AppendLine($"    escala de tempo {Time.timeScale:0.00}, pausa {PauseMenu.IsPaused}, leitura {Leitura.Aberta}, câmera {Camera.main.transform.position:F1}, vcam iso {iso.transform.position:F1}, alvo {(iso.alvo != null ? iso.alvo.name + " " + iso.alvo.position.ToString("F1") : "-")}, fpc ligado {fpc.enabled}");
                log.AppendLine($"  {lugares[idx].nome}: Cândido em {fpc.transform.position:F1}, dentro de {(dentro != null ? dentro.name : "nada")}, E: {(PlayerInteractor.Atual != null ? PlayerInteractor.Atual.name + " \"" + PlayerInteractor.Atual.Texto + "\"" : "-")}");
                CamTest.Foto($"passeio_{cena}_{idx}_{lugares[idx].nome.Replace(' ', '_').Replace("'", "")}");
                // o que aparece em alguns pontos da tela (para achar manchas estranhas): renderers cruzados pelo raio
                foreach (var vp in new[] { new Vector2(0.21f, 0.5f), new Vector2(0.3f, 0.45f) })
                {
                    var raioTela = Camera.main.ViewportPointToRay(vp);
                    var achados = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                        .Where(r => r.enabled && r.isVisible && r.bounds.IntersectRay(raioTela, out _))
                        .Select(r => { r.bounds.IntersectRay(raioTela, out float d); return (r, d); }).OrderBy(x => x.d).Take(4)
                        .Select(x => $"{x.r.name} ({x.r.transform.parent?.name}, {x.r.sharedMaterial?.name}/{x.r.sharedMaterial?.shader.name}, y {x.r.bounds.min.y:0.0}-{x.r.bounds.max.y:0.0})");
                    log.AppendLine($"    na tela {vp}: {string.Join(" | ", achados)}");
                }
                idx++;
                etapa = 1;
                break;
        }
    }

    private static void Fim()
    {
        CameraIsometrica.SemOlharAdiante = false;
        log.AppendLine("fim");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
