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
/// Teste em Play do corpo novo do Cândido (Retro PSX Character): é o único corpo do jogador, o male_casual
/// não aparece, os ossos foram achados, os pés ficam no chão; fotos de perto parado, andando e correndo,
/// e as pernas se mexem de verdade. Comando "corpotest". Relatório: Temp/TheRailway/corpotest.txt.
/// </summary>
[InitializeOnLoad]
public static class CorpoTest
{
    private const string Key = "TheRailway.CorpoTest";
    private const string Relatorio = "Temp/TheRailway/corpotest.txt";

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca, giroMin, giroMax;
    private static GameObject camFoto, luzFoto;

    static CorpoTest()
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
            ModoCamera.MoverTeste = null;
            inicio = -1;
        }
    }

    private static void Comecar()
    {
        if (inicio >= 0) return;
        inicio = EditorApplication.timeSinceStartup;
        etapa = 0; falhas = 0; marca = 0f;
        log.Clear();
        log.AppendLine($"corpotest iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Fotos(FirstPersonController p, string nome)
    {
        if (camFoto == null)
        {
            camFoto = new GameObject("cam foto"); var c = camFoto.AddComponent<Camera>(); c.fieldOfView = 34f; c.nearClipPlane = 0.05f;
            luzFoto = new GameObject("luz foto"); var l = luzFoto.AddComponent<Light>(); l.type = LightType.Point; l.range = 8f; l.intensity = 6f;
        }
        var t = p.transform;
        foreach (var (lado, frente, sufixo) in new[] { (2.2f, 1.6f, "lado"), (0f, 3.4f, "frente") })
        {
            camFoto.transform.position = t.position + t.right * lado + t.forward * frente + Vector3.up * 1.5f;
            camFoto.transform.LookAt(t.position + Vector3.up * 0.9f);
            luzFoto.transform.position = camFoto.transform.position + Vector3.up * 1f;
            CamTest.Foto($"corpotest_{nome}_{sufixo}", camFoto.GetComponent<Camera>());
        }
    }

    private static Transform Osso(CorpoAnimado c, string campo) => (Transform)typeof(CorpoAnimado).GetField(campo, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(c);

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 120) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var cam = UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>();
        var corpo = fpc != null ? fpc.GetComponentInChildren<CorpoAnimado>(true) : null;

        switch (etapa)
        {
            case 0:
            {
                if (LoadingScreen.IsLoading || fpc == null || cam == null || corpo == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 3f) break;
                int corpos = fpc.GetComponentsInChildren<CorpoAnimado>(true).Length;
                Check(corpos == 1, $"um corpo só no jogador ({corpos})");
                Check(TrocaDoCorpo.EhNovo(corpo.gameObject), $"o corpo é o Retro PSX Character ({corpo.GetComponentInChildren<SkinnedMeshRenderer>()?.sharedMesh?.name})");
                var velhos = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(s => s.sharedMesh != null && s.sharedMesh.name.ToLowerInvariant().Contains("male")).ToList();
                Check(velhos.Count == 0, $"o male_casual não está em lugar nenhum da cena ({string.Join(", ", velhos.Select(v => v.name))})");
                var faltam = new[] { "pelvis", "spine", "head", "coxaE", "coxaD", "canelaE", "canelaD", "peE", "peD", "bracoE", "bracoD", "antebracoE", "antebracoD" }.Where(c => Osso(corpo, c) == null).ToList();
                Check(faltam.Count == 0 && corpo.MaoDireita != null && corpo.MaoEsquerda != null, $"ossos achados pelo CorpoAnimado{(faltam.Count > 0 ? " (faltam " + string.Join(", ", faltam) + ")" : "")}");
                Check(corpo.raiz == fpc.transform, "o corpo segue o jogador");
                var smr = corpo.GetComponentInChildren<SkinnedMeshRenderer>();
                var b = smr.bounds;
                float chao = Physics.Raycast(fpc.transform.position + Vector3.up * 0.5f, Vector3.down, out var hc, 3f, ~0, QueryTriggerInteraction.Ignore) ? hc.point.y : fpc.transform.position.y;
                var peE = Osso(corpo, "peE");
                // a caixa do SkinnedMeshRenderer é folgada: mede os vértices de verdade
                var assada = new Mesh(); smr.BakeMesh(assada, true);
                float minY = assada.vertices.Select(v => smr.transform.TransformPoint(v).y).Min();
                UnityEngine.Object.DestroyImmediate(assada);
                float pe = minY - chao;
                log.AppendLine($"  jogador y {fpc.transform.position.y:0.000}, chão {chao:0.000}, caixa min {b.min.y:0.000}, sola {minY:0.000}, osso do pé {peE.position.y:0.000}, corpo local {corpo.transform.localPosition.y:0.000}");
                Check(Mathf.Abs(pe) < 0.05f, $"pés no chão ({pe:+0.00;-0.00} m)");
                Check(b.size.y > 1.6f && b.size.y < 1.95f, $"altura {b.size.y:0.00} m");
                Check(smr.sharedMaterial != null && smr.sharedMaterial.GetTexture("_BaseMap") != null, $"material com a textura ({smr.sharedMaterial?.name})");
                Check(Vector3.Dot(corpo.transform.forward, fpc.transform.forward) > 0.95f, "o corpo olha para a frente do jogador");
                Fotos(fpc, "1_parado");
                CamTest.Foto("corpotest_1_parado_jogo");
                ModoCamera.MoverTeste = new Vector2(0f, 1f);
                giroMin = 999f; giroMax = -999f;
                etapa = 1; marca = t;
                break;
            }

            case 1: // andando
            {
                var coxa = Osso(corpo, "coxaE");
                float a = Vector3.SignedAngle(Vector3.down, coxa.up, fpc.transform.right);
                giroMin = Mathf.Min(giroMin, a); giroMax = Mathf.Max(giroMax, a);
                if (t - marca < 2.2f) break;
                Check(giroMax - giroMin > 15f, $"andando: a coxa balança ({giroMax - giroMin:0}°)");
                Fotos(fpc, "2_andando");
                CamTest.Foto("corpotest_2_andando_jogo");
                var inp = UnityEngine.Object.FindFirstObjectByType<StarterAssetsInputs>();
                if (inp != null) inp.sprint = true;
                giroMin = 999f; giroMax = -999f;
                etapa = 2; marca = t;
                break;
            }

            case 2: // correndo
            {
                var coxa = Osso(corpo, "coxaE");
                float a = Vector3.SignedAngle(Vector3.down, coxa.up, fpc.transform.right);
                giroMin = Mathf.Min(giroMin, a); giroMax = Mathf.Max(giroMax, a);
                if (t - marca < 2.2f) break;
                var cc = fpc.GetComponent<CharacterController>();
                log.AppendLine($"  velocidade correndo {new Vector3(cc.velocity.x, 0f, cc.velocity.z).magnitude:0.0} m/s");
                Check(giroMax - giroMin > 20f, $"correndo: passada maior ({giroMax - giroMin:0}°)");
                Fotos(fpc, "3_correndo");
                var inp = UnityEngine.Object.FindFirstObjectByType<StarterAssetsInputs>();
                if (inp != null) inp.sprint = false;
                ModoCamera.MoverTeste = Vector2.zero;
                etapa = 3; marca = t;
                break;
            }

            case 3:
                if (t - marca < 1.2f) break;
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
