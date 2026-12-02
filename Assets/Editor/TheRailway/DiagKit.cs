using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Diagnóstico (só leitura): o que existe embaixo do kit "Survival" na cena aberta. Saída: Temp/TheRailway/diagkit.txt.</summary>
public static class DiagKit
{
    public static void Rodar()
    {
        var sb = new StringBuilder();
        var kits = Resources.FindObjectsOfTypeAll<GameObject>().Where(g => g.name == "Survival" && g.scene.IsValid()).ToList();
        sb.AppendLine($"objetos 'Survival' na cena: {kits.Count}");
        foreach (var k in kits)
        {
            sb.AppendLine($"== {k.name} ativo {k.activeInHierarchy}, filhos {k.transform.childCount}, prefab {PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(k)}");
            foreach (Transform c in k.transform) sb.AppendLine($"   {c.name} (ativo {c.gameObject.activeSelf})");
        }
        File.WriteAllText("Temp/TheRailway/diagkit.txt", sb.ToString());
    }
}
