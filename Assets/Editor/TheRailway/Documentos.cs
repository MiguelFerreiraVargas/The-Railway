using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Lista (comando "documentos") e corrige (comando "documentos:corrigir") os textos dos documentos de
/// leitura (Jornal) das cenas do jogo. As correções ficam na tabela Correcoes: trecho errado -> trecho certo.
/// Relatório: Temp/TheRailway/documentos.txt.
/// </summary>
public static class Documentos
{
    private static readonly string[] Cenas = { "Assets/Scenes/Prologo.unity", "Assets/Scenes/CenaPrincipal.unity" };
    private static readonly string[] Campos = { "nomeJornal", "data", "manchete", "corpo", "falaDepois" };

    /// <summary>Trecho errado -> trecho certo (aplicado em todos os campos de todos os documentos).</summary>
    public static readonly List<(string errado, string certo)> Correcoes = new List<(string, string)>
    {
        ("Não lembro do meu pai. Não lembro de nada.", "Não me lembro do meu pai. Não me lembro de nada."),
        ("Stockton-Darlington", "Stockton–Darlington"),
        ("Liverpool-Manchester", "Liverpool–Manchester"),
        ("George Stephenson - página", "George Stephenson — página"),
        ("Base -132 432 -22 - últimas", "Base -132 432 -22 — últimas"),
        (" - ", " — "),
    };

    public static void Rodar(bool corrigir)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty) { File.WriteAllText("Temp/TheRailway/documentos.txt", "PARADO: há cena com mudanças não salvas."); return; }
        int trocas = 0;
        foreach (var c in Cenas)
        {
            var cena = EditorSceneManager.OpenScene(c, OpenSceneMode.Single);
            sb.AppendLine($"######## {c}");
            bool mudou = false;
            foreach (var j in Object.FindObjectsByType<Jornal>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(j);
                sb.AppendLine($"=== {Caminho(j.transform)}");
                foreach (var campo in Campos)
                {
                    var p = so.FindProperty(campo);
                    if (p == null) continue;
                    string v = p.stringValue;
                    if (corrigir)
                        foreach (var (errado, certo) in Correcoes)
                            if (v.Contains(errado)) { v = v.Replace(errado, certo); trocas++; }
                    if (v != p.stringValue) { p.stringValue = v; mudou = true; }
                    sb.AppendLine($"[{campo}] {v}");
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (mudou) { EditorSceneManager.MarkSceneDirty(cena); EditorSceneManager.SaveScene(cena); sb.AppendLine("(cena salva)"); }
        }
        if (corrigir) sb.Insert(0, $"correções aplicadas: {trocas}\n");
        EditorSceneManager.OpenScene("Assets/Scenes/CenaPrincipal.unity", OpenSceneMode.Single);
        Directory.CreateDirectory("Temp/TheRailway");
        File.WriteAllText("Temp/TheRailway/documentos.txt", sb.ToString());
    }

    private static string Caminho(Transform t)
    {
        string s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }
}
