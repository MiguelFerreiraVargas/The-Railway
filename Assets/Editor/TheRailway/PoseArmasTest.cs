using System;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play das armas na mão do corpo (isométrica): para cada arma, foto de perto parado e no meio
/// do golpe; mede se o cabo passa pela palma e se a mão esquerda chega no cano do rifle; dá um tiro.
/// Também grava os sons das armas em .wav para ouvir. Comando "posearmas".
/// </summary>
[InitializeOnLoad]
public static class PoseArmasTest
{
    private const string Key = "TheRailway.PoseArmasTest";
    private const string Pasta = "Temp/TheRailway";
    private const string Relatorio = Pasta + "/posearmas.txt";
    private static readonly string[] ArmasTeste = { "faca", "machado", "rifle" };

    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas, arma;
    private static float marca;
    private static GameObject camFoto, luzFoto;

    static PoseArmasTest()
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
        etapa = 0; falhas = 0; marca = 0f; arma = 0;
        log.Clear();
        log.AppendLine($"posearmas iniciado ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Camera(FirstPersonController p, float lado, float frente, float altura, float foco)
    {
        if (camFoto == null)
        {
            camFoto = new GameObject("cam foto"); var c = camFoto.AddComponent<Camera>(); c.fieldOfView = 32f; c.nearClipPlane = 0.05f;
            luzFoto = new GameObject("luz foto"); var l = luzFoto.AddComponent<Light>(); l.type = LightType.Point; l.range = 7f; l.intensity = 5f;
        }
        var t = p.transform;
        camFoto.transform.position = t.position + t.right * lado + t.forward * frente + Vector3.up * altura;
        camFoto.transform.LookAt(t.position + Vector3.up * foco + t.forward * 0.2f);
        luzFoto.transform.position = camFoto.transform.position + Vector3.up * 0.8f;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 150) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa}"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
        var armas = ArmasDoJogador.Instance;
        var corpo = UnityEngine.Object.FindFirstObjectByType<CorpoAnimado>();

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || armas == null || corpo == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca < 3f) break;
                Gravar("som_tiro", SonsDeArma.Tiro); Gravar("som_ferrolho", SonsDeArma.Ferrolho); Gravar("som_golpe", SonsDeArma.Golpe);
                Gravar("som_acerto_carne", SonsDeArma.AcertoCarne); Gravar("som_acerto_madeira", SonsDeArma.AcertoMadeira);
                PlayerInventory.Instance.AddItem("faca", 1); PlayerInventory.Instance.AddItem("machado", 1);
                PlayerInventory.Instance.AddItem("municao", 10);
                etapa = 1; marca = t;
                break;

            case 1: // equipa a próxima arma (o rifle pesa: tira as outras da mochila antes)
                if (ArmasTeste[arma] == "rifle")
                {
                    var inv = PlayerInventory.Instance;
                    foreach (var id in new[] { "faca", "machado" }) { int q = inv.GetQuantity(id); if (q > 0) inv.RemoveItem(id, q); }
                    if (inv.GetQuantity("rifle") == 0) inv.AddItem("rifle", 1);
                    log.AppendLine($"  rifle na mochila: {inv.GetQuantity("rifle")}");
                }
                armas.Equipar(ArmasTeste[arma]);
                etapa = 2; marca = t;
                break;

            case 2: // parada
                if (t - marca < 1.3f) break;
                {
                    string a = ArmasTeste[arma];
                    var naCorpo = GameObject.Find($"Arma no Corpo ({a})");
                    Check(naCorpo != null && naCorpo.activeInHierarchy, $"{a}: aparece na mão do corpo");
                    if (naCorpo == null) { etapa = 4; marca = t; break; }
                    log.AppendLine($"  {a}: pega a {Vector3.Distance(corpo.PegaDireita, corpo.MaoDireita.position):0.000} m do punho");
                    Camera(fpc, 1.1f, 0.9f, 1.35f, 1.0f);
                    CamTest.Foto($"posearmas_{a}_1_parado", camFoto.GetComponent<Camera>());
                    Camera(fpc, -1.1f, 0.9f, 1.35f, 1.0f);
                    CamTest.Foto($"posearmas_{a}_2_esquerda", camFoto.GetComponent<Camera>());
                    Camera(fpc, 0f, 2.6f, 1.4f, 1.0f);
                    CamTest.Foto($"posearmas_{a}_6_de_frente", camFoto.GetComponent<Camera>());
                    {
                        var quadril = corpo.transform.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "pelvis" || x.name.EndsWith("Hips"));
                        Vector3 fJog = fpc.transform.forward, fCorpo = corpo.transform.forward;
                        log.AppendLine($"  {a}: corpo vs jogador {Vector3.SignedAngle(fJog, fCorpo, Vector3.up):0}°, quadril {(quadril != null ? Vector3.SignedAngle(fJog, Vector3.ProjectOnPlane(quadril.forward, Vector3.up), Vector3.up) : 0f):0}°");
                        var tr = naCorpo.transform;
                        var maior = tr.GetComponentsInChildren<Renderer>()[0].bounds;
                        foreach (var r in tr.GetComponentsInChildren<Renderer>()) maior.Encapsulate(r.bounds);
                        Vector3 mao = corpo.MaoDireita.position - fpc.transform.position;
                        log.AppendLine($"  {a}: mão direita em (lado {Vector3.Dot(mao, fpc.transform.right):0.00}, frente {Vector3.Dot(mao, fJog):0.00}, alto {mao.y:0.00}); arma centro (lado {Vector3.Dot(maior.center - fpc.transform.position, fpc.transform.right):0.00}, frente {Vector3.Dot(maior.center - fpc.transform.position, fJog):0.00})");
                    }
                    Camera(fpc, -2.2f, 2.2f, 3.2f, 0.9f);
                    CamTest.Foto($"posearmas_{a}_5_de_cima", camFoto.GetComponent<Camera>());
                    if (a == "rifle" && naCorpo != null)
                    {
                        float d = Vector3.Distance(corpo.MaoEsquerda.position, naCorpo.transform.position);
                        log.AppendLine($"  rifle: mão esquerda a {d:0.00} m do centro do rifle");
                    }
                    typeof(ArmasDoJogador).GetField("proximoAtaque", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(armas, 0f);
                    if (a == "rifle") typeof(ArmasDoJogador).GetField("<NoPente>k__BackingField", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(armas, 5);
                    armas.Atacar();
                }
                etapa = 3; marca = t;
                break;

            case 3: // no meio do golpe / tiro
                if (t - marca < (ArmasTeste[arma] == "rifle" ? 0.03f : 0.2f)) break;
                Camera(fpc, 1.1f, 0.9f, 1.35f, 1.0f);
                CamTest.Foto($"posearmas_{ArmasTeste[arma]}_3_golpe", camFoto.GetComponent<Camera>());
                if (ArmasTeste[arma] == "rifle") { CamTest.Foto("posearmas_rifle_4_tiro_iso"); }
                etapa = 4; marca = t;
                break;

            case 4:
                if (t - marca < 1.0f) break;
                arma++;
                if (arma >= ArmasTeste.Length) { Fim(); break; }
                etapa = 1; marca = t;
                break;
        }
    }

    private static void Gravar(string nome, AudioClip c)
    {
        var d = new float[c.samples * c.channels];
        c.GetData(d, 0);
        using (var f = new FileStream($"{Pasta}/{nome}.wav", FileMode.Create))
        using (var w = new BinaryWriter(f))
        {
            int bytes = d.Length * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)c.channels); w.Write(c.frequency); w.Write(c.frequency * c.channels * 2); w.Write((short)(c.channels * 2)); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (var v in d) w.Write((short)Mathf.Clamp(v * 32767f, -32768f, 32767f));
        }
    }

    private static void Fim()
    {
        if (camFoto != null) UnityEngine.Object.DestroyImmediate(camFoto);
        if (luzFoto != null) UnityEngine.Object.DestroyImmediate(luzFoto);
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
