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
/// Teste em Play: o Cândido atrás de construções (casa vista de fora, o trem, um vagão tombado) não some:
/// as partes que tampam ficam semitransparentes com esmaecer, voltam ao normal quando ele sai, e andar
/// rente à quina não fica piscando. Comando "ocultartest". Relatório: Temp/TheRailway/ocultartest.txt.
/// </summary>
[InitializeOnLoad]
public static class OcultarTest
{
    private const string Key = "TheRailway.OcultarTest";
    private const string Relatorio = "Temp/TheRailway/ocultartest.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas, alvoIdx, passoVarredura;
    private static float marca;
    private static readonly List<(string nome, Transform t)> alvos = new List<(string, Transform)>();
    private static Vector3 atras, fora, varrerDe, varrerAte;
    private static Renderer[] rends;
    private static readonly Dictionary<Renderer, int> trocas = new Dictionary<Renderer, int>();
    private static readonly Dictionary<Renderer, bool> estado = new Dictionary<Renderer, bool>();

    static OcultarTest()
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
        etapa = 0; falhas = 0; marca = 0f; alvoIdx = 0;
        alvos.Clear();
        log.Clear();
        log.AppendLine($"ocultartest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static Vector3 NoChao(Vector3 p)
    {
        var ter = Terrain.activeTerrain;
        p.y = ter.SampleHeight(p) + ter.transform.position.y + 0.05f;
        return p;
    }

    private static bool Livre(Vector3 p) => !Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.6f, 0.32f, ~0, QueryTriggerInteraction.Ignore);

