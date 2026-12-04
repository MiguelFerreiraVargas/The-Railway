using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Corpo novo do Cândido (Retro PSX Character). O FBX original (Retro_PSX_Character.fbx, convertido do
/// Sketchfab) chega no Unity sem pele nem animações e deitado; o Candido_Rig.fbx é a mesma malha e os
/// mesmos pesos, em pé, com o esqueleto refeito no Blender (nomes que o CorpoAnimado conhece).
/// Este builder ajusta a importação (textura sem filtro, como PSX; sem animação, o CorpoAnimado anima),
/// cria o material e salva o prefab em Resources/Personagens/Candido, que o TrocaDoCorpo usa.
/// Comando "candido".
/// </summary>
public static class CandidoBuilder
{
    public const string Fbx = "Assets/CalebeAssets3D/ModeloCandido/Candido_Rig.fbx";
    public const string Textura = "Assets/CalebeAssets3D/ModeloCandido/images/CharacterOutfit.png";
    public const string Material = "Assets/CalebeAssets3D/ModeloCandido/Candido.mat";
    public const string Prefab = "Assets/Resources/Personagens/Candido.prefab";

    public static void Montar(StringBuilder log)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(Textura);
        if (ti.filterMode != FilterMode.Point || ti.mipmapEnabled)
        {
            ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false;
            ti.SaveAndReimport();
            log.AppendLine("textura: sem filtro (PSX)");
        }

        var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
        if (mi.importAnimation || mi.animationType != ModelImporterAnimationType.Generic || mi.isReadable)
        {
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            mi.isReadable = false;
            mi.SaveAndReimport();
            log.AppendLine("modelo: sem animação importada (o CorpoAnimado anima)");
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(Material);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Candido" };
            AssetDatabase.CreateAsset(mat, Material);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Textura));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", 0.12f);
        mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);

        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        try
        {
            go.name = "Candido";
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = mat;
            var animator = go.GetComponent<Animator>();
            if (animator != null) Object.DestroyImmediate(animator);
            Directory.CreateDirectory(Path.GetDirectoryName(Prefab));
            PrefabUtility.SaveAsPrefabAsset(go, Prefab);
            log.AppendLine("prefab salvo: " + Prefab);
        }
        finally { Object.DestroyImmediate(go); }
        AssetDatabase.SaveAssets();
    }
}
