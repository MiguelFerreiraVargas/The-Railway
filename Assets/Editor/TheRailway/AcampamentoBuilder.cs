using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Pacote PSX Forest Camping Props: cria os materiais (URP, sem filtro, com as texturas que vêm junto) e salva
/// o pacote como prefab em Resources/Acampamento/Camping, que o AcampamentoDaBase monta na base do fim da
/// linha em tempo de jogo (a CenaPrincipal não é salva de novo). Comando "acampamento"; o relatório lista o
/// tamanho de cada peça.
/// </summary>
public static class AcampamentoBuilder
{
    public const string Fbx = "Assets/CalebeAssets3D/PSX_Forest_Camping_Props_Pack/PSX_Forest_Camping_Props_Pack.fbx";
    public const string Pasta = "Assets/CalebeAssets3D/PSX_Forest_Camping_Props_Pack";
    public const string Prefab = "Assets/Resources/Acampamento/Camping.prefab";

    private static Material Mat(string nome, string textura)
    {
        string caminho = $"{Pasta}/{nome}.mat";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Pasta}/images/{textura}");
        var ti = (TextureImporter)AssetImporter.GetAtPath($"{Pasta}/images/{textura}");
        if (ti != null && (ti.filterMode != FilterMode.Point || ti.maxTextureSize > 1024))
        {
            ti.filterMode = FilterMode.Point; ti.maxTextureSize = 1024; ti.SaveAndReimport();
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Pasta}/images/{textura}");
        }
        var m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = nome }; AssetDatabase.CreateAsset(m, caminho); }
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.08f);
        // folhas de árvore e franjas: recorte pelo alfa
        m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cutoff", 0.4f);
        EditorUtility.SetDirty(m);
        return m;
    }

    public static void Montar(StringBuilder log)
    {
        var m1 = Mat("Camping 1", "Texture_Camping_1.png");
        var m2 = Mat("Camping 2", "Texture_Camping_2.png");
        // o contorno (QuickOutline) lê os vértices: a malha precisa ser legível no jogo
        var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
        if (!mi.isReadable || mi.importAnimation) { mi.isReadable = true; mi.importAnimation = false; mi.SaveAndReimport(); log.AppendLine("modelo: legível, sem animação"); }
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        try
        {
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "Camping";
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = mats[i] != null && mats[i].name.Contains("2") ? m2 : m1;
                r.sharedMaterials = mats;
            }
            // peças: os filhos do RootNode; o tamanho de cada uma em pé (sem a inclinação do arquivo)
            var raiz = go.GetComponentsInChildren<Transform>(true).First(t => t.name == "RootNode");
            foreach (Transform p in raiz)
            {
                var rs = p.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                var giro = Quaternion.FromToRotation(p.up, Vector3.up);
                var pts = rs.SelectMany(r => { var b = r.bounds; return new[] { b.min, b.max, new Vector3(b.min.x, b.min.y, b.max.z), new Vector3(b.max.x, b.max.y, b.min.z) }; }).Select(v => giro * v).ToList();
                var tam = new Vector3(pts.Max(v => v.x) - pts.Min(v => v.x), pts.Max(v => v.y) - pts.Min(v => v.y), pts.Max(v => v.z) - pts.Min(v => v.z));
                log.AppendLine($"  peça {p.name}: {tam.x:0.000} x {tam.y:0.000} x {tam.z:0.000}");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Prefab));
            PrefabUtility.SaveAsPrefabAsset(go, Prefab);
            log.AppendLine("prefab salvo: " + Prefab);
        }
        finally { Object.DestroyImmediate(go); }
        AssetDatabase.SaveAssets();
    }
}
