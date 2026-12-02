using System;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play de como ficam os itens largados no chão: solta um de cada em leque na frente
/// do Cândido e fotografa pela câmera isométrica e de perto. Relatório: Temp/TheRailway/chaotest.txt.
/// </summary>
[InitializeOnLoad]
public static class ChaoTest
{
    private const string Key = "TheRailway.ChaoTest";
    private const string Relatorio = "Temp/TheRailway/chaotest.txt";
    private static readonly string[] Ids = { "agua", "lata_feijao", "soda", "carne_crua", "carne_passada", "galho", "municao", "fosforos", "pilha", "faca", "machado", "rifle" };

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa;
    private static float marca;

    static ChaoTest()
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
        etapa = 0; marca = 0f; falhas = 0;
        log.Clear();
        log.AppendLine($"chaotest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 90) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }

        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var armas = ArmasDoJogador.Instance;
        var dom = GameObject.Find("Dom");
        var inv = PlayerInventory.Instance;

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || armas == null || dom == null || inv == null || ModoCamera.Instance == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca > 3f) { etapa++; marca = t; }
                break;

            case 1:
                {
                    var en = dom.transform.Find("Entrada");
                    var de = dom.transform.Find("Dentro");
                    Vector3 fora = en.position + (en.position - de.position).normalized * 7f;
                    fora.y = Terrain.activeTerrain.SampleHeight(fora) + Terrain.activeTerrain.transform.position.y + 0.1f;
                    CamTest.Teleportar(fpc, fora);
                    float yaw0 = fpc.transform.eulerAngles.y;
                    for (int i = 0; i < Ids.Length; i++)
                    {
                        // leque de itens na frente do Cândido
                        fpc.transform.rotation = Quaternion.Euler(0f, yaw0 - 75f + 150f * i / (Ids.Length - 1), 0f);
                        armas.SoltarDaMochila(Ids[i], Ids[i] == "municao" ? 10 : 1);
                    }
                    fpc.transform.rotation = Quaternion.Euler(0f, yaw0, 0f);
                    foreach (var l in UnityEngine.Object.FindObjectsByType<LargadoNoChao>(FindObjectsSortMode.None).OrderBy(l => l.itemId))
                    {
                        var b = l.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, x) => { a.Encapsulate(x); return a; });
                        log.AppendLine($"  {l.itemId,-14} {l.name,-28} tamanho {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m");
                    }
                    etapa++; marca = t;
                }
                break;

            case 2:
                if (t - marca < 2f) break;
                ModoCamera.Instance.Definir(ModoCamera.Modo.Isometrico); // o painel com o mouse é da isométrica
                CamTest.Foto("chao_1_isometrica");
                // de perto, olhando de cima e de lado
                var go = new GameObject("Camera de Teste");
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 50f;
                var p = fpc.transform.position;
                go.transform.position = p + fpc.transform.forward * -0.6f + Vector3.up * 2.2f;
                go.transform.LookAt(p + fpc.transform.forward * 0.9f);
                CamTest.Foto("chao_2_perto", cam);
                var luz = new GameObject("Luz de Teste").AddComponent<Light>();
                luz.type = LightType.Point; luz.range = 6f; luz.intensity = 3f;
                luz.transform.position = p + Vector3.up * 2f + fpc.transform.forward * 0.6f;
                CamTest.Foto("chao_3_perto_com_luz", cam);
                UnityEngine.Object.DestroyImmediate(luz.gameObject);
                UnityEngine.Object.DestroyImmediate(go);
                log.AppendLine("  fotos: chao_1_isometrica, chao_2_perto, chao_3_perto_com_luz (luz só para a foto)");
                int comContorno = UnityEngine.Object.FindObjectsByType<LargadoNoChao>(FindObjectsSortMode.None).Count(l => l.GetComponent<DestaqueItem>() != null && l.GetComponent<DestaqueItem>().enabled);
                log.AppendLine($"  itens largados com contorno: {comContorno} de {Ids.Length}");
                centro = fpc.transform.position;
                Chegar(fpc, "agua");
                PainelDoItem.MouseTeste = new Vector2(5f, 5f);
                etapa++; marca = t;
                break;

            case 3: // perto da água, mouse longe: sem painel
            case 6: // perto do rifle, mouse longe
                if (t - marca < 1.5f) break;
                {
                    string id = etapa == 3 ? "agua" : "rifle";
                    log.AppendLine($"  -- perto de {id} (o [E] pega: {(PlayerInteractor.Atual as ItemColetavel)?.ItemId ?? "nada"})");
                    Check(Alfa() < 0.01f, $"sem o mouse em cima, sem painel (alfa {Alfa():0.00})");
                    var it = UnityEngine.Object.FindObjectsByType<LargadoNoChao>(FindObjectsSortMode.None).First(l => l.itemId == id);
                    var b = it.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, x) => { a.Encapsulate(x); return a; });
                    PainelDoItem.MouseTeste = Camera.main.WorldToScreenPoint(b.center);
                    etapa++; marca = t;
                }
                break;

            case 4:
            case 7:
                if (t - marca < 1f) break;
                {
                    string id = etapa == 4 ? "agua" : "rifle";
                    Check(Alfa() > 0.99f, $"mouse em cima do {id}: painel aparece (alfa {Alfa():0.00})");
                    var painel = GameObject.Find("Painel do Item");
                    foreach (var tx in painel.GetComponentsInChildren<TMPro.TMP_Text>())
                        log.AppendLine($"    {tx.name}: {tx.text.Replace("\n", " | ")}");
                    string nome = etapa == 4 ? "chao_4_painel_agua" : "chao_5_painel_rifle";
                    ScreenCapture.CaptureScreenshot(Path.GetFullPath($"Temp/TheRailway/{nome}.png"));
                    log.AppendLine($"  tela: {nome}.png");
                    PainelDoItem.MouseTeste = new Vector2(5f, 5f); // mouse sai de cima
                    etapa++; marca = t;
                }
                break;

            case 5:
            case 8:
                if (t - marca < 1f) break;
                Check(Alfa() < 0.01f, $"mouse saiu de cima: painel some (alfa {Alfa():0.00})");
                PainelDoItem.MouseTeste = null;
                if (etapa == 5) { Chegar(fpc, "rifle"); PainelDoItem.MouseTeste = new Vector2(5f, 5f); etapa++; marca = t; }
                else Fim();
                break;
        }
    }

    private static int falhas;

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static float Alfa()
    {
        var painel = GameObject.Find("Painel do Item");
        var grupo = painel != null ? painel.GetComponentInChildren<CanvasGroup>() : null;
        return grupo != null ? grupo.alpha : -1f;
    }

    private static Vector3 centro;

    // fica a 1,2 m do item, de frente para ele, do lado de fora do leque
    private static void Chegar(FirstPersonController fpc, string id)
    {
        var item = UnityEngine.Object.FindObjectsByType<LargadoNoChao>(FindObjectsSortMode.None).FirstOrDefault(l => l.itemId == id);
        if (item == null) return;
        Vector3 d = item.transform.position - centro; d.y = 0f;
        Vector3 dir = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward;
        Vector3 pos = item.transform.position + dir * 1.2f;
        pos.y = Terrain.activeTerrain.SampleHeight(pos) + Terrain.activeTerrain.transform.position.y + 0.1f;
        CamTest.Teleportar(fpc, pos);
        fpc.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
    }

    private static void Fim()
    {
        PainelDoItem.MouseTeste = null;
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
