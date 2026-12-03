using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play: dentro das casas, o mouse em cima de itens acha o item (telhado, forro e paredes
/// cortadas não tampam), o E pega, e as portas abrem e fecham com E (não sozinhas).
/// Comando "pegartest". Relatório: Temp/TheRailway/pegartest.txt (+ fotos pegartest_*.png).
/// </summary>
[InitializeOnLoad]
public static class PegarTest
{
    private const string Key = "TheRailway.PegarTest";
    private const string Relatorio = "Temp/TheRailway/pegartest.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas, idx;
    private static float marca;
    private static List<ItemColetavel> itens = new List<ItemColetavel>();
    private static List<PortaAutomatica> portas = new List<PortaAutomatica>();

    static PegarTest()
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
        etapa = 0; falhas = 0; marca = 0f; idx = 0;
        log.Clear();
        log.AppendLine($"pegartest iniciado ({DateTime.Now:HH:mm:ss})");
        CameraIsometrica.SemOlharAdiante = true;
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    // um ponto do chão perto da coisa, do lado de dentro da casa, sem nada sólido entre ele e a coisa
    private static Vector3 PertoDe(Vector3 alvo, Transform casa, float dist)
    {
        for (int k = 0; k < 16; k++)
        {
            float a = k * 22.5f * Mathf.Deg2Rad;
            Vector3 p = alvo + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * dist;
            if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var h, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (h.normal.y < 0.8f || !h.collider.transform.IsChildOf(casa)) continue;
            Vector3 pe = h.point + Vector3.up * 0.05f;
            if (Physics.CheckCapsule(pe + Vector3.up * 0.4f, pe + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
            Vector3 peito = pe + Vector3.up * 0.9f;
            Vector3 d = alvo - peito;
            var bloqueio = Physics.RaycastAll(peito, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore).Where(x => x.collider.bounds.max.y > peito.y && x.collider.GetComponentInParent<PortaAutomatica>() == null).ToList();
            if (bloqueio.Count > 0) continue;
            return pe;
        }
        return Vector3.positiveInfinity;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 160) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var cam = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || cam == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 3f) break;
                {
                    var rnd = new System.Random(3);
                    itens = UnityEngine.Object.FindObjectsByType<ItemColetavel>(FindObjectsSortMode.None)
                        .Where(i => i.GetComponentInParent<Estrutura>() != null && i.Disponivel)
                        .GroupBy(i => i.GetComponentInParent<Estrutura>().name).Select(g => g.OrderBy(_ => rnd.Next()).First())
                        .Take(6).ToList();
                    portas = UnityEngine.Object.FindObjectsByType<PortaAutomatica>(FindObjectsSortMode.None).Where(p => !p.trancada).OrderBy(_ => rnd.Next()).Take(3).ToList();
                    log.AppendLine($"  {itens.Count} itens e {portas.Count} portas para testar");
                    // portas não abrem sozinhas: o Cândido parado do lado de uma porta
                    var p0 = portas.FirstOrDefault();
                    if (p0 != null)
                    {
                        var casa = p0.GetComponentInParent<Estrutura>().transform;
                        var pe = PertoDe(p0.GetComponent<Renderer>().bounds.center, casa, 0.9f);
                        if (!float.IsInfinity(pe.x)) { CamTest.Teleportar(fpc, pe); cam.Recentrar(); }
                    }
                }
                etapa = 1; marca = t;
                break;

            case 1:
                if (t - marca < 2f) break;
                if (portas.Count > 0) Check(portas[0].Fechada, $"porta {portas[0].name} continua fechada com o Cândido do lado");
                etapa = 2; idx = 0; marca = t;
                break;

            case 2: // itens: põe o Cândido perto e o mouse em cima
                if (idx >= itens.Count) { etapa = 4; idx = 0; marca = t; break; }
                {
                    var it = itens[idx];
                    var casa = it.GetComponentInParent<Estrutura>().transform;
                    var centro = it.GetComponentInChildren<Collider>().bounds.center;
                    var pe = PertoDe(centro, casa, 1.0f);
                    if (float.IsInfinity(pe.x)) pe = PertoDe(centro, casa, 1.5f);
                    if (float.IsInfinity(pe.x)) { log.AppendLine($"  (sem lugar livre perto de {it.name} em {casa.name}, pulado)"); idx++; break; }
                    CamTest.Teleportar(fpc, pe);
                    cam.Recentrar();
                }
                etapa = 3; marca = t;
                break;

            case 3:
                if (t - marca < 1.3f) break;
                {
                    var it = itens[idx];
                    var c = Camera.main;
                    Vector3 tela = c.WorldToScreenPoint(it.GetComponentInChildren<Collider>().bounds.center);
                    PainelDoItem.MouseTeste = new Vector2(tela.x, tela.y);
                    if (t - marca < 1.6f) break; // um quadro com o mouse lá
                    var atual = PlayerInteractor.Atual;
                    string casa = it.GetComponentInParent<Estrutura>().name;
                    Check(atual == it, $"{casa}: mouse em cima de {it.name} acha o item (achou: {(atual != null ? atual.name : "nada")}, longe: {(PlayerInteractor.Longe != null ? PlayerInteractor.Longe.name : "-")})");
                    CamTest.Foto($"pegartest_{idx + 1}");
                    if (atual == it)
                    {
                        int antes = PlayerInventory.Instance.GetQuantity(it.ItemId);
                        it.Interagir();
                        Check(!it.gameObject.activeSelf && PlayerInventory.Instance.GetQuantity(it.ItemId) > antes, $"{casa}: E pegou {it.ItemId}");
                    }
                    PainelDoItem.MouseTeste = null;
                }
                idx++;
                etapa = 2; marca = t;
                break;

            case 4: // portas: mouse em cima, E abre, E fecha
                if (idx >= portas.Count) { Fim(); break; }
                {
                    var p = portas[idx];
                    var casa = p.GetComponentInParent<Estrutura>().transform;
                    var pe = PertoDe(p.GetComponent<Renderer>().bounds.center, casa, 1.1f);
                    if (float.IsInfinity(pe.x)) { log.AppendLine($"  (sem lugar livre perto da porta {p.name}, pulada)"); idx++; break; }
                    CamTest.Teleportar(fpc, pe);
                    cam.Recentrar();
                }
                etapa = 5; marca = t;
                break;

            case 5:
                if (t - marca < 1.3f) break;
                {
                    var p = portas[idx];
                    Vector3 tela = Camera.main.WorldToScreenPoint(p.GetComponent<Renderer>().bounds.center);
                    PainelDoItem.MouseTeste = new Vector2(tela.x, tela.y);
                    if (t - marca < 1.6f) break;
                    var atual = PlayerInteractor.Atual;
                    string casa = p.GetComponentInParent<Estrutura>().name;
                    Check(atual == p, $"{casa}: mouse na porta {p.name} acha a porta ({(atual != null ? atual.name + " " + atual.Texto : "nada")})");
                    p.Interagir();
                    PainelDoItem.MouseTeste = null;
                }
                etapa = 6; marca = t;
                break;

            case 6:
                if (t - marca < 1.2f) break;
                {
                    var p = portas[idx];
                    Check(p.Aberta, $"porta {p.name} abriu com E");
                    CamTest.Foto($"pegartest_porta_{idx + 1}");
                    Vector3 tela = Camera.main.WorldToScreenPoint(p.GetComponent<Renderer>().bounds.center);
                    PainelDoItem.MouseTeste = new Vector2(tela.x, tela.y);
                }
                etapa = 7; marca = t;
                break;

            case 7:
                if (t - marca < 0.4f) break;
                {
                    var p = portas[idx];
                    var atual = PlayerInteractor.Atual;
                    Check(atual is PortaAutomatica, $"porta {p.name} aberta: o mouse acha uma porta ({(atual != null ? atual.name : "nada")})");
                    p.Interagir();
                    PainelDoItem.MouseTeste = null;
                }
                etapa = 8; marca = t;
                break;

            case 8:
                if (t - marca < 1.2f) break;
                Check(portas[idx].Fechada, $"porta {portas[idx].name} fechou com E");
                idx++;
                etapa = 4; marca = t;
                break;
        }
    }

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
