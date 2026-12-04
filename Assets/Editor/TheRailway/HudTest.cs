using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Teste da interface (comando "hudtest"): na CenaPrincipal em Play, desenha todos os canvases do HUD numa
/// imagem em várias resoluções (1920x1080, 1366x768, 1280x720, 2560x1080, 1280x1024) e aponta o que sai da
/// tela e o que fica em cima de outra coisa (blocos diferentes do HUD se cruzando, texto vazando da caixa).
/// Fotos hud_[resolução].png. Relatório: Temp/TheRailway/hudtest.txt.
/// </summary>
[InitializeOnLoad]
public static class HudTest
{
    private const string Key = "TheRailway.HudTest";
    private const string Relatorio = "Temp/TheRailway/hudtest.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas, idx;
    private static float marca;
    private static readonly Vector2Int[] resolucoes = { new Vector2Int(1920, 1080), new Vector2Int(1366, 768), new Vector2Int(1280, 720), new Vector2Int(2560, 1080), new Vector2Int(1280, 1024) };

    static HudTest()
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
        etapa = 0; falhas = 0; idx = 0; marca = 0f;
        log.Clear();
        log.AppendLine($"hudtest ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static Camera camHud;
    private static RenderTexture rt;
    private static List<(Canvas c, RenderMode modo, Camera cam, float dist)> trocados = new List<(Canvas, RenderMode, Camera, float)>();

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 120) { log.AppendLine("TEMPO ESGOTADO"); Fim(); return; }
        if (LoadingScreen.IsLoading) return;

        switch (etapa)
        {
            case 0:
                if (marca == 0f) { marca = t; return; }
                if (t - marca < 6f) return;
                // umas coisas na tela, como num jogo normal: arma na mão e um aviso
                Narrador.Falar("Teste do HUD: uma fala comprida para ver se a legenda cabe e não fica em cima de nada.");
                etapa = 1; marca = t;
                return;

            case 1: // monta a resolução idx
            {
                if (idx >= resolucoes.Length) { Fim(); return; }
                var r = resolucoes[idx];
                if (camHud == null)
                {
                    camHud = new GameObject("cam hud").AddComponent<Camera>();
                    camHud.clearFlags = CameraClearFlags.SolidColor; camHud.backgroundColor = new Color(0.16f, 0.18f, 0.16f, 1f);
                    camHud.cullingMask = 1 << 5; camHud.orthographic = true; camHud.depth = -100;
                }
                if (rt != null) rt.Release();
                rt = new RenderTexture(r.x, r.y, 24);
                camHud.targetTexture = rt;
                trocados.Clear();
                foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay))
                {
                    trocados.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                    c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = camHud; c.planeDistance = 1f + c.sortingOrder * 0.0001f;
                    foreach (var tr in c.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = 5;
                }
                etapa = 2; marca = t;
                return;
            }