    private static Bounds Caixa(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>().Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 180) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var cam = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();
        var oc = UnityEngine.Object.FindFirstObjectByType<OcultarObstaculos>();

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || cam == null || oc == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 3f) break;
                var casa = UnityEngine.Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None).Where(e => e.GetComponentInParent<TrainInteraction>() == null).OrderBy(e => e.name).ToList();
                foreach (var n in new[] { "Casa da Curva", "Mercadinho", "Dom" }) { var e = casa.FirstOrDefault(x => x.name == n); if (e != null) alvos.Add((e.name, e.transform)); }
                var trem = UnityEngine.Object.FindFirstObjectByType<TrainInteraction>();
                if (trem != null) alvos.Add(("trem", trem.transform.root));
                var vag = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == "Vagao Tombado 1");
                if (vag != null) alvos.Add((vag.name, vag));
                log.AppendLine($"  alvos: {string.Join(", ", alvos.Select(a => a.nome))}");
                etapa = 1;
                break;

            case 1:
            {
                // atrás do alvo: a câmera é ortográfica (raios paralelos); segue o raio que passa pelo meio da
                // maior peça até o chão do outro lado: ali o Cândido fica escondido por ela
                if (alvoIdx >= alvos.Count) { etapa = 10; break; }
                var (nome, tr) = alvos[alvoIdx];
                var b = Caixa(tr);
                Vector3 olhar = Camera.main.transform.forward;
                Vector3 frente = olhar; frente.y = 0f; frente.Normalize();
                Vector3 lado = Vector3.Cross(Vector3.up, frente);
                // peças altas (paredes, lona, vagão), da maior para a menor; o ponto atrás tem que ficar do lado de fora
                var pecas = tr.GetComponentsInChildren<Renderer>().Where(r => (r is MeshRenderer || r is SkinnedMeshRenderer) && r.bounds.size.y > 1.6f)
                    .OrderByDescending(r => r.bounds.size.x * r.bounds.size.y * r.bounds.size.z).Select(r => r.bounds).ToList();
                Bounds maior = pecas.Count > 0 ? pecas[0] : b;
                atras = Vector3.zero;
                foreach (var peca in pecas)
                {
                    Vector3 meioPeca = peca.center + Vector3.up * peca.extents.y * 0.2f;
                    float chao = NoChao(meioPeca).y;
                    Vector3 baseRaio = meioPeca + olhar * ((chao + 1.1f - meioPeca.y) / olhar.y);
                    for (float d = 0f; d < 3f && atras == Vector3.zero; d += 0.25f)
                        foreach (float l in new[] { 0f, 0.5f, -0.5f, 1f, -1f })
                        {
                            var q = NoChao(baseRaio + frente * d + lado * l);
                            var bb = b; bb.Expand(new Vector3(0.6f, 100f, 0.6f));
                            if (tr.GetComponent<Estrutura>() != null && bb.Contains(q)) continue; // dentro da casa: o corte cuida
                            if (Livre(q)) { atras = q; break; }
                        }
                    if (atras != Vector3.zero) { maior = peca; break; }
                }
                if (atras == Vector3.zero) { log.AppendLine($"  {nome}: sem lugar livre atrás"); alvoIdx++; break; }
                float meio = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(frente.x), 0f, Mathf.Abs(frente.z))));
                // longe dele, de frente para a câmera (nada na frente)
                fora = NoChao(b.center - frente * (meio + 8f));
                // varredura rente à quina: da sombra até fora dela, pelo lado da peça
                float largura = Mathf.Abs(Vector3.Dot(maior.extents, new Vector3(Mathf.Abs(lado.x), 0f, Mathf.Abs(lado.z))));
                varrerDe = NoChao(atras);
                varrerAte = NoChao(atras + lado * (largura + 2.5f));
                CamTest.Teleportar(fpc, atras);
                cam.Recentrar();
                rends = tr.GetComponentsInChildren<Renderer>();
                log.AppendLine($"== {nome}: Cândido atrás em {atras:F1} ==");
                etapa = 2; marca = t;
                break;
            }

            case 2:
            {
                if (t - marca < 0.08f) break;
                // logo no começo: ainda esmaecendo (não pula direto)
                float minimo = rends.Select(r => oc.AlfaDe(r)).DefaultIfEmpty(1f).Min();
                log.AppendLine($"  0,08 s depois: alfa mínimo {minimo:0.00}");
                etapa = 3; marca = t;
                break;
            }

            case 3:
            {
                if (t - marca < 0.8f) break;
                var (nome, _) = alvos[alvoIdx];
                var transp = rends.Where(r => oc.AlfaDe(r) < 0.99f).ToList();
                float minimo = transp.Select(r => oc.AlfaDe(r)).DefaultIfEmpty(1f).Min();
                Check(transp.Count > 0 && minimo < 0.5f && minimo > 0.05f, $"{nome}: tampa o Cândido e fica semitransparente ({transp.Count} de {rends.Length} partes, alfa {minimo:0.00})");
                Check(transp.Count < rends.Length || rends.Length <= 2, $"{nome}: só as partes que tampam ({transp.Count}/{rends.Length})");
                var cols = alvos[alvoIdx].t.GetComponentsInChildren<Collider>().Count(c => c.enabled);
                Check(cols > 0, $"{nome}: colisores continuam ligados ({cols})");
                CamTest.Foto($"ocultartest_{alvoIdx + 1}_atras");
                // varre rente à quina, um pouco a cada quadro
                trocas.Clear(); estado.Clear();
                foreach (var r in rends) { estado[r] = oc.AlfaDe(r) < 0.99f; trocas[r] = 0; }
                passoVarredura = 0;
                etapa = 4; marca = t;
                break;
            }

            case 4:
            {
                // anda devagar (3,5 s) da sombra até fora dela, pela quina
                float k = Mathf.Clamp01((t - marca) / 3.5f);
                var p = NoChao(Vector3.Lerp(varrerDe, varrerAte, k));
                CamTest.Teleportar(fpc, p);
                foreach (var r in rends)
                {
                    bool agora = oc.AlfaDe(r) < 0.99f;
                    if (agora != estado[r]) { estado[r] = agora; trocas[r]++; }
                }
                if (k < 1f) break;
                var (nome, _) = alvos[alvoIdx];
                int pior = trocas.Values.DefaultIfEmpty(0).Max();
                Check(pior <= 2, $"{nome}: andando rente à quina não pisca (máx. {pior} trocas por parte)");
                CamTest.Teleportar(fpc, fora);
                cam.Recentrar();
                etapa = 5; marca = t;
                break;
            }

            case 5:
            {
                if (t - marca < 1.4f) break;
                var (nome, _) = alvos[alvoIdx];
                int restam = rends.Count(r => oc.AlfaDe(r) < 0.99f);
                bool originais = rends.All(r => r == null || r.sharedMaterials.All(m => m == null || !m.name.Contains("(transparente)")));
                Check(restam == 0 && originais, $"{nome}: longe, volta ao normal com os materiais originais ({restam} ainda transparentes)");
                alvoIdx++;
                etapa = 1;
                break;
            }

            case 10:
            {
                log.AppendLine($"  transparentes agora: {oc.QuantosTransparentes}");
                Fim();
                break;
            }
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
