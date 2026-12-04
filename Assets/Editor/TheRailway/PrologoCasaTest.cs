using System;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play do prólogo isométrico: a casa da estação abre (portas com E), dá para entrar e a chave do
/// escritório está lá dentro e se pega com o mouse. Comando "prologocasa". Relatório: Temp/TheRailway/prologocasa.txt.
/// </summary>
[InitializeOnLoad]
public static class PrologoCasaTest
{
    private const string Key = "TheRailway.PrologoCasaTest";
    private const string Relatorio = "Temp/TheRailway/prologocasa.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca;
    private static PortaAutomatica porta;
    private static ItemColetavel chave;

    static PrologoCasaTest()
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
        EditorSceneManager.OpenScene(PrologoBuilder.ScenePath, OpenSceneMode.Single);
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
        log.AppendLine($"prologocasa iniciado ({DateTime.Now:HH:mm:ss})");
        CameraIsometrica.SemOlharAdiante = true;
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static Vector3 Chao(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var h, 4f, ~0, QueryTriggerInteraction.Ignore)) return h.point + Vector3.up * 0.05f;
        return p;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 120) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var cam = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 2.5f) break;
                Check(cam != null && ModoCamera.Instance != null && ModoCamera.Instance.Isometrico, "prólogo na isométrica");
                Check(Camera.main.orthographic, "câmera ortográfica como na viagem");
                CamTest.Foto("prologocasa_0_inicio");
                {
                    var casa = GameObject.Find("Casa da Estacao/Casa da Estacao");
                    var est = casa != null ? casa.GetComponent<Estrutura>() : null;
                    Check(est != null && est.pisos.Length > 0, "casa da estação é uma estrutura com piso");
                    if (casa == null) { Fim(); break; }
                    var b = casa.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
                    log.AppendLine($"  casa: centro {b.center:F1} tamanho {b.size:F1}, piso {(est != null && est.pisos.Length > 0 ? est.pisos[0].bounds.ToString() : "-")}");
                    foreach (var p in casa.GetComponentsInChildren<PortaAutomatica>())
                        log.AppendLine($"  porta {p.name}: {p.GetComponent<Renderer>().bounds.size:F2} em {p.GetComponent<Renderer>().bounds.center:F1}");
                    Planta(casa.transform, b);
                    chave = UnityEngine.Object.FindObjectsByType<ItemColetavel>(FindObjectsSortMode.None).FirstOrDefault(i => i.ItemId == "alavanca");
                    Check(chave != null, "a alavanca do regulador está na casa");
                    // a porta de fora mais perto da plataforma (a que fica mais longe do centro da casa e perto do jogador)
                    // a porta da frente: a que tem o chão de fora logo do lado
                    Vector3 fora = Vector3.zero;
                    foreach (var pa in casa.GetComponentsInChildren<PortaAutomatica>())
                    {
                        var pb = pa.GetComponent<Renderer>().bounds;
                        Vector3 n = pb.size.x < pb.size.z ? Vector3.right : Vector3.forward;
                        foreach (var lado in new[] { n, -n })
                            if (Physics.Raycast(pb.center + lado * 1.0f + Vector3.up * 2f, Vector3.down, out var hf, 6f, ~0, QueryTriggerInteraction.Ignore) && !est.pisos.Contains(hf.collider) && hf.point.y < est.pisos[0].bounds.max.y - 0.1f)
                            { porta = pa; fora = lado; }
                    }
                    if (porta == null) { Check(false, "casa tem porta da frente"); Fim(); break; }
                    log.AppendLine($"  porta da frente: {porta.name}");
                    var pc = porta.GetComponent<Renderer>().bounds.center;
                    CamTest.Teleportar(fpc, Chao(pc + fora * 1.2f));
                    cam.Recentrar();
                }
                etapa = 1; marca = t;
                break;

            case 1:
                if (t - marca < 1.3f) break;
                {
                    var c = porta.GetComponent<Renderer>().bounds.center;
                    Vector3 tela = Camera.main.WorldToScreenPoint(c);
                    PainelDoItem.MouseTeste = new Vector2(tela.x, tela.y);
                    if (t - marca < 1.6f) break;
                    var at = PlayerInteractor.Atual;
                    Check(at == porta, $"mouse na porta da casa: {(at != null ? at.name + " " + at.Texto : "nada")}");
                    CamTest.Foto("prologocasa_1_porta");
                    porta.Interagir();
                    PainelDoItem.MouseTeste = null;
                }
                etapa = 2; marca = t;
                break;

            case 2:
                if (t - marca < 1.3f) break;
                Check(porta.Aberta, "porta da casa abriu");
                {
                    // entra andando pela porta: teleporta para dentro, perto da chave
                    var k = chave.GetComponentInChildren<Collider>().bounds.center;
                    Vector3 melhor = Vector3.positiveInfinity;
                    for (int a = 0; a < 16 && float.IsInfinity(melhor.x); a++)
                    {
                        float ang = a * 22.5f * Mathf.Deg2Rad;
                        var p = Chao(k + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 1.1f);
                        if (Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        melhor = p;
                    }
                    Check(!float.IsInfinity(melhor.x), "tem lugar para ficar perto da alavanca");
                    if (float.IsInfinity(melhor.x)) { Fim(); break; }
                    CamTest.Teleportar(fpc, melhor);
                    cam.Recentrar();
                }
                etapa = 3; marca = t;
                break;

            case 3:
                if (t - marca < 1.5f) break;
                {
                    Vector3 tela = Camera.main.WorldToScreenPoint(chave.GetComponentInChildren<Collider>().bounds.center);
                    PainelDoItem.MouseTeste = new Vector2(tela.x, tela.y);
                    if (t - marca < 1.8f) break;
                    Check(Estrutura.AlgumaComJogador, "dentro da casa conta como dentro da estrutura");
                    var at = PlayerInteractor.Atual;
                    Check(at == chave, $"mouse na alavanca: {(at != null ? at.name + " " + at.Texto : "nada")} (longe: {(PlayerInteractor.Longe != null ? PlayerInteractor.Longe.name : "-")})");
                    CamTest.Foto("prologocasa_2_dentro");
                    chave.Interagir();
                    Check(PlayerInventory.Instance.GetQuantity("alavanca") == 1, "pegou a alavanca");
                    PainelDoItem.MouseTeste = null;
                }
                Fim();
                break;
        }
    }

    // mapa em texto: . anda, # parede/móvel, D porta, K chave, ~ fora do piso
    private static void Planta(Transform casa, Bounds b)
    {
        var portas = casa.GetComponentsInChildren<PortaAutomatica>().Select(p => p.GetComponent<Collider>()).ToList();
        var k = chave != null ? chave.transform.position : Vector3.positiveInfinity;
        float piso = b.min.y;
        for (float z = b.max.z + 1.5f; z > b.min.z - 1.5f; z -= 0.3f)
        {
            var linha = new StringBuilder("  ");
            for (float x = b.min.x - 1.5f; x < b.max.x + 1.5f; x += 0.3f)
            {
                var de = new Vector3(x, b.min.y + 2.0f, z);
                char ch = '~';
                if (Mathf.Abs(x - k.x) < 0.16f && Mathf.Abs(z - k.z) < 0.16f) ch = 'K';
                else if (portas.Any(pc => pc.bounds.Contains(new Vector3(x, pc.bounds.center.y, z)))) ch = 'D';
                else if (Physics.Raycast(de, Vector3.down, out var h, 4f, ~0, QueryTriggerInteraction.Ignore))
                {
                    bool livre = !Physics.CheckCapsule(h.point + Vector3.up * 0.45f, h.point + Vector3.up * 1.6f, 0.15f, ~0, QueryTriggerInteraction.Ignore);
                    ch = h.normal.y > 0.7f && livre ? (h.collider is TerrainCollider || h.point.y < b.min.y + 0.2f ? ',' : '.') : '#';
                }
                linha.Append(ch);
            }
            log.AppendLine(linha.ToString());
        }
        foreach (var amostra in new[] { b.center, b.center + new Vector3(2f, 0f, 2f), b.center + new Vector3(-2f, 0f, -2f) })
        {
            var de2 = new Vector3(amostra.x, b.min.y + 2.0f, amostra.z);
            foreach (var h in Physics.RaycastAll(de2, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                log.AppendLine($"  raio em {amostra.x:0.0},{amostra.z:0.0}: {h.collider.name} ({h.collider.GetType().Name}) y {h.point.y:0.00} normal {h.normal:F2}");
            var pe = new Vector3(amostra.x, 0.6f, amostra.z);
            foreach (var c2 in Physics.OverlapCapsule(pe + Vector3.up * 0.45f, pe + Vector3.up * 1.6f, 0.15f, ~0, QueryTriggerInteraction.Ignore))
                log.AppendLine($"    cápsula encosta em {c2.name} ({c2.GetType().Name}) {c2.bounds.size:F1}");
        }
        foreach (var r in casa.GetComponentsInChildren<Renderer>())
            log.AppendLine($"  peça {r.name} ({r.sharedMaterial?.name}) centro {r.bounds.center:F1} tam {r.bounds.size:F1}");
        // foto de cima, com a câmera abaixo do telhado
        var go = new GameObject("cam planta");
        var c = go.AddComponent<Camera>();
        c.orthographic = true; c.orthographicSize = Mathf.Max(b.extents.x, b.extents.z) + 1f;
        c.nearClipPlane = 0.01f; c.farClipPlane = 10f;
        go.transform.position = new Vector3(b.center.x, b.min.y + 2.3f, b.center.z);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        var luz = new GameObject("luz planta").AddComponent<Light>(); luz.type = LightType.Point; luz.range = 15f; luz.intensity = 6f; luz.transform.position = go.transform.position;
        CamTest.Foto("prologocasa_planta", c);
        UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(luz.gameObject);
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private static void Fim()
    {
        PainelDoItem.MouseTeste = null;
        CameraIsometrica.SemOlharAdiante = false;
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
