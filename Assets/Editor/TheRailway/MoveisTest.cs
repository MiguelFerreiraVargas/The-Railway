using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Teste em Play: a colisão de cada móvel das casas está no próprio modelo e bate com ele; o E ainda acha a
/// pia e os móveis de vasculhar pela colisão nova; dentro das casas nada fica tampando o Cândido (o que fica
/// entre a câmera e ele some ou fica semitransparente). Comando "moveistest". Relatório: moveistest.txt.
/// </summary>
[InitializeOnLoad]
public static class MoveisTest
{
    private const string Key = "TheRailway.MoveisTest";
    private const string Relatorio = "Temp/TheRailway/moveistest.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas, ponto;
    private static float marca;
    private static readonly List<(string casa, Vector3 p)> pontos = new List<(string, Vector3)>();

    static MoveisTest()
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
        etapa = 0; falhas = 0; marca = 0f; ponto = 0;
        pontos.Clear();
        log.Clear();
        log.AppendLine($"moveistest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static Bounds Caixa(IEnumerable<Bounds> bs)
    {
        var l = bs.ToList();
        var b = l[0]; foreach (var x in l) b.Encapsulate(x);
        return b;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 150) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var cam = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();
        var oc = UnityEngine.Object.FindFirstObjectByType<OcultarObstaculos>();

        switch (etapa)
        {
            case 0:
            {
                if (LoadingScreen.IsLoading || fpc == null || cam == null || oc == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 3f) break;
                Physics.SyncTransforms();
                log.AppendLine($"== colisão dos móveis ({ColisoresDosMoveis.Arrumados} passados para o modelo ao carregar) ==");
                int total = 0, ruins = 0, raizComCaixa = 0;
                foreach (var est in UnityEngine.Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None))
                    foreach (Transform pasta in est.transform)
                    {
                        if (pasta.name != "Moveis" && pasta.name != "Do Lado de Fora") continue;
                        foreach (Transform m in pasta)
                        {
                            var rs = m.GetComponentsInChildren<Renderer>().Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToList();
                            var cs = m.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToList();
                            if (rs.Count == 0 || cs.Count == 0) continue;
                            total++;
                            if (m.GetComponents<BoxCollider>().Any(c => !c.isTrigger)) raizComCaixa++;
                            var br = Caixa(rs.Select(r => r.bounds));
                            var bc = Caixa(cs.Select(c => c.bounds));
                            float d = Vector3.Distance(br.center, bc.center);
                            bool ok = bc.Intersects(br) && d < 0.25f + 0.15f * br.size.magnitude && bc.size.magnitude < br.size.magnitude * 1.4f + 0.1f;
                            if (!ok) { ruins++; if (ruins <= 12) log.AppendLine($"    fora: {est.name}/{m.name} colisão {bc.center:F2} {bc.size:F2}, modelo {br.center:F2} {br.size:F2}"); }
                        }
                    }
                Check(total > 50 && ruins == 0, $"a colisão de cada móvel bate com o modelo ({total - ruins} de {total})");
                Check(raizComCaixa == 0, $"nenhum móvel com a caixa no objeto vazio de cima ({raizComCaixa})");

                // o E acha o móvel pela colisão nova
                var pia = UnityEngine.Object.FindObjectsByType<Lavatorio>(FindObjectsSortMode.None).FirstOrDefault();
                var col = pia != null ? pia.GetComponentsInChildren<Collider>().FirstOrDefault(c => !c.isTrigger) : null;
                Check(col != null && PlayerInteractor.Usavel(col) is Lavatorio, $"a colisão da pia leva à pia ({(col != null ? col.name : "-")})");
                var rec = UnityEngine.Object.FindObjectsByType<Recipiente>(FindObjectsSortMode.None).FirstOrDefault(r => r.GetComponent<Renderer>() == null);
                var colR = rec != null ? rec.GetComponentsInChildren<Collider>().FirstOrDefault(c => !c.isTrigger) : null;
                Check(colR != null && PlayerInteractor.Usavel(colR) is Recipiente, $"a colisão do {rec?.name} leva ao vasculhar ({(colR != null ? colR.name : "-")})");

                // pontos dentro das casas: a entrada de dentro e mais dois perto das paredes
                foreach (var est in UnityEngine.Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None).Where(e => e.GetComponentInParent<TrainInteraction>() == null && e.pisos != null && e.pisos.Length > 0 && e.pisos[0] != null).OrderBy(e => e.name))
                {
                    if (!new[] { "Dom", "Casa da Curva", "Casa Velha 3", "Mercadinho" }.Contains(est.name)) continue;
                    var pb = est.pisos[0].bounds;
                    foreach (var f in new[] { new Vector2(0.5f, 0.5f), new Vector2(0.25f, 0.2f), new Vector2(0.75f, 0.25f) })
                    {
                        var q = new Vector3(Mathf.Lerp(pb.min.x, pb.max.x, f.x), pb.max.y + 0.05f, Mathf.Lerp(pb.min.z, pb.max.z, f.y));
                        // lugar livre perto
                        for (int i = 0; i < 30; i++)
                        {
                            var p = q + new Vector3((i % 6 - 2.5f) * 0.4f, 0f, (i / 6 - 2f) * 0.4f);
                            if (!Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore) && Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore))
                            { pontos.Add((est.name, p)); break; }
                        }
                    }
                }
                log.AppendLine($"== dentro das casas ({pontos.Count} pontos) ==");
                etapa = 1;
                break;
            }

            case 1:
                if (ponto >= pontos.Count) { Fim(); break; }
                CamTest.Teleportar(fpc, pontos[ponto].p);
                cam.Recentrar();
                etapa = 2; marca = t;
                break;

            case 2:
            {
                if (t - marca < 1.4f) break;
                var (casa, p) = pontos[ponto];
                var dentro = Estrutura.ComJogador;
                var c = Camera.main;
                Vector3 alvo = fpc.transform.position + Vector3.up * 1.1f;
                Vector3 de = c.transform.position;
                var raio = new Ray(de, (alvo - de).normalized);
                float dist = Vector3.Distance(de, alvo);
                // o que fica entre a câmera e o peito dele e continua opaco
                var tampando = new List<string>();
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.enabled || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                    if (r.transform.IsChildOf(fpc.transform)) continue;
                    var b = r.bounds;
                    if (b.max.y < fpc.transform.position.y + 0.6f || b.size.magnitude < 0.5f) continue;
                    if (!b.IntersectRay(raio, out float d) || d > dist - 0.4f) continue;
                    // malha que cruza o raio de verdade (a caixa de uma parede inteira é maior que ela)
                    if (r.TryGetComponent<MeshCollider>(out var mc) && mc.enabled && !mc.Raycast(raio, out _, dist - 0.4f)) continue;
                    if (r.name.StartsWith("Breu")) continue; // o escuro do cômodo trancado é de propósito
                    // copa de árvore (sem colisor): conta só se o raio passa pelo miolo dela (a caixa é bem maior que as folhas)
                    if (!r.TryGetComponent<Collider>(out _))
                    {
                        float raioCopa = Mathf.Min(b.extents.x, b.extents.z) * 0.85f;
                        Vector3 ate = b.center - raio.origin;
                        float longe = Vector3.Cross(raio.direction, ate).magnitude;
                        if (longe > raioCopa) continue;
                    }
                    if (oc.AlfaDe(r) < 0.99f) continue;
                    tampando.Add(r.name);
                }
                bool ok = tampando.Count == 0;
                Check(ok, $"{casa} ponto {ponto % 3 + 1}: dentro ({(dentro != null ? dentro.name : "fora")}), nada opaco tampando o Cândido{(ok ? "" : ": " + string.Join(", ", tampando.Distinct().Take(6)))} (transparentes {oc.QuantosTransparentes}, escondidos {oc.QuantosEscondidos})");
                CamTest.Foto($"moveistest_{casa.Replace(' ', '_')}_{ponto % 3 + 1}");
                ponto++;
                etapa = 1;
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
