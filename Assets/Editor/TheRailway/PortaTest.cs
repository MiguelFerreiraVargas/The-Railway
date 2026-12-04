using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste em Play das portas (comando "portatest", ou "portatest:mercadinho" só as do mercadinho): para cada
/// porta automática ativa da CenaPrincipal, abre com o E, põe o Cândido 1,6 m de um lado e faz ele andar de
/// verdade (pelo controle) até 1,6 m do outro lado. Anota se passou, onde travou e em quais colisores
/// esbarrou. Relatório: Temp/TheRailway/portatest.txt.
/// </summary>
[InitializeOnLoad]
public static class PortaTest
{
    private const string Key = "TheRailway.PortaTest";
    private const string Relatorio = "Temp/TheRailway/portatest.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double inicio = -1;
    private static int etapa, falhas, idx, ida;
    private static float marca;
    private static List<PortaAutomatica> portas = new List<PortaAutomatica>();
    private static Vector3 de, para;
    private static readonly HashSet<string> esbarrou = new HashSet<string>();

    static PortaTest()
    {
        EditorApplication.playModeStateChanged += Mudou;
        if (SessionState.GetBool(Key, false) && EditorApplication.isPlaying) Comecar();
    }

    public static void Start(string filtro)
    {
        SessionState.SetString(Key + ".filtro", filtro ?? "");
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
            ModoCamera.MoverTeste = null;
            inicio = -1;
        }
    }

    private static void Comecar()
    {
        if (inicio >= 0) return;
        inicio = EditorApplication.timeSinceStartup;
        etapa = 0; falhas = 0; idx = 0; marca = 0f;
        log.Clear();
        log.AppendLine($"portatest ({DateTime.Now:HH:mm:ss})");
        EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string oque)
    {
        if (!ok) falhas++;
        log.AppendLine($"  [{(ok ? "OK" : "FALHOU")}] {oque}");
    }

    private static T Campo<T>(object o, string n) => (T)o.GetType().GetField(n, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(o);

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        float t = (float)EditorApplication.timeSinceStartup;
        if (t - inicio > 420) { log.AppendLine($"TEMPO ESGOTADO na porta {idx}"); Fim(); return; }
        if (LoadingScreen.IsLoading) return;
        var jog = GameObject.FindWithTag("Player");
        if (jog == null) return;
        var cc = jog.GetComponent<CharacterController>();

        switch (etapa)
        {
            case 0:
            {
                if (marca == 0f) { marca = t; return; }
                if (t - marca < 4f) return;
                string filtro = SessionState.GetString(Key + ".filtro", "");
                portas = UnityEngine.Object.FindObjectsByType<PortaAutomatica>(FindObjectsSortMode.None)
                    .Where(p => p.isActiveAndEnabled && !p.trancada && !p.abreSozinha)
                    .Where(p => string.IsNullOrEmpty(filtro) || p.GetComponentInParent<Estrutura>()?.name.ToLowerInvariant().Contains(filtro) == true)
                    .OrderBy(p => p.GetComponentInParent<Estrutura>()?.name).ThenBy(p => p.name).ToList();
                log.AppendLine($"  {portas.Count} portas");
                etapa = 1;
                return;
            }

            case 1: // prepara a próxima porta (ida = 0: de fora para dentro; 1: volta)
            {
                if (idx >= portas.Count) { Fim(); return; }
                var p = portas[idx];
                var pai = p.transform.parent;
                Vector3 centro = pai.TransformPoint(Campo<Vector3>(p, "centroLocal"));
                Vector3 normal = pai.TransformDirection(Campo<Vector3>(p, "normalLocal")); normal.y = 0f; normal.Normalize();
                float chao = Chao(centro, jog.transform.position.y);
                de = new Vector3(centro.x, chao, centro.z) + normal * 1.6f;
                para = new Vector3(centro.x, chao, centro.z) - normal * 1.6f;
                if (ida == 1) { var x = de; de = para; para = x; }
                if (cc != null) cc.enabled = false;
                jog.transform.position = de + Vector3.up * 0.05f;
                jog.transform.rotation = Quaternion.LookRotation((para - de).normalized);
                if (cc != null) cc.enabled = true;
                if (p.Fechada) p.Interagir(); // abre
                esbarrou.Clear();
                etapa = 2; marca = t;
                return;
            }

            case 2: // espera a porta abrir e anda
            {
                if (t - marca < 0.6f) return;
                var cam = Camera.main.transform;
                Vector3 f = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized, d = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
                Vector3 falta = para - jog.transform.position; falta.y = 0f;
                ModoCamera.MoverTeste = new Vector2(Vector3.Dot(falta.normalized, d), Vector3.Dot(falta.normalized, f));
                foreach (var c in Physics.OverlapCapsule(jog.transform.position + Vector3.up * 0.4f, jog.transform.position + Vector3.up * 1.4f, (cc != null ? cc.radius : 0.3f) + 0.06f, ~0, QueryTriggerInteraction.Ignore))
                    if (!c.transform.IsChildOf(jog.transform)) esbarrou.Add($"{c.name} ({c.GetType().Name}{(c.transform.parent != null ? ", em " + c.transform.parent.name : "")})");
                if (falta.magnitude > 0.35f && t - marca < 4.6f) return;
                ModoCamera.MoverTeste = Vector2.zero;
                var p = portas[idx];
                string casa = p.GetComponentInParent<Estrutura>()?.name ?? "-";
                bool passou = falta.magnitude <= 0.6f;
                Check(passou, $"{casa} / {p.name} {(ida == 0 ? "ida" : "volta")}: {(passou ? "passou" : $"TRAVOU a {falta.magnitude:0.0} m do destino")}" + (passou ? "" : $"; esbarrou em: {string.Join(", ", esbarrou.Take(6))}"));
                if (!passou) CamTest.Foto($"porta_travou_{idx}_{ida}");
                if (ida == 0) { ida = 1; etapa = 1; return; }
                ida = 0; idx++; etapa = 1;
                return;
            }
        }
    }

    private static float Chao(Vector3 p, float padrao)
    {
        var hits = Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
        return hits.Length > 0 ? hits.OrderBy(h => h.distance).First().point.y : padrao;
    }

    private static void Fim()
    {
        ModoCamera.MoverTeste = null;
        log.AppendLine(falhas == 0 ? "TUDO OK" : $"{falhas} FALHA(S)");
        File.WriteAllText(Relatorio, log.ToString());
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        inicio = -1;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
