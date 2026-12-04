using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// A máscara de gás do jogo (item no chão, no rosto do Cândido e ícone) usa o modelo gas-mask-psx-style
/// (Assets/CalebeAssets3D/gas-mask-psx-style) com o material dele. Refaz Resources/Itens/Mascara de Gas.
/// Roda junto com o comando "icones".
/// </summary>
public static class MascaraBuilder
{
    public const string Fbx = "Assets/CalebeAssets3D/gas-mask-psx-style/source/SM_Gas_Mask.fbx";
    public const string Mat = "Assets/CalebeAssets3D/gas-mask-psx-style/Materials/GasMask.mat";
    public const string Prefab = "Assets/Resources/Itens/Mascara de Gas.prefab";

    public static void Montar(StringBuilder log)
    {
        var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Mat);
        if (modelo == null) { log.AppendLine("AVISO: modelo da máscara não achado"); return; }
        var raiz = new GameObject("Mascara de Gas");
        try
        {
            var m = (GameObject)PrefabUtility.InstantiatePrefab(modelo, raiz.transform);
            PrefabUtility.UnpackPrefabInstance(m, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            if (mat != null) foreach (var r in m.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            // o centro da máscara na origem
            var rs = m.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            m.transform.position -= b.center;
            PrefabUtility.SaveAsPrefabAsset(raiz, Prefab);
            log.AppendLine($"máscara de gás: {Prefab} com o modelo novo ({b.size:F2} m)");
        }
        finally { Object.DestroyImmediate(raiz); }
    }
}
