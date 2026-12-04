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
/// Teste em Play das interações pelo mouse: porta do trem (só do lado esquerdo, colada no vagão), carvão
/// da porta para a frente, alcance curto, contornos-guia, fogueira em pé, arma reta na mão, golpe,
/// sem roda de armas e mouse travado na câmera do trem. Relatório: Temp/TheRailway/tremtest.txt.
/// </summary>
[InitializeOnLoad]
public static class TremTest
{
    private const string Key = "TheRailway.TremTest";
    private const string Relatorio = "Temp/TheRailway/tremtest.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca;

    static TremTest()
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
            PainelDoItem.MouseTeste = null;
            inicio = -1;
        }
    }

    private static void Comecar()
    {
        if (inicio >= 0) return;
        inicio = EditorApplication.timeSinceStartup;
        etapa = 0; falhas = 0; marca = 0f; fotoSubida = 0;
        log.Clear();
        log.AppendLine($"tremtest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static Vector3 Chao(Vector3 p)
    {
        var ter = Terrain.activeTerrain;
        p.y = ter.SampleHeight(p) + ter.transform.position.y + 0.1f;
        return p;
    }

    // o jogo é todo isométrico: "pôr o mouse" é pôr o ponteiro em cima do ponto na tela
    private static void Mouse(Vector3 mundo)
    {
        var cam = Camera.main;
        if (cam == null) return;
        PainelDoItem.MouseTeste = cam.WorldToScreenPoint(mundo);
    }
    private static string Alvo() => PlayerInteractor.Atual != null ? $"{PlayerInteractor.Atual.GetType().Name} \"{PlayerInteractor.Atual.Texto}\"" : (PlayerInteractor.Longe != null ? $"longe: {PlayerInteractor.Longe.GetType().Name}" : "nada");

    private static TremInteragivel ti;
    private static TrainInteraction trem;
    private static CombustivelTrem comb;
    private static FirstPersonController fpc;

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 200) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }

        switch (etapa)
        {
            case 0:
                fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
                ti = UnityEngine.Object.FindFirstObjectByType<TremInteragivel>();
                trem = UnityEngine.Object.FindFirstObjectByType<TrainInteraction>();
                comb = UnityEngine.Object.FindFirstObjectByType<CombustivelTrem>();
                if (LoadingScreen.IsLoading || fpc == null || ti == null || ti.Porta == null || comb == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 3f) break;
                Check(RodaDeArmas.Instance != null, "roda de itens de volta (Tab segurado)");
                var porta = ti.Porta;
                Check(porta.GetComponent<DestaqueItem>() != null && porta.transform.Find("Guia do Contorno") != null, "a porta do trem tem contorno-guia");
                Check(comb.transform.Find("Guia do Contorno") != null, "o carvão do trem tem contorno-guia");
                log.AppendLine($"  porta em {porta.transform.position:F1}, carvão em {comb.transform.position:F1} (tam {comb.GetComponent<BoxCollider>().bounds.size:F1})");
                // de pé ao lado da porta, mouse nela
                Vector3 fora = porta.transform.position + (porta.transform.position - trem.transform.position).normalized * 0f;
                Vector3 lado = Vector3.ProjectOnPlane(porta.transform.position - comb.GetComponent<BoxCollider>().bounds.center, Vector3.up);
                Vector3 esquerda = Vector3.Cross(lado.normalized, Vector3.up);
                if (Vector3.Dot(esquerda, porta.transform.position - trem.GetComponentInChildren<Renderer>().bounds.center) < 0f) esquerda = -esquerda;
                CamTest.Teleportar(fpc, Chao(porta.transform.position + (porta.transform.position - Chao(trem.transform.position)).normalized * 0f + Vector3.ProjectOnPlane(porta.transform.TransformDirection(Vector3.forward), Vector3.up).normalized * 1.3f));
                etapa++; marca = t;
                break;

            case 1:
                if (t - marca < 1.5f) break;
                Mouse(ti.Porta.GetComponent<BoxCollider>().bounds.center);
                etapa++; marca = t;
                break;

            case 2:
                if (t - marca < 0.4f) break;
                {
                    // a câmera pode ter assentado depois da primeira mira: mira de novo e confere no quadro seguinte
                    var pc = ti.Porta.GetComponent<BoxCollider>().bounds.center;
                    var antes = PainelDoItem.MouseTeste;
                    Mouse(pc);
                    if (antes.HasValue && (antes.Value - PainelDoItem.MouseTeste.Value).magnitude > 2f && t - marca < 1.2f) break;
                    var raioM = Camera.main.ScreenPointToRay(PainelDoItem.MouseTeste.Value);
                    log.AppendLine($"  mouse na porta: {PainelDoItem.MouseTeste.Value:F0}; o raio passa por: {string.Join(", ", Physics.RaycastAll(raioM, 80f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance).Take(6).Select(h => h.collider.name + (h.collider.isTrigger ? "(g)" : "") + " " + h.distance.ToString("0.0")))}");
                }
                Check(ModoCamera.Instance.Isometrico, "fora: isométrica (não tem mais primeira pessoa)");
                Check(PlayerInteractor.Atual is PortaDoTrem, $"mirando a porta da esquerda, perto: SUBIR NO TREM ({Alvo()})");
                CamTest.Foto("tremtest_1_porta");
                // mouse na frente da locomotiva (corpo do trem): não sobe
                var rs = trem.transform.Find("Steam Train").GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                Mouse(b.center + (b.center - ti.Porta.transform.position).normalized * 2.5f + Vector3.up * 0.5f);
                etapa++; marca = t;
                break;

            case 3:
                if (t - marca < 0.4f) break;
                Check(!(PlayerInteractor.Atual is PortaDoTrem) && !(PlayerInteractor.Atual is TremInteragivel), $"mirando o corpo do trem: não aparece SUBIR ({Alvo()})");
                // carvão: da porta para a frente
                var cb = comb.GetComponent<BoxCollider>().bounds;
                CamTest.Teleportar(fpc, Chao(cb.center + (cb.center - trem.transform.position).normalized * 0f + Vector3.ProjectOnPlane(comb.transform.TransformDirection(Vector3.forward), Vector3.up).normalized * 1.3f));
                etapa++; marca = t;
                break;

            case 4:
                if (t - marca < 1.5f) break;
                Mouse(comb.GetComponent<BoxCollider>().bounds.center);
                etapa++; marca = t;
                break;

            case 5:
                if (t - marca < 0.4f) break;
                Check(PlayerInteractor.Atual is CombustivelTrem, $"mirando o carvão, perto: colocar carvão ({Alvo()})");
                CamTest.Foto("tremtest_2_carvao");
                // longe: só avisa para chegar mais perto
                var cb2 = comb.GetComponent<BoxCollider>().bounds;
                CamTest.Teleportar(fpc, Chao(cb2.center + Vector3.ProjectOnPlane(comb.transform.TransformDirection(Vector3.forward), Vector3.up).normalized * 4f));
                etapa++; marca = t;
                break;

            case 6:
                if (t - marca < 1.5f) break;
                Mouse(comb.GetComponent<BoxCollider>().bounds.center);
                etapa++; marca = t;
                break;

            case 7:
                if (t - marca < 0.4f) break;
                Check(PlayerInteractor.Atual == null, $"de longe não pega ({Alvo()})");
                // a fogueira em pé
                var fog = UnityEngine.Object.FindFirstObjectByType<Fogueira>();
                var fogo = fog.transform.Find("Fogo");
                var fr = fogo.GetComponentsInChildren<Renderer>();
                var fb = fr[0].bounds; foreach (var r in fr) fb.Encapsulate(r.bounds);
                log.AppendLine($"  fogueira: tam {fb.size:F2}, base {fb.min.y - fog.transform.position.y:0.00} m do chão");
                Check(fb.size.y < Mathf.Max(fb.size.x, fb.size.z) * 1.2f, "a fogueira está em pé (mais larga que alta)");
                CamTest.Teleportar(fpc, Chao(fog.transform.position + new Vector3(2f, 0f, 2f)));
                PainelDoItem.MouseTeste = new Vector2(5f, 5f);
                etapa++; marca = t;
                break;

            case 8:
                if (t - marca < 1.5f) break;
                {
                    var fog2 = UnityEngine.Object.FindFirstObjectByType<Fogueira>();
                    var go = new GameObject("cam"); var c = go.AddComponent<Camera>(); c.fieldOfView = 45f;
                    go.transform.position = fog2.transform.position + new Vector3(-2.5f, 1.8f, -2.5f); go.transform.LookAt(fog2.transform.position + Vector3.up * 0.3f);
                    CamTest.Foto("tremtest_3_fogueira", c);
                    UnityEngine.Object.DestroyImmediate(go);
                    PlayerInventory.Instance.AddItem("machado", 1);
                    ArmasDoJogador.Instance.Equipar("machado");
                }
                etapa++; marca = t;
                break;

            case 9:
                if (t - marca < 1.2f) break;
                {
                    var go = new GameObject("cam"); var c = go.AddComponent<Camera>(); c.fieldOfView = 35f;
                    var p = fpc.transform;
                    go.transform.position = p.position + p.right * 2.2f + p.forward * 1.2f + Vector3.up * 1.6f; go.transform.LookAt(p.position + Vector3.up * 1.0f);
                    var luz = new GameObject("luz").AddComponent<Light>(); luz.type = LightType.Point; luz.range = 6f; luz.intensity = 4f; luz.transform.position = go.transform.position + Vector3.up;
                    CamTest.Foto("tremtest_4_machado_parado", c);
                    ArmasDoJogador.Instance.Atacar();
                    marca = t;
                    etapa++;
                    camera = go; luzFoto = luz.gameObject;
                }
                break;

            case 10:
                if (t - marca < 0.17f) break;
                CamTest.Foto("tremtest_5_machado_golpe", camera.GetComponent<Camera>());
                UnityEngine.Object.DestroyImmediate(camera); UnityEngine.Object.DestroyImmediate(luzFoto);
                ArmasDoJogador.Instance.Equipar("");
                // sobe no trem e liga a câmera de fora (V)
                PainelDoItem.MouseTeste = null;
                trem.ToggleTrain();
                etapa++; marca = t;
                break;

            case 11:
                // a subida agora é animada: anda até a porta, sobe e vai até o banco
                if (trem.Subindo && fotoSubida == 0 && t - marca > 0.9f) { CamTest.Foto("tremtest_5b_subindo"); fotoSubida = 1; }
                if (trem.Subindo && fotoSubida == 1 && t - marca > 2.2f) { CamTest.Foto("tremtest_5c_subindo"); fotoSubida = 2; }
                if (!trem.IsInsideTrain) { if (t - marca > 15f) { Check(false, "subiu no trem (animação)"); Fim(); } break; }
                Check(true, $"subiu no trem com animação em {t - marca:0.0} s");
                {
                    var tv = UnityEngine.Object.FindFirstObjectByType<TrainCameraView>();
                    typeof(TrainCameraView).GetField("alternada", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(tv, true);
                }
                etapa++; marca = t;
                break;

            case 12:
                if (t - marca < 1.5f) break;
                Check(TrainCameraView.Ativa, "V no trem: câmera de fora ativa");
                Check(Cursor.lockState == CursorLockMode.Locked && !Cursor.visible, $"câmera do trem: mouse travado e escondido ({Cursor.lockState}, visível {Cursor.visible})");
                {
                    var tv = UnityEngine.Object.FindFirstObjectByType<TrainCameraView>();
                    typeof(TrainCameraView).GetField("alternada", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(tv, false);
                }
                trem.ToggleTrain(); // pede para descer (freia antes, se estiver andando)
                etapa++; marca = t;
                break;

            case 13:
                if (!trem.Descendo) { if (t - marca > 15f) { Check(false, "começou a descer do trem"); Fim(); } break; }
                Check(!trem.IsInsideTrain, "descendo: já não conta como dentro do trem");
                etapa++; marca = t;
                break;

            case 14:
                if (t - marca < 0.45f) break;
                CamTest.Foto("tremtest_6_descendo");
                etapa++; marca = t;
                break;

            case 15:
                if (trem.Descendo) { if (t - marca > 5f) { Check(false, "terminou de descer"); Fim(); } break; }
                {
                    var iso = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();
                    Vector3 paraCam = -(iso.Rotacao * Vector3.forward);
                    float ladoCam = trem.transform.InverseTransformDirection(paraCam).z >= 0f ? 1f : -1f;
                    var cc = fpc.GetComponent<CharacterController>();
                    Check(cc.enabled && fpc.enabled, "depois de descer o controle volta para o jogador");
                    Check(trem.LadoDaUltimaDescida == ladoCam, $"desceu pelo lado que a câmera vê (lado {trem.LadoDaUltimaDescida}, câmera {ladoCam})");
                    Vector3 rel = Vector3.ProjectOnPlane(fpc.transform.position - trem.transform.position, Vector3.up);
                    Vector3 lateral = Vector3.ProjectOnPlane(trem.transform.TransformDirection(Vector3.forward), Vector3.up).normalized * ladoCam;
                    Check(Vector3.Dot(rel, lateral) > 0.5f, $"está do lado de fora certo do trem ({Vector3.Dot(rel, lateral):0.0} m)");
                    var ter = Terrain.activeTerrain;
                    float chao = ter.SampleHeight(fpc.transform.position) + ter.transform.position.y;
                    Check(Mathf.Abs(fpc.transform.position.y - chao) < 0.6f, $"pisou no chão (pé {fpc.transform.position.y:0.00}, chão {chao:0.00})");
                }
                etapa++; marca = t;
                break;

            case 16:
                if (t - marca < 0.8f) break;
                CamTest.Foto("tremtest_7_desceu");
                // gira a câmera para o outro lado do trem, sobe de novo e desce: tem que sair do outro lado
                giroAntes = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>().giro;
                UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>().giro = giroAntes + 180f;
                trem.ToggleTrain();
                etapa++; marca = t;
                break;

            case 17:
                if (!trem.IsInsideTrain && t - marca < 15f) break;
                Check(trem.IsInsideTrain, "subiu de novo");
                trem.ToggleTrain();
                etapa++; marca = t;
                break;

            case 18:
                if (trem.Descendo || trem.IsInsideTrain) { if (t - marca > 20f) { Check(false, "desceu a segunda vez"); Fim(); } break; }
                {
                    var iso = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();
                    Vector3 paraCam = -(iso.Rotacao * Vector3.forward);
                    float ladoCam = trem.transform.InverseTransformDirection(paraCam).z >= 0f ? 1f : -1f;
                    Check(trem.LadoDaUltimaDescida == ladoCam, $"câmera do outro lado: desceu pelo outro lado (lado {trem.LadoDaUltimaDescida}, câmera {ladoCam})");
                }
                etapa++; marca = t;
                break;

            case 19:
                if (t - marca < 0.8f) break;
                CamTest.Foto("tremtest_8_outro_lado");
                UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>().giro = giroAntes;
                {
                    // a cama do vagão: tem colisão e dá para dormir
                    cama = UnityEngine.Object.FindFirstObjectByType<CamaDoTrem>();
                    Check(cama != null, "cama do trem montada");
                    if (cama == null) { Fim(); break; }
                    var cols = cama.GetComponentsInChildren<Collider>();
                    Check(cols.Length >= 2, $"cama do trem com colisão ({cols.Length} colisores)");
                    Vector3 centro = cama.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; }).center;
                    // do lado do vagão, na direção da barraca
                    Vector3 pe = fpc.transform.position;
                    var ter = Terrain.activeTerrain;
                    Vector3 lat = trem.transform.forward * (trem.LadoDaUltimaDescida != 0f ? trem.LadoDaUltimaDescida : 1f);
                    for (float d = 1.2f; d < 4f; d += 0.15f)
                    {
                        Vector3 q = centro + lat * d;
                        q.y = ter.SampleHeight(q) + ter.transform.position.y + 0.05f;
                        if (Physics.CheckCapsule(q + Vector3.up * 0.4f, q + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        pe = q; break;
                    }
                    CamTest.Teleportar(fpc, pe);
                    UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>().Recentrar();
                    log.AppendLine($"  Cândido ao lado da cama a {Vector3.Distance(new Vector3(pe.x, 0, pe.z), new Vector3(centro.x, 0, centro.z)):0.0} m");
                }
                etapa++; marca = t;
                break;

            case 20:
                if (t - marca < 1.3f) break;
                {
                    Vector3 c = cama.GetComponentsInChildren<Collider>().First().bounds.center;
                    Vector3 tela = Camera.main.WorldToScreenPoint(c);
                    PainelDoItem.MouseTeste = new Vector2(tela.x, tela.y);
                    if (t - marca < 1.6f) break;
                    Check(PlayerInteractor.Atual == cama, $"mouse na cama: DORMIR ({Alvo()})");
                    CamTest.Foto("tremtest_9_cama");
                    PainelDoItem.MouseTeste = null;
                    var st = PlayerStats.Instance;
                    st.vida.atual = 50f; st.sanidade.atual = 40f; vidaAntes = 50f;
                    fotoDeitado = false;
                    yAntesCama = fpc.transform.position.y;
                    cama.Interagir();
                    Check(CamaDoTrem.Dormindo, "começou a dormir");
                }
                etapa++; marca = t;
                break;

            case 21:
                {
                    // a tela do sono é overlay: na frente da câmera só para as fotos
                    var tela = GameObject.Find("Dormindo (tela)");
                    var cv = tela != null ? tela.GetComponent<Canvas>() : null;
                    if (cv != null && cv.renderMode != RenderMode.ScreenSpaceCamera) { cv.renderMode = RenderMode.ScreenSpaceCamera; cv.worldCamera = Camera.main; cv.planeDistance = Camera.main.nearClipPlane + 0.05f; }
                    if (t - marca > 1.8f && fotoSubida < 3) { CamTest.Foto("tremtest_10_escurecendo"); fotoSubida = 3; }
                    var corpoD0 = fpc.GetComponentInChildren<CorpoAnimado>();
                    if (!fotoDeitado && (corpoD0 != null && corpoD0.Levantar < 0.02f || t - marca > 14f))
                    {
                        // deitado no saco de dormir (foto de perto, sem a tela do sono)
                        var corpoD = fpc.GetComponentInChildren<CorpoAnimado>();
                        Check(corpoD != null && corpoD.Levantar < 0.05f, $"deitou para dormir (Levantar {corpoD?.Levantar:0.00})");
                        var smr = corpoD.GetComponentInChildren<SkinnedMeshRenderer>();
                        var bd = smr.bounds;
                        log.AppendLine($"  deitado: corpo de y {bd.min.y:0.00} a {bd.max.y:0.00}, jogador y {fpc.transform.position.y:0.00}");
                        var saco = cama.GetComponentsInChildren<Renderer>().Where(r => r.name.ToLowerInvariant().Contains("sleeping") || (r.transform.parent != null && r.transform.parent.name.StartsWith("sleeping_bag"))).Select(r => r.bounds).ToList();
                        var pelve = corpoD.GetComponentsInChildren<Transform>().First(x => x.name == "pelvis").position;
                        if (saco.Count > 0)
                        {
                            float dist = saco.Min(sb => Vector2.Distance(new Vector2(sb.center.x, sb.center.z), new Vector2(pelve.x, pelve.z)));
                            log.AppendLine($"  sacos: {string.Join(" | ", saco.Select(sb => $"centro {sb.center} tamanho {sb.size}"))}; quadril em {pelve}");
                            Check(dist < 0.6f, $"deitado em cima do saco de dormir (quadril a {dist:0.00} m do meio)");
                        }
                        if (camera == null) { camera = new GameObject("cam foto"); camera.AddComponent<Camera>().fieldOfView = 40f; }
                        var cf = camera.GetComponent<Camera>(); cf.nearClipPlane = 0.05f;
                        camera.transform.position = bd.center + fpc.transform.right * 2.2f + Vector3.up * 1.6f;
                        camera.transform.LookAt(bd.center);
                        CamTest.Foto("tremtest_10b_deitado", cf);
                        fotoDeitado = true;
                    }
                    if (t - marca > 6.5f && fotoSubida < 4) { CamTest.Foto("tremtest_11_relogio"); fotoSubida = 4; }
                    if (t - marca > 10.6f && fotoSubida < 5) { CamTest.Foto("tremtest_12_acordando"); fotoSubida = 5; }
                }
                if (CamaDoTrem.Dormindo) { if (t - marca > 40f) { Check(false, "acordou"); Fim(); } break; }
                {
                    var st = PlayerStats.Instance;
                    Check(st.vida.atual > vidaAntes && st.sanidade.atual > 40f, $"dormir recupera (vida {vidaAntes:0} -> {st.vida.atual:0}, sanidade 40 -> {st.sanidade.atual:0})");
                    Check(fpc.enabled, "acordou e o controle voltou");
                    var corpoA = fpc.GetComponentInChildren<CorpoAnimado>();
                    Check(corpoA != null && corpoA.Levantar > 0.999f, "levantou do saco de dormir");
                    Check(fpc.GetComponent<CharacterController>().enabled, "colisão do jogador ligada de novo");
                    Check(Mathf.Abs(fpc.transform.position.y - yAntesCama) < 0.35f, $"desceu do vagão e voltou para onde estava (y {yAntesCama:0.00} -> {fpc.transform.position.y:0.00})");
                    Check(CamaDoTrem.UltimoResumo.Contains("VIDA") && CamaDoTrem.UltimoResumo.Contains("FOME"), $"resumo ao acordar: {System.Text.RegularExpressions.Regex.Replace(CamaDoTrem.UltimoResumo, "<.*?>", "")}");
                    log.AppendLine($"  dormiu em {t - marca:0.0} s");
                    cama.Interagir();
                    Check(!CamaDoTrem.Dormindo, "logo depois: sem sono");
                    CamTest.Foto("tremtest_13_acordado");
                }
                Fim();
                break;
        }
    }

    private static GameObject camera, luzFoto;
    private static float giroAntes, vidaAntes;
    private static int fotoSubida;
    private static bool fotoDeitado;
    private static float yAntesCama;
    private static CamaDoTrem cama;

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
