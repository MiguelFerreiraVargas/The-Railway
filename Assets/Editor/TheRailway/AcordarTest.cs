using System;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play do começo do prólogo: o Cândido acorda deitado no chão, senta com a mão na testa,
/// apoia no joelho e fica de pé; enquanto isso não anda nem vira (mesmo apertando para andar).
/// Mede o corpo em cada fase (encostado no chão, sem afundar, altura da cabeça) e tira fotos
/// de perto (lado e frente) e da câmera do jogo. Comando "acordartest". Relatório: Temp/TheRailway/acordartest.txt.
/// </summary>
[InitializeOnLoad]
public static class AcordarTest
{
    private const string Key = "TheRailway.AcordarTest";
    private const string Relatorio = "Temp/TheRailway/acordartest.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca;
    private static Vector3 posInicio;
    private static Quaternion rotInicio;
    private static GameObject camFoto, luzFoto;

    // fases fotografadas: valor de Levantar, nome
    private static readonly (float u, string nome)[] fases = { (0f, "1_deitado"), (0.38f, "2_sentado"), (0.6f, "3_agachando"), (0.72f, "4_agachado"), (0.88f, "5_levantando"), (1f, "6_de_pe") };
    private static int proxFase;

    static AcordarTest()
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
            ModoCamera.MoverTeste = null;
            inicio = -1;
        }
    }

    private static void Comecar()
    {
        if (inicio >= 0) return;
        inicio = EditorApplication.timeSinceStartup;
        etapa = 0; falhas = 0; marca = 0f; proxFase = 0;
        log.Clear();
        log.AppendLine($"acordartest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Fotos(Transform t, Vector3 centro, string nome)
    {
        if (camFoto == null)
        {
            camFoto = new GameObject("cam foto"); var c = camFoto.AddComponent<Camera>(); c.fieldOfView = 34f; c.nearClipPlane = 0.05f;
            luzFoto = new GameObject("luz foto"); var l = luzFoto.AddComponent<Light>(); l.type = LightType.Point; l.range = 8f; l.intensity = 6f;
        }
        foreach (var (lado, frente, sufixo) in new[] { (3.2f, 0.4f, "lado"), (1.2f, 3.6f, "frente") })
        {
            camFoto.transform.position = centro + t.right * lado + t.forward * frente + Vector3.up * 1.1f;
            camFoto.transform.LookAt(centro);
            luzFoto.transform.position = camFoto.transform.position + Vector3.up * 1f;
            CamTest.Foto($"acordar_{nome}_{sufixo}", camFoto.GetComponent<Camera>());
        }
    }

    // vértices de verdade do corpo (a caixa do SkinnedMeshRenderer é folgada)
    private static Bounds Medir(CorpoAnimado corpo)
    {
        var smr = corpo.GetComponentInChildren<SkinnedMeshRenderer>();
        var m = new Mesh(); smr.BakeMesh(m, true);
        var vs = m.vertices.Select(v => smr.transform.TransformPoint(v)).ToArray();
        UnityEngine.Object.DestroyImmediate(m);
        var b = new Bounds(vs[0], Vector3.zero);
        foreach (var v in vs) b.Encapsulate(v);
        return b;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 90) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa} (fase {proxFase})"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var corpo = fpc != null ? fpc.GetComponentInChildren<CorpoAnimado>(true) : null;
        if (LoadingScreen.IsLoading || fpc == null || corpo == null) return;

        switch (etapa)
        {
            case 0:
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 0.5f) break;
                Check(corpo.Levantar < 0.01f, $"começa deitado (Levantar {corpo.Levantar:0.00})");
                Check(ModoCamera.Travado, "travado enquanto levanta");
                posInicio = fpc.transform.position; rotInicio = fpc.transform.rotation;
                ModoCamera.MoverTeste = new Vector2(0.7f, 0.7f); // tenta andar e virar o tempo todo
                etapa = 1;
                break;

            case 1:
            {
                if (proxFase < fases.Length && corpo.Levantar >= fases[proxFase].u - 0.001f)
                {
                    var (u, nome) = fases[proxFase++];
                    float chao = Physics.Raycast(fpc.transform.position + Vector3.up * 0.5f, Vector3.down, out var hc, 3f, ~0, QueryTriggerInteraction.Ignore) ? hc.point.y : fpc.transform.position.y;
                    var b = Medir(corpo);
                    var cabeca = corpo.transform.GetComponentsInChildren<Transform>().First(x => x.name == "head");
                    float baixo = b.min.y - chao, alto = b.max.y - chao;
                    log.AppendLine($"== {nome} (Levantar {corpo.Levantar:0.00}, {Time.time:0.0}s) ==");
                    Transform O(string n) => corpo.transform.GetComponentsInChildren<Transform>().First(x => x.name == n);
                    var ce = O("thigh_left"); var ke = O("shin.L"); var pe = O("foot_left");
                    log.AppendLine($"  perna E: quadril {ce.position.y - chao:0.00}, joelho {ke.position.y - chao:0.00}, tornozelo {pe.position.y - chao:0.00}, joelho dobrado {180f - Vector3.Angle(ce.position - ke.position, pe.position - ke.position):0}°, pais {ke.parent.name}/{pe.parent.name}, pé à frente do quadril {Vector3.Dot(pe.position - ce.position, fpc.transform.forward):0.00}");
                    log.AppendLine($"  corpo de {baixo:+0.00;-0.00} a {alto:0.00} m do chão, cabeça {cabeca.position.y - chao:0.00} m, mão na testa {corpo.MaoNaCabeca:0.00}");
                    Check(baixo > -0.07f, $"{nome}: nada afunda no chão ({baixo:+0.00;-0.00} m)");
                    Check(baixo < 0.1f, $"{nome}: encostado no chão ({baixo:+0.00;-0.00} m)");
                    if (u < 0.01f) Check(alto < 0.55f, $"deitado: corpo baixo ({alto:0.00} m)");
                    if (Mathf.Abs(u - 0.38f) < 0.01f)
                    {
                        Check(alto > 0.75f && alto < 1.15f, $"sentado: altura {alto:0.00} m");
                        float maoTesta = Vector3.Distance(corpo.MaoEsquerda.position, cabeca.position);
                        Check(maoTesta < 0.3f, $"sentado: mão esquerda na testa ({maoTesta:0.00} m da cabeça)");
                    }
                    if (u > 0.99f) Check(alto > 1.6f, $"de pé: altura {alto:0.00} m");
                    Vector3 centro = new Vector3(b.center.x, chao + Mathf.Min(0.9f, alto * 0.5f), b.center.z);
                    Fotos(fpc.transform, centro, nome);
                    if (u < 0.01f || u > 0.99f) CamTest.Foto($"acordar_{nome}_jogo");
                }
                if (GameFlags.Has(AcordarSequencia.Flag))
                {
                    float andou = Vector3.Distance(posInicio, fpc.transform.position);
                    float virou = Quaternion.Angle(rotInicio, fpc.transform.rotation);
                    Check(andou < 0.05f && virou < 1f, $"não anda nem vira enquanto levanta (andou {andou:0.00} m, virou {virou:0}°)");
                    Check(proxFase == fases.Length, $"passou por todas as fases ({proxFase}/{fases.Length})");
                    Check(!ModoCamera.Travado, "destravado depois de levantar");
                    log.AppendLine($"  levantou em {Time.time:0.0}s de jogo");
                    posInicio = fpc.transform.position;
                    etapa = 2; marca = t;
                }
                break;
            }

            case 2:
                if (t - marca < 2.5f) break;
                float anda = Vector3.Distance(posInicio, fpc.transform.position);
                Check(anda > 0.5f, $"anda tonto depois de levantar ({anda:0.0} m em 2,5 s)");
                Check(corpo.Tonto > 0.3f, $"corpo tonto ({corpo.Tonto:0.00})");
                Fotos(fpc.transform, fpc.transform.position + Vector3.up * 0.9f, "7_andando_tonto");
                CamTest.Foto("acordar_7_andando_tonto_jogo");
                ModoCamera.MoverTeste = null;
                Fim();
                break;
        }
    }

    private static void Fim()
    {
        if (camFoto != null) UnityEngine.Object.Destroy(camFoto);
        if (luzFoto != null) UnityEngine.Object.Destroy(luzFoto);
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
