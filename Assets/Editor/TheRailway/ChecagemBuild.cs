using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

/// <summary>
/// Confere se o jogo está pronto para o build sem gerar o build inteiro: compila os scripts como no
/// jogo final (Windows, sem o editor), garante que os shaders buscados pelo nome vão junto e lista as
/// configurações do player. Relatório: Temp/TheRailway/checagem_build.txt.
/// </summary>
public static class ChecagemBuild
{
    public static void Rodar()
    {
        var sb = new StringBuilder();
        Directory.CreateDirectory("Temp/TheRailway");

        // 1. scripts compilados como no build
        var erros = new StringBuilder();
        int nErros = 0, nAvisos = 0;
        void Log(string msg, string pilha, LogType t)
        {
            if (t == LogType.Error || t == LogType.Exception) { nErros++; if (nErros <= 15) erros.AppendLine("  " + msg); }
            else if (t == LogType.Warning && msg.Contains("warning CS")) nAvisos++;
        }
        Application.logMessageReceived += Log;
        var pasta = "Temp/TheRailway/compilacao_build";
        var r = PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings
        {
            target = BuildTarget.StandaloneWindows64,
            group = BuildTargetGroup.Standalone,
        }, pasta);
        Application.logMessageReceived -= Log;
        bool jogo = r.assemblies.Contains("Assembly-CSharp.dll");
        sb.AppendLine($"scripts do build (Windows): {(jogo && nErros == 0 ? "COMPILAM" : "COM ERRO")} - {r.assemblies.Count} assemblies, {nErros} erros");
        if (erros.Length > 0) sb.Append(erros);

        // 2. shaders buscados por nome (Shader.Find) precisam de um material no build
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        const string refMat = "Assets/Resources/Shaders/Referencia URP Unlit.mat";
        if (unlit != null && AssetDatabase.LoadAssetAtPath<Material>(refMat) == null)
        {
            Directory.CreateDirectory("Assets/Resources/Shaders");
            AssetDatabase.CreateAsset(new Material(unlit), refMat);
            AssetDatabase.SaveAssets();
            sb.AppendLine($"shader URP/Unlit: material de referência criado em {refMat} (vai junto no build)");
        }
        else sb.AppendLine($"shader URP/Unlit: {(unlit != null ? "já garantido no build" : "NÃO ACHADO")}");

        // 2b. a variante transparente do URP Lit (árvores que ficam transparentes na isométrica)
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        const string refLit = "Assets/Resources/Shaders/Referencia URP Lit Transparente.mat";
        if (lit != null && AssetDatabase.LoadAssetAtPath<Material>(refLit) == null)
        {
            Directory.CreateDirectory("Assets/Resources/Shaders");
            var m = new Material(lit);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            AssetDatabase.CreateAsset(m, refLit);
            AssetDatabase.SaveAssets();
            sb.AppendLine($"shader URP/Lit transparente: material de referência criado em {refLit}");
        }
        else sb.AppendLine($"shader URP/Lit transparente: {(lit != null ? "já garantido no build" : "NÃO ACHADO")}");

        // 3. cenas e player
        var cenas = EditorBuildSettings.scenes;
        sb.AppendLine($"cenas no build: {string.Join(", ", cenas.Where(c => c.enabled).Select(c => Path.GetFileNameWithoutExtension(c.path)))} " +
                      $"(todas existem: {cenas.Where(c => c.enabled).All(c => File.Exists(c.path))})");
        sb.AppendLine($"nome do jogo: \"{PlayerSettings.productName}\"; empresa: \"{PlayerSettings.companyName}\"; versão {PlayerSettings.bundleVersion}");
        var icones = PlayerSettings.GetIcons(UnityEditor.Build.NamedBuildTarget.Standalone, IconKind.Any);
        sb.AppendLine($"ícone: {(icones.Any(i => i != null) ? "tem" : "NÃO TEM (fica o ícone padrão do Unity)")}");
        sb.AppendLine($"tela: {PlayerSettings.fullScreenMode}, {PlayerSettings.defaultScreenWidth}x{PlayerSettings.defaultScreenHeight}; rodar em segundo plano: {PlayerSettings.runInBackground}");
        sb.AppendLine($"backend: {PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone)}; plataforma ativa: {EditorUserBuildSettings.activeBuildTarget}");
        sb.AppendLine($"build de desenvolvimento: {EditorUserBuildSettings.development}");
        File.WriteAllText("Temp/TheRailway/checagem_build.txt", sb.ToString());
    }
}
