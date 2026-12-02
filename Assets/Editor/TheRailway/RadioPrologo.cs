using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Troca o rádio do prólogo (feito de caixas) pelo modelo Radio.fbx da pasta CalebeAssets3D, no mesmo lugar,
/// mantendo o RadioDoTrem e o colisor. Também tira uma foto de conferência. Comando "radioprologo[:giro]".
/// Relatório: Temp/TheRailway/radioprologo.txt.
/// </summary>
public static class RadioPrologo
{
    public const string Modelo = "Assets/CalebeAssets3D/Radio/Radio.fbx";
    public const float Largura = 0.45f;

    public static void Rodar(float giro)
    {
        var sb = new StringBuilder();
        Directory.CreateDirectory("Temp/TheRailway");
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
        {
            var s = EditorSceneManager.GetSceneAt(i);
            if (!s.isDirty || SoMarcada(s)) continue;
            File.WriteAllText("Temp/TheRailway/radioprologo.txt", "PARADO: há cena com mudanças não salvas: " + s.path); return;
        }
        var cena = EditorSceneManager.OpenScene("Assets/Scenes/Prologo.unity", OpenSceneMode.Single);
        var radio = Object.FindFirstObjectByType<RadioDoTrem>(FindObjectsInactive.Include);
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Modelo);
        if (radio == null || fbx == null) { File.WriteAllText("Temp/TheRailway/radioprologo.txt", $"não achou: rádio {radio != null}, modelo {fbx != null}"); return; }

        // tira o rádio antigo (caixas) e um modelo que já tenha sido posto antes
        foreach (Transform c in radio.transform.Cast<Transform>().ToList())
            if (c.name.StartsWith("Radio Caixa") || c.name.StartsWith("Radio Painel") || c.name == "Modelo do Radio") Object.DestroyImmediate(c.gameObject);

        Encaixar(radio.transform, fbx, giro);
        var b = Limites(radio.transform.Find("Modelo do Radio").gameObject);
        sb.AppendLine($"rádio trocado: {b.size:F2} m, giro {giro}");

        // foto de conferência, do lado da plataforma (de onde o jogador olha)
        var temp = new GameObject("Camera Foto Radio");
        var cam = temp.AddComponent<Camera>();
        cam.fieldOfView = 35f;
        var pos = radio.transform.position;
        temp.transform.position = pos + new Vector3(0.2f, 0.25f, -1.6f);
        temp.transform.LookAt(pos);
        var luz = new GameObject("Luz Foto Radio").AddComponent<Light>();
        luz.type = LightType.Point; luz.range = 5f; luz.intensity = 3f; luz.transform.position = temp.transform.position + Vector3.up * 0.5f;
        var rt = new RenderTexture(800, 500, 24);
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(800, 500, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 800, 500), 0, 0); tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes("Temp/TheRailway/radio_prologo.png", tex.EncodeToPNG());
        cam.targetTexture = null; rt.Release();
        Object.DestroyImmediate(tex); Object.DestroyImmediate(temp); Object.DestroyImmediate(luz.gameObject);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        sb.AppendLine("cena salva");
        EditorSceneManager.OpenScene("Assets/Scenes/CenaPrincipal.unity", OpenSceneMode.Single);
        File.WriteAllText("Temp/TheRailway/radioprologo.txt", sb.ToString());
    }

    /// <summary>Põe o modelo no lugar do rádio: centralizado no ponto, com a largura certa e a frente para a plataforma.</summary>
    public static void Encaixar(Transform radio, GameObject fbx, float giro)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx, radio);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = "Modelo do Radio";
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        go.transform.localRotation = Quaternion.identity;
        go.transform.rotation = Quaternion.Euler(0f, giro, 0f) * go.transform.rotation;
        var b = Limites(go);
        float maior = Mathf.Max(b.size.x, b.size.z);
        if (maior > 0.0001f) go.transform.localScale *= Largura / maior;
        b = Limites(go);
        go.transform.position += radio.position - b.center;
    }

    /// <summary>Cena marcada como suja mas igual à do disco (nada a perder ao reabrir).</summary>
    private static bool SoMarcada(UnityEngine.SceneManagement.Scene s)
    {
        if (string.IsNullOrEmpty(s.path)) return false;
        const string copia = "Temp/TheRailway/copia_cena.unity";
        EditorSceneManager.SaveScene(s, copia, true);
        return File.ReadAllText(copia).Replace("\r", "") == File.ReadAllText(s.path).Replace("\r", "");
    }

    private static Bounds Limites(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
