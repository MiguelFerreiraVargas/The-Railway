using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Diagnóstico (só leitura): abre o Prologo, lista as peças do banheiro, da cabine e o jogador
/// e tira fotos de pontos fixos. Comando "fotoprologo". Saída: Temp/TheRailway/fotoprologo.txt + fotoprologo_*.png.
/// </summary>
public static class PrologoFotos
{
    public static void Rodar()
    {
        var sb = new StringBuilder();
        var cena = EditorSceneManager.OpenScene("Assets/Scenes/Prologo.unity", OpenSceneMode.Single);

        var cc = Object.FindFirstObjectByType<CharacterController>();
        if (cc != null) sb.AppendLine($"jogador: altura {cc.height:0.00}, raio {cc.radius:0.00}, step {cc.stepOffset:0.00}, em {cc.transform.position:F2}");

        if (Camera.main != null)
        {
            sb.AppendLine($"== câmera {Camera.main.name} (mask {Camera.main.cullingMask})");
            foreach (var t in Camera.main.GetComponentsInChildren<Transform>(true))
            {
                var comps = string.Join(",", t.GetComponents<Component>().Select(c => c.GetType().Name));
                var luz = t.GetComponent<Light>();
                sb.AppendLine($"   {t.name} layer {LayerMask.LayerToName(t.gameObject.layer)} ativo {t.gameObject.activeSelf} [{comps}]" + (luz != null ? $" luz {luz.type} int {luz.intensity} alc {luz.range} on {luz.enabled}" : ""));
            }
        }
        foreach (var nome in new[] { "Banheiro" })
        {
            var g = GameObject.Find(nome);
            if (g == null) { sb.AppendLine($"{nome}: não achou"); continue; }
            sb.AppendLine($"== {nome}");
            foreach (var c in g.GetComponentsInChildren<Collider>(true))
                sb.AppendLine($"   {c.name} {(c.isTrigger ? "(gatilho)" : "")} {c.bounds.min:F2} -> {c.bounds.max:F2}");
        }
        foreach (var nome in new[] { "Fornalha", "Regulador", "Radio", "Pa de Carvao", "Pilha de Carvao" })
        {
            var g = GameObject.Find(nome);
            if (g != null) sb.AppendLine($"{nome}: {g.transform.position:F2}");
        }

        var banheiro = GameObject.Find("Banheiro");
        var forn = GameObject.Find("Fornalha");
        var reg = GameObject.Find("Regulador");
        if (banheiro != null)
        {
            var b = Limites(banheiro);
            Foto("fotoprologo_banheiro_fora", b.center + new Vector3(2.2f, 0.6f, 3.2f), b.center);
            Foto("fotoprologo_banheiro_dentro", b.center + new Vector3(0f, 0.4f, 0.75f), b.center + new Vector3(0f, -0.3f, -1f));
        }
        if (forn != null && reg != null)
        {
            var m = (forn.transform.position + reg.transform.position) / 2f;
            Foto("fotoprologo_cabine", m + new Vector3(-0.3f, 0.3f, -2.2f), m);
        }
        foreach (var (nome, alvo, de) in new[] {
            ("balde", "Balde", new Vector3(0.6f, 0.5f, -0.9f)),
            ("volante", "Valvula", new Vector3(0.5f, 0.3f, -1.2f)),
            ("regulador", "Regulador", new Vector3(0.3f, 0f, -1.4f)),
            ("fornalha", "Fornalha", new Vector3(0.3f, 0.1f, -1.4f)),
            ("chave", "Chave Inglesa", new Vector3(0.3f, 0.35f, -0.5f)),
            ("alavanca", "Alavanca do Regulador", new Vector3(0.2f, 0.45f, -0.6f)),
            ("carvao", "Carvão", new Vector3(1.5f, 1.6f, 2.6f)) })
        {
            var g = nome == "carvao" ? Object.FindFirstObjectByType<MonteDeCarvao>()?.gameObject : GameObject.Find(alvo);
            if (g == null) { sb.AppendLine($"foto {nome}: {alvo} não achado"); continue; }
            var c = Limites(g).center;
            Foto("fotoprologo_" + nome, c + de, c);
        }
        // a plataforma vista de trás (onde o jogador cai)
        Foto("fotoprologo_plataforma", new Vector3(-14f, 4f, -16f), new Vector3(-10f, 0.5f, -5f));

        File.WriteAllText("Temp/TheRailway/fotoprologo.txt", sb.ToString());
        EditorSceneManager.OpenScene("Assets/Scenes/CenaPrincipal.unity", OpenSceneMode.Single);
    }

    private static Bounds Limites(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    public static void Foto(string nome, Vector3 de, Vector3 para)
    {
        var go = new GameObject("Camera Foto");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f;
        go.transform.position = de; go.transform.LookAt(para);
        var luz = new GameObject("Luz Foto").AddComponent<Light>();
        luz.type = LightType.Point; luz.range = 8f; luz.intensity = 2f; luz.transform.position = de + Vector3.up * 0.5f;
        var rt = new RenderTexture(800, 500, 24);
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(800, 500, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 800, 500), 0, 0); tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes($"Temp/TheRailway/{nome}.png", tex.EncodeToPNG());
        cam.targetTexture = null; rt.Release();
        Object.DestroyImmediate(tex); Object.DestroyImmediate(go); Object.DestroyImmediate(luz.gameObject);
    }
}
