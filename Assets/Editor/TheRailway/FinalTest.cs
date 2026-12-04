using System;
using System.IO;
using System.Linq;
using System.Text;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play do conteúdo de George Stephenson (páginas, objetivo) e do final do jogo: entra na base,
/// fotografa a cena final em cada momento e confere os créditos. Relatório: Temp/TheRailway/finaltest.txt.
/// </summary>
[InitializeOnLoad]
public static class FinalTest
{
    private const string Key = "TheRailway.FinalTest";
    private const string Relatorio = "Temp/TheRailway/finaltest.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas;
    private static float marca;
    private static string ultimoMomento = "";
    private static float inicioCreditos = -1f;
    private static int fotosCreditos;

    static FinalTest()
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
            ChegadaBase.Momento = null;
            ChegadaBase.Velocidade = ChegadaBase.VelocidadePadrao;
            inicio = -1;
        }
    }

    private static void Comecar()
    {
        if (inicio >= 0) return;
        inicio = EditorApplication.timeSinceStartup;
        etapa = 0; falhas = 0; marca = 0f; ultimoMomento = ""; inicioCreditos = -1f; fotosCreditos = 0;
        log.Clear();
        log.AppendLine($"finaltest iniciado ({DateTime.Now:HH:mm:ss})");
        ChegadaBase.Velocidade = 2.5f;
        ChegadaBase.Momento = Momento;
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static void Momento(string nome)
    {
        ultimoMomento = nome;
        log.AppendLine($"  momento: {nome} ({EditorApplication.timeSinceStartup - inicio:0} s)");
        var cam = GameObject.Find("Camera do Final")?.GetComponent<Camera>();
        if (nome == "de joelhos" || nome == "chorando" || nome == "grito")
        {
            if (cam != null) CamTest.Foto("final_" + nome.Replace(' ', '_'), cam);
            var corpo = GameObject.FindWithTag("Player")?.GetComponentInChildren<CorpoAnimado>(true);
            Check(corpo != null && corpo.Ajoelhar > 0.9f, $"{nome}: Cândido de joelhos ({(corpo != null ? corpo.Ajoelhar : -1f):0.00})");
            // foto de perto do corpo
            if (corpo != null)
            {
                var go = new GameObject("cam corpo"); var c = go.AddComponent<Camera>(); c.fieldOfView = 40f; c.depth = 200;
                var alvo = corpo.transform.position + Vector3.up * 0.75f;
                var f = corpo.transform.forward;
                go.transform.position = alvo + f * 2.6f + corpo.transform.right * 1.4f + Vector3.up * 0.4f;
                go.transform.LookAt(alvo);
                CamTest.Foto("final_corpo_" + nome.Replace(' ', '_'), c);
                UnityEngine.Object.DestroyImmediate(go);
            }
            if (nome == "de joelhos") { Wav(SomDoFinal.Choro(), "Temp/TheRailway/final_choro.wav"); Wav(SomDoFinal.Grito(), "Temp/TheRailway/final_grito.wav"); }
        }
        if (nome == "barraca" || nome == "fogueira" || nome == "radio")
        {
            var acamp = AcampamentoDaBase.Instance;
            var jog = GameObject.FindWithTag("Player");
            Vector3 alvo = nome == "barraca" ? acamp.ParadaBarraca : nome == "fogueira" ? acamp.ParadaFogueira : acamp.ParadaRadio;
            float d = jog != null ? Vector3.Distance(new Vector3(jog.transform.position.x, 0f, jog.transform.position.z), new Vector3(alvo.x, 0f, alvo.z)) : 99f;
            Check(d < 0.4f, $"{nome}: o Cândido andou até lá ({d:0.00} m)");
            if (nome == "radio") Check(acamp.LuzRadio != null && acamp.LuzRadio.enabled, "rádio: a luzinha ainda pisca quando ele chega");
        }
        if (nome == "sozinho" && AcampamentoDaBase.Instance != null)
            Check(AcampamentoDaBase.Instance.LuzRadio == null || !AcampamentoDaBase.Instance.LuzRadio.enabled, "a bateria do rádio acabou (luzinha apagada)");
        if (nome == "base vazia" || nome == "barraca" || nome == "fogueira" || nome == "radio" || nome == "sozinho" || nome == "fim da cena")
        {
            if (cam != null) CamTest.Foto("final_" + nome.Replace(' ', '_'), cam);
            else log.AppendLine("    sem câmera do final");
        }
        if (nome == "fim da cena")
        {
            // não resta ninguém: só o Cândido na base
            int gente = UnityEngine.Object.FindObjectsByType<CorpoAnimado>(FindObjectsSortMode.None).Length;
            Check(gente == 1, $"no final só resta o Cândido ({gente} corpo(s) na cena)");
        }
        if (nome == "creditos") inicioCreditos = (float)EditorApplication.timeSinceStartup;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 240) { log.AppendLine($"TEMPO ESGOTADO na etapa {etapa} (último momento: {ultimoMomento})"); Fim(); return; }
        var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();

        switch (etapa)
        {
            case 0:
                if (LoadingScreen.IsLoading || fpc == null || ChegadaBase.Instance == null) break;
                if (marca == 0f) { marca = t; break; }
                if (t - marca > 4f) { etapa++; marca = t; }
                break;

            case 1:
                {
                    // conteúdo de Stephenson
                    var paginas = UnityEngine.Object.FindObjectsByType<Jornal>(FindObjectsSortMode.None).Where(j => j.name == "Pagina Stephenson").ToList();
                    Check(paginas.Count == 8, $"páginas 2 a 9 espalhadas pelas casas ({paginas.Count})");
                    var extras = UnityEngine.Object.FindObjectsByType<Jornal>(FindObjectsSortMode.None).Where(j => j.name.StartsWith("Pagina Extra")).ToList();
                    Check(extras.Count == 4, $"páginas 10 a 13 nos acampamentos e no trem ({string.Join("; ", extras.Select(j => j.name + " em " + j.Lugar + " " + j.transform.position.ToString("F1")))})");
                    var todas = UnityEngine.Object.FindObjectsByType<Jornal>(FindObjectsSortMode.None).Where(j => j.PaginaStephenson).ToList();
                    Check(todas.All(j => j.Data.EndsWith("de " + Stephenson.TotalPaginas) || j.Flag == Stephenson.Flag(1)), $"todas dizem \"de {Stephenson.TotalPaginas}\" ({string.Join(", ", todas.Select(j => j.Data).Distinct().Take(4))})");
                    Check(UnityEngine.Object.FindFirstObjectByType<ViagemStephenson>() != null, "a história de Stephenson está ativa na cena");
                    Check(GameObject.Find("Diario do Radio") != null, "diário do rádio na frente da base");
                    Check(GameObject.Find("Pichacao") != null, "placa pichada na base");
                    // o acampamento: as peças do pacote nos três pontos, sem as barracas e o rádio de cubo
                    var acamp = AcampamentoDaBase.Instance;
                    Check(acamp != null, "acampamento montado na base");
                    var baseGo = GameObject.Find("Base dos Sobreviventes");
                    var nomes = baseGo.GetComponentsInChildren<Transform>().Select(x => x.name).ToList();
                    foreach (var n in new[] { "Chair", "Stump", "Large Tent 1", "Sleeping Bag 2", "Bonfire", "Pot", "Kettle", "Table", "Modular Radio", "Generator" })
                        Check(nomes.Contains(n), $"acampamento: {n}");
                    Check(!nomes.Contains("Barraca") && !nomes.Contains("Radio da Base") && !nomes.Any(n => n.StartsWith("bonfire")), "as barracas, o rádio e a fogueira antigos saíram");
                    Check(!nomes.Contains("Fire") && !nomes.Contains("Flame"), "a fogueira está apagada (sem fogo nem chama)");
                    Check(!nomes.Any(n => n.StartsWith("Entrance Tent")), "a barraca está aberta (sem a porta)");
                    var luzes = baseGo.GetComponentsInChildren<Light>();
                    Check(luzes.All(l => l.intensity <= 2.5f) && luzes.Length <= 6, $"a base só tem luzes fracas de cena ({luzes.Length}: {string.Join(", ", luzes.Select(l => l.name + " " + l.intensity.ToString("0.0")))})");
                    Check(acamp != null && acamp.LuzRadio != null && acamp.LuzRadio.enabled, "a luzinha do rádio ainda pisca");
                    var radio = baseGo.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "Modular Radio");
                    var mesa = baseGo.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "Table");
                    if (radio != null && mesa != null)
                    {
                        float baseRadio = radio.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.y), topo = mesa.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
                        Check(Mathf.Abs(baseRadio - topo) < 0.05f, $"o rádio está em cima da mesa ({baseRadio - topo:+0.00;-0.00} m)");
                        log.AppendLine($"  mesa: {mesa.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; }).size:F2}");
                    }
                    foreach (var n in new[] { "Large Tent 1", "Simple Large Tent 2", "Sleeping Bag 2", "Chair", "Bonfire", "Table", "Generator", "Modular Radio" })
                    {
                        var tr = baseGo.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == n);
                        if (tr != null) log.AppendLine($"  {n}: tamanho {tr.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; }).size:F2}");
                    }
                    // como aparece na câmera do jogo: o Cândido no meio do acampamento
                    if (acamp != null) { CamTest.Teleportar(fpc, acamp.ParadaFogueira + Vector3.up * 0.1f); UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>()?.Recentrar(); }
                    etapa = 10; marca = t;
                }
                break;

            case 10:
                if (t - marca < 1.5f) break;
                {
                    CamTest.Foto("final_acampamento_jogo");
                    var acamp = AcampamentoDaBase.Instance;
                    if (acamp != null)
                    {
                        CamTest.Teleportar(fpc, acamp.ParadaRadio + Vector3.up * 0.1f);
                        UnityEngine.Object.FindFirstObjectByType<CameraIsometrica>()?.Recentrar();
                    }
                    etapa = 11; marca = t;
                }
                break;

            case 11:
                if (t - marca < 1.5f) break;
                {
                    CamTest.Foto("final_acampamento_radio_jogo");
                    // vai até o portão e entra
                    var b = ChegadaBase.Instance.transform;
                    var fora = b.position + b.parent.forward * 2.5f;
                    var ter = Terrain.activeTerrain;
                    fora.y = ter.SampleHeight(fora) + ter.transform.position.y + 0.1f;
                    CamTest.Teleportar(fpc, fora);
                    ChegadaBase.Instance.Interagir();
                    etapa = 2; marca = t;
                }
                break;

            case 2:
                if (inicioCreditos > 0f && fotosCreditos < 2 && t - inicioCreditos > 3.5f + fotosCreditos * 3f)
                {
                    fotosCreditos++;
                    ScreenCapture.CaptureScreenshot(Path.GetFullPath($"Temp/TheRailway/final_creditos_{fotosCreditos}.png"));
                }
                if (ultimoMomento != "fim") break;
                Check(true, "a cena final chegou ao fim (créditos e volta ao menu)");
                Fim();
                break;
        }
    }

    private static void Wav(AudioClip c, string caminho)
    {
        var d = new float[c.samples * c.channels];
        c.GetData(d, 0);
        using (var w = new BinaryWriter(File.Create(caminho)))
        {
            int bytes = d.Length * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)c.channels); w.Write(c.frequency); w.Write(c.frequency * c.channels * 2); w.Write((short)(c.channels * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (var v in d) w.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32767f));
        }
        log.AppendLine($"  som salvo: {caminho} ({c.length:0.0} s)");
    }

    private static void Fim()
    {
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        ChegadaBase.Momento = null;
        ChegadaBase.Velocidade = ChegadaBase.VelocidadePadrao;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
