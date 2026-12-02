using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play dos eventos dos trilhos: árvore arrastada (gira para fora e fica), pedras jogadas para
/// fora da linha (ficam no chão), cervos espantados e lobos. Comando "eventostest".
/// Relatório: Temp/TheRailway/eventostest.txt (+ fotos eventos_*.png).
/// </summary>
[InitializeOnLoad]
public static class EventosTest
{
    private const string Key = "TheRailway.EventosTest";
    private const string Relatorio = "Temp/TheRailway/eventostest.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas, vezes;
    private static float marca;
    private static EventoFerrovia ev;

    static EventosTest()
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
        log.AppendLine($"eventostest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static EventoFerrovia Evento(EventoFerrovia.Tipo tipo) =>
        UnityEngine.Object.FindObjectsByType<EventoFerrovia>(FindObjectsSortMode.None).Where(e => e.tipo == tipo && !e.Resolvido).OrderBy(e => e.t).FirstOrDefault();

    private static Vector3 Chao(Vector3 p)
    {
        var ter = Terrain.activeTerrain;
        p.y = ter.SampleHeight(p) + ter.transform.position.y + 0.1f;
        return p;
    }

    private static void Perto(FirstPersonController fpc, EventoFerrovia e, float dist)
    {
        CamTest.Teleportar(fpc, Chao(e.transform.position - e.transform.forward * dist + e.transform.right * 1.5f));
    }

    private static void Folego()
    {
        var j = PlayerStats.Instance != null ? PlayerStats.Instance.Jogador : null;
        if (j != null) j.staminaAtual = j.staminaMax;
        if (PlayerStats.Instance != null) PlayerStats.Instance.DefinirFracoes(1f, 1f, 1f, 1f, 1f);
    }

    private static int Bichos(EventoFerrovia e, string especie, float raio) =>
        UnityEngine.Object.FindObjectsByType<Animal>(FindObjectsSortMode.None).Count(a => a.especie == especie && a.Vivo && Vector3.Distance(a.transform.position, e.transform.position) < raio);

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 240) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || PlayerStats.Instance == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 3f) break;
                log.AppendLine($"  eventos na cena: {EventoFerrovia.Todos.Count} ({string.Join(", ", EventoFerrovia.Todos.GroupBy(e => e.tipo).Select(g => $"{g.Key} {g.Count()}"))})");
                Check(EventoFerrovia.Todos.Count >= 12, "12 eventos nos trilhos");
                Check(EventoFerrovia.Todos.Any(e => e.tipo == EventoFerrovia.Tipo.Lobos), "tem evento de lobos");
                { int m = PlayerInventory.Instance.GetQuantity("machado"); if (m > 0) PlayerInventory.Instance.RemoveItem("machado", m); }
                ev = Evento(EventoFerrovia.Tipo.ArvoreCaida);
                Perto(fpc, ev, 4f);
                vezes = 0;
                etapa++; marca = t;
                break;

            // ---------------------------------------------------------- árvore arrastada
            case 1:
                if (t - marca < 0.9f) break;
                Folego();
                ev.Interagir();
                vezes++;
                marca = t;
                if (vezes == 3) { etapa = 2; }
                break;

            case 2:
                if (t - marca < 0.35f) break;
                CamTest.Foto("eventos_1_arvore_puxando");
                etapa = 3; marca = t;
                break;

            case 3:
                if (t - marca < 0.9f) break;
                if (!ev.Resolvido) { Folego(); ev.Interagir(); vezes++; marca = t; if (vezes > 20) { Check(false, "árvore resolvida"); etapa = 5; } break; }
                etapa = 4; marca = t;
                break;

            case 4:
                if (t - marca < 1.8f) break;
                {
                    float girado = (float)typeof(EventoFerrovia).GetField("girado", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(ev);
                    Transform arvore = null;
                    foreach (Transform c in ev.transform) if (c.name != "Zona sem Arvores" && c.GetComponentInChildren<Renderer>() != null) arvore = c;
                    Check(ev.Resolvido && vezes == ev.vezesSemFerramenta, $"árvore arrastada em {vezes} puxões");
                    Check(arvore != null && arvore.gameObject.activeInHierarchy, "a árvore continua na cena (não some)");
                    Check(Mathf.Abs(girado - ev.giroDaArvore) < 0.5f, $"girou para fora da linha ({girado:0}°)");
                    Check(!ev.GetComponent<BoxCollider>().enabled, "o bloqueio da árvore foi desligado");
                    if (arvore != null)
                    {
                        // a parte mais perto da linha (copa ou tronco) tem que ficar fora dos trilhos
                        float maisPerto = float.MaxValue;
                        foreach (var r in arvore.GetComponentsInChildren<Renderer>())
                        {
                            float lat = Mathf.Abs(Vector3.Dot(r.bounds.center - ev.transform.position, ev.transform.right));
                            float meia = Mathf.Abs(Vector3.Dot(r.bounds.extents, new Vector3(Mathf.Abs(ev.transform.right.x), 0f, Mathf.Abs(ev.transform.right.z))));
                            maisPerto = Mathf.Min(maisPerto, lat - meia);
                        }
                        Check(maisPerto > 1.4f, $"a árvore ficou fora dos trilhos (beira a {maisPerto:0.0} m do meio da linha)");
                    }
                    CamTest.Foto("eventos_2_arvore_fora");
                }
                ev = Evento(EventoFerrovia.Tipo.Pedras);
                Perto(fpc, ev, 4f);
                vezes = 0;
                etapa = 5; marca = t;
                break;

            // ---------------------------------------------------------- pedras
            case 5:
                if (ev == null || ev.tipo != EventoFerrovia.Tipo.Pedras) { ev = Evento(EventoFerrovia.Tipo.Pedras); Perto(fpc, ev, 4f); vezes = 0; }
                if (t - marca < 1.0f) break;
                if (!ev.Resolvido) { Folego(); ev.Interagir(); vezes++; marca = t; if (vezes == 2) { etapa = 6; } break; }
                etapa = 7; marca = t;
                break;

            case 6:
                if (t - marca < 0.35f) break;
                CamTest.Foto("eventos_3_pedra_voando");
                etapa = 5; marca = t;
                break;

            case 7:
                if (t - marca < 1.5f) break;
                {
                    int fora = 0, ativas = 0;
                    foreach (var p in ev.partes)
                    {
                        if (p == null) continue;
                        if (p.gameObject.activeInHierarchy) ativas++;
                        if (Mathf.Abs(Vector3.Dot(p.position - ev.transform.position, ev.transform.right)) > 2.4f) fora++;
                    }
                    Check(ev.Resolvido, $"pedras resolvidas ({vezes} vezes, {ev.partes.Length} pedras)");
                    Check(ativas == ev.partes.Length, "as pedras ficam no chão (não somem)");
                    Check(fora == ev.partes.Length, $"todas fora da linha ({fora}/{ev.partes.Length})");
                    CamTest.Foto("eventos_4_pedras_fora");
                }
                ev = Evento(EventoFerrovia.Tipo.Animais);
                Perto(fpc, ev, 25f);
                etapa = 8; marca = t;
                break;

            // ---------------------------------------------------------- cervos
            case 8:
                if (t - marca < 2.5f) break;
                {
                    int n = Bichos(ev, "cervo", 12f);
                    Check(n >= 3, $"cervos parados na linha ({n})");
                    CamTest.Foto("eventos_5_cervos");
                    ev.Interagir(); // barulho
                }
                etapa = 9; marca = t;
                break;

            case 9:
                if (!ev.Resolvido && t - marca < 15f) break;
                Check(ev.Resolvido, $"cervos espantados ({t - marca:0.0}s)");
                ev = Evento(EventoFerrovia.Tipo.Lobos);
                Perto(fpc, ev, 45f); // longe o bastante para eles não verem
                etapa = 10; marca = t;
                break;

            // ---------------------------------------------------------- lobos
            case 10:
                if (t - marca < 2.5f) break;
                {
                    int n = Bichos(ev, "lobo", 15f);
                    Check(n >= 3, $"lobos na linha ({n})");
                    Check(!ev.Disponivel, "lobo não tem E para espantar");
                    var cam = new GameObject("cam").AddComponent<Camera>(); cam.fieldOfView = 50f;
                    cam.transform.position = ev.transform.position + new Vector3(6f, 4f, -6f); cam.transform.LookAt(ev.transform.position + Vector3.up * 0.5f);
                    CamTest.Foto("eventos_6_lobos", cam);
                    UnityEngine.Object.DestroyImmediate(cam.gameObject);
                    foreach (var a in UnityEngine.Object.FindObjectsByType<Animal>(FindObjectsSortMode.None).Where(a => a.especie == "lobo" && Vector3.Distance(a.transform.position, ev.transform.position) < 15f))
                        a.Atingir(9999f, fpc.transform.position, "rifle");
                }
                etapa = 11; marca = t;
                break;

            case 11:
                if (!ev.Resolvido && t - marca < 5f) break;
                Check(ev.Resolvido, "lobos mortos: linha livre");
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