            case 2:
            {
                if (t - marca < 0.6f) return;
                Canvas.ForceUpdateCanvases();
                camHud.Render();
                var r = resolucoes[idx];
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(r.x, r.y, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, r.x, r.y), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes($"Temp/TheRailway/hud_{r.x}x{r.y}.png", tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                Medir(r);
                foreach (var (c, modo, cam, dist) in trocados) if (c != null) { c.renderMode = modo; c.worldCamera = cam; c.planeDistance = dist; }
                idx++; etapa = 1;
                return;
            }
        }
    }

    // caixa do elemento em pixels da imagem
    private static Rect Caixa(RectTransform rtr, Vector2Int res)
    {
        var w = new Vector3[4]; rtr.GetWorldCorners(w);
        Vector2 a = camHud.WorldToScreenPoint(w[0]), b = camHud.WorldToScreenPoint(w[2]);
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    private static void Medir(Vector2Int res)
    {
        log.AppendLine($"== {res.x}x{res.y} ==");
        var tela = new Rect(0, 0, res.x, res.y);
        // blocos: filhos diretos de cada canvas raiz, visíveis
        var blocos = new List<(string nome, Rect r, Canvas c)>();
        foreach (var (c, _, _, _) in trocados)
        {
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            var grupo = c.GetComponent<CanvasGroup>();
            if (grupo != null && grupo.alpha < 0.05f) continue;
            if (c.name.StartsWith("Efeitos de Estado")) continue;
            foreach (RectTransform filho in c.transform)
            {
                if (!filho.gameObject.activeInHierarchy) continue;
                var gs = filho.GetComponentsInChildren<Graphic>().Where(g => g.enabled && g.color.a > 0.05f && (!(g is TMP_Text tx) || !string.IsNullOrWhiteSpace(tx.text))).ToList();
                if (gs.Count == 0) continue;
                var cg = filho.GetComponentInParent<CanvasGroup>();
                if (cg != null && cg.alpha < 0.05f) continue;
                Rect u = Caixa(gs[0].rectTransform, res);
                foreach (var g in gs)
                {
                    var rr = Caixa(g.rectTransform, res);
                    // texto: a caixa do que está escrito, não do retângulo
                    if (g is TMP_Text tx && tx.textBounds.size.sqrMagnitude > 0f)
                    {
                        var tb = tx.textBounds;
                        Vector2 a = camHud.WorldToScreenPoint(tx.transform.TransformPoint(tb.min)), b = camHud.WorldToScreenPoint(tx.transform.TransformPoint(tb.max));
                        rr = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                        var caixa = Caixa(tx.rectTransform, res);
                        if (tx.overflowMode == TextOverflowModes.Overflow && (rr.xMax > caixa.xMax + 6 || rr.yMin < caixa.yMin - 6))
                            log.AppendLine($"    aviso: texto vaza da caixa em {c.name}/{Caminho(tx.transform, c.transform)} \"{Curto(tx.text)}\"");
                    }
                    if (rr.width < 1 || rr.height < 1) continue;
                    // dentro de máscara: só conta o que a máscara deixa aparecer
                    var corte = g.transform.parent != null ? g.transform.parent.GetComponentInParent<Mask>() as Component ?? g.transform.parent.GetComponentInParent<RectMask2D>() : null;
                    if (corte != null)
                    {
                        var m = Caixa((RectTransform)corte.transform, res);
                        rr = Rect.MinMaxRect(Mathf.Max(rr.xMin, m.xMin), Mathf.Max(rr.yMin, m.yMin), Mathf.Min(rr.xMax, m.xMax), Mathf.Min(rr.yMax, m.yMax));
                        if (rr.width < 1 || rr.height < 1) continue;
                    }
                    // imagem com borda transparente (as artes do pixilart): a parte desenhada fica dentro
                    if (g is Image im && im.sprite != null && g.name == "Moldura") continue;
                    u = Rect.MinMaxRect(Mathf.Min(u.xMin, rr.xMin), Mathf.Min(u.yMin, rr.yMin), Mathf.Max(u.xMax, rr.xMax), Mathf.Max(u.yMax, rr.yMax));
                    bool fora = rr.xMin < -2 || rr.yMin < -2 || rr.xMax > res.x + 2 || rr.yMax > res.y + 2;
                    // fundo de tela cheia (vinheta, escurecer) não conta
                    if (fora && !(rr.width >= res.x * 0.95f && rr.height >= res.y * 0.95f))
                        Check(false, $"sai da tela: {c.name}/{Caminho(g.transform, c.transform)} ({rr.xMin:0},{rr.yMin:0})-({rr.xMax:0},{rr.yMax:0}){(g is TMP_Text t2 ? " \"" + Curto(t2.text) + "\"" : "")}");
                }
                if (u.width >= res.x * 0.95f && u.height >= res.y * 0.95f) continue; // painel de tela cheia (fechado/fundo)
                blocos.Add(($"{c.name}/{filho.name}", u, c));
            }
        }
        foreach (var b in blocos) log.AppendLine($"    bloco {b.nome}: ({b.r.xMin:0},{b.r.yMin:0})-({b.r.xMax:0},{b.r.yMax:0})");
        for (int i = 0; i < blocos.Count; i++)
            for (int j = i + 1; j < blocos.Count; j++)
            {
                var a = blocos[i].r; var b = blocos[j].r;
                var x = Rect.MinMaxRect(Mathf.Max(a.xMin, b.xMin), Mathf.Max(a.yMin, b.yMin), Mathf.Min(a.xMax, b.xMax), Mathf.Min(a.yMax, b.yMax));
                if (x.width > 8 && x.height > 8)
                    Check(false, $"em cima um do outro: {blocos[i].nome} x {blocos[j].nome} ({x.width:0}x{x.height:0} px)");
            }
    }

    private static string Curto(string s) { s = System.Text.RegularExpressions.Regex.Replace(s ?? "", "<.*?>", "").Replace("\n", " "); return s.Length > 40 ? s.Substring(0, 40) + "..." : s; }

    private static string Caminho(Transform t, Transform raiz)
    {
        var partes = new List<string>();
        for (var x = t; x != null && x != raiz; x = x.parent) partes.Insert(0, x.name);
        return string.Join("/", partes);
    }

    private static void Fim()
    {
        if (camHud != null) UnityEngine.Object.Destroy(camHud.gameObject);
        if (rt != null) rt.Release();
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
