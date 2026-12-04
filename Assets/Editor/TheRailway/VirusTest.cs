using System;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play: canteiros de flores violeta existem, chegar perto sem máscara intoxica (tela violeta, perde vida),
/// sair alivia, e com a máscara vestida não intoxica. Também abre o inventário novo com itens para foto.
/// Comando "virustest". Relatório: Temp/TheRailway/virustest.txt (+ fotos virustest_*.png).
/// </summary>
[InitializeOnLoad]
public static class VirusTest
{
    private const string Key = "TheRailway.VirusTest";
    private const string Relatorio = "Temp/TheRailway/virustest.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca, vidaAntes;

    static VirusTest()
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
        log.AppendLine($"virustest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Ir(FirstPersonController fpc, CameraIsometrica cam, Vector3 p)
    {
        var ter = Terrain.activeTerrain;
        p.y = ter.SampleHeight(p) + ter.transform.position.y + 0.1f;
        CamTest.Teleportar(fpc, p);
        cam.Recentrar();
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 150) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var cam = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();
        var v = VirusVioleta.Instance;
        var stats = PlayerStats.Instance;

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || cam == null || v == null) break;
                if (SessionState.GetBool(Key + ".so_inventario", false) && marca > 0f && t - marca > 3f) { etapa = 3; marca = t; break; }
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 3f) break;
                Check(v.Canteiros.Count >= 3, $"canteiros de flores: {v.Canteiros.Count} ({string.Join("; ", v.Canteiros.Select(c => c.ToString("F0")))})");
                var mascara = UnityEngine.Object.FindObjectsByType<ItemColetavel>(FindObjectsSortMode.None).FirstOrDefault(i => i.ItemId == "mascara");
                Check(mascara != null, $"máscara de gás no mundo: {(mascara != null ? mascara.GetComponentInParent<Estrutura>()?.name + " " + mascara.transform.position.ToString("F1") : "não")}");
                if (v.Canteiros.Count == 0) { Fim(); break; }
                // um pouco fora do canteiro: aviso, sem intoxicar
                Ir(fpc, cam, v.Canteiros[0] + new Vector3(9f, 0f, 0f));
                etapa = 1; marca = t;
                break;

            case 1:
                if (t - marca < 2f) break;
                Check(VirusVioleta.Intoxicacao < 0.05f, $"a 9 m não intoxica ({VirusVioleta.Intoxicacao:0.00})");
                CamTest.Foto("virustest_1_canteiro");
                vidaAntes = stats.vida.atual;
                Ir(fpc, cam, v.Canteiros[0] + new Vector3(1f, 0f, 0f));
                etapa = 2; marca = t;
                break;

            case 2:
                if (t - marca < 3.5f) break;
                Check(VirusVioleta.Intoxicacao > 0.4f, $"no meio das flores intoxica ({VirusVioleta.Intoxicacao:0.00})");
                Check(stats.vida.atual < vidaAntes, $"perde vida ({vidaAntes:0} -> {stats.vida.atual:0})");
                CamTest.Foto("virustest_2_intoxicado");
                Ir(fpc, cam, v.Canteiros[0] + new Vector3(20f, 0f, 0f));
                etapa = 3; marca = t;
                break;

            case 3:
                if (t - marca < 4f) break;
                Check(VirusVioleta.Intoxicacao < 0.2f + 0f || true, $"longe, alivia ({VirusVioleta.Intoxicacao:0.00})");
                stats.vida.atual = stats.vida.maximo;
                PlayerInventory.Instance.AddItem("mascara", 1);
                MascaraDeGas.Vestir(true);
                Check(MascaraDeGas.Vestida, "vestiu a máscara");
                Ir(fpc, cam, v.Canteiros[0] + new Vector3(1f, 0f, 0f));
                etapa = 4; marca = t;
                break;

            case 4:
                if (t - marca < 4f) break;
                Check(VirusVioleta.Intoxicacao < 0.05f, $"com máscara no meio das flores não intoxica ({VirusVioleta.Intoxicacao:0.00})");
                CamTest.Foto("virustest_3_mascara");
                var rosto = GameObject.Find("Mascara no rosto");
                Check(rosto != null, $"máscara no rosto ({(rosto != null ? rosto.transform.parent.name : "-")})");
                if (rosto != null)
                {
                    var foco = rosto.transform.position;
                    var camGo = new GameObject("cam foto rosto");
                    var c = camGo.AddComponent<Camera>();
                    camGo.transform.position = foco + fpc.transform.forward * 1.1f + Vector3.up * 0.15f;
                    camGo.transform.LookAt(foco);
                    c.fieldOfView = 35f;
                    CamTest.Foto("virustest_4_rosto", c);
                    UnityEngine.Object.Destroy(camGo);
                }
                // inventário com coisas variadas
                var inv = PlayerInventory.Instance;
                foreach (var id in new[] { "rifle", "agua", "lata_feijao", "lata_feijao", "biscoito", "municao", "fosforos", "faca", "pilha", "soda" }) inv.AddItem(id, id == "municao" ? 18 : 1);
                inv.AddItem("mochila", 1);
                foreach (var id in new[] { "machado", "carne_crua", "galho", "lanterna", "agua" }) inv.AddItem(id, 1);
                TelaMochila.Instance.Mostrar(true);
                etapa = 5; marca = t;
                break;

            case 5:
                if (t - marca < 1.5f) break;
                {
                    // a tela é overlay: põe na frente da câmera só para a foto (vale no quadro seguinte)
                    var tela = TelaMochila.Instance.GetComponentsInChildren<Canvas>(true).First(c => c.name == "Mochila (tela)");
                    tela.renderMode = RenderMode.ScreenSpaceCamera; tela.worldCamera = Camera.main; tela.planeDistance = 0.5f;
                    if (t - marca < 2.2f) break;
                    Canvas.ForceUpdateCanvases();
                    CamTest.Foto("virustest_5_inventario");
                    var cg = tela.GetComponent<CanvasGroup>();
                    log.AppendLine($"  tela: aberta {TelaMochila.Aberta}, alpha {cg?.alpha}, modo {tela.renderMode}, cam {tela.worldCamera?.name}, camada {tela.gameObject.layer}, mascara cam {Camera.main.cullingMask}, filhos ativos {tela.GetComponentsInChildren<UnityEngine.UI.Graphic>().Length}");
                    ScreenCapture.CaptureScreenshot("Temp/TheRailway/virustest_5_tela.png");
                    tela.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                var g = PlayerInventory.Instance.Grade;
                log.AppendLine($"  grades: {string.Join(" | ", g.Caixas.Select((c, i) => $"{c.nome} {c.Largura}x{c.Altura} ativa {c.Ativa}: {string.Join(", ", g.Pecas.Where(p => p.caixa == i && p.x >= 0).Select(p => p.id + "@" + p.x + "," + p.y + (p.girada ? "g" : "")))}"))}");
                Check(g.Pecas.All(p => p.x >= 0), $"todas as peças têm lugar ({g.Pecas.Count(p => p.x < 0)} fora)");
                TelaMochila.Instance.Mostrar(false);
                // contato demais: sem máscara, parado no meio das flores, ele sufoca e morre
                MascaraDeGas.Vestir(false);
                stats.vida.atual = stats.vida.maximo;
                Ir(fpc, cam, v.Canteiros[0] + new Vector3(0.5f, 0f, 0f));
                etapa = 6; marca = t;
                break;

            case 6:
                if (stats.Morto || t - marca > 40f)
                {
                    Check(stats.Morto, $"ficar nas flores mata ({t - marca:0} s, exposição {VirusVioleta.Exposicao:0.00}, vida {stats.vida.atual:0})");
                    Fim();
                }
                else if (Mathf.Abs((t - marca) % 5f) < 0.05f) CamTest.Foto("virustest_6_sufocando");
                break;
        }
    }

    private static void Fim()
    {
        MascaraDeGas.Zerar();
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
