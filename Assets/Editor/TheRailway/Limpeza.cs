using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Limpeza do projeto, em duas partes:
///  - o que deixa o JOGO pesado (só o que as cenas usam entra no build): texturas grandes demais,
///    sons sem compressão, componentes com script faltando e modelos sem LOD;
///  - o que deixa o PROJETO pesado sem fazer nada: amostras, cenas de demonstração, céus que não são usados,
///    arquivos-fonte (.blend, .pdf) e texturas soltas que nenhum material usa.
/// "limpeza:ver" só escreve o relatório; "limpeza:aplicar" faz. Tudo apagado está no git.
/// Relatório: Temp/TheRailway/limpeza.txt.
/// </summary>
public static class Limpeza
{
    private static readonly string[] Cenas = { "Assets/Scenes/Menu.unity", "Assets/Scenes/Prologo.unity", "Assets/Scenes/CenaPrincipal.unity" };

    // pastas e arquivos que não são do jogo (amostras, demonstrações, cenas velhas)
    private static readonly string[] SemUso =
    {
        "Assets/TutorialInfo", "Assets/Readme.asset",
        "Assets/Scenes/Menu_Antigo.unity", "Assets/Scenes/Teste save.unity", "Assets/Scenes/TesteM.unity",
        "Assets/msVFX_Free Smoke Effects Pack/Demo", "Assets/Mystery Studio/Easy Collider/Scene",
        "Assets/Packages/QuickOutline/Samples", "Assets/Packages/StarterAssets/FirstPersonController/Scenes",
        "Assets/AllSkyFree/_AllSkyFree_Documentation.pdf", "Assets/Packages/ArmsModel/ArmPrincipal.blend",
    };

    // onde dá para apagar o que as cenas não usam (fora daqui nada é apagado)
    private static readonly string[] PodaEm = { "Assets/AllSkyFree", "Assets/Models", "Assets/Packages/ArmsModel" };
    private static readonly string[] ExtensoesPoda = { ".png", ".jpg", ".jpeg", ".tga", ".psd", ".exr", ".tif", ".tiff", ".blend", ".pdf", ".unity", ".mat" };

    // scripts que nada usa (conferido: nenhuma cena, prefab ou script cita)
    private static readonly string[] ScriptsMortos =
    {
        "Assets/Scripts/DoorInteraction.cs", "Assets/Scripts/Itemdatabase.cs", "Assets/Scripts/Menu/LoadPanel.cs",
        "Assets/Scripts/Menu/MainMenuController.cs", "Assets/Scripts/MenuCard.cs", "Assets/Scripts/NarrativeTrigger.cs",
        "Assets/Scripts/Player/BarraSanidade.cs", "Assets/Scripts/Player/HotbarUI.cs", "Assets/Scripts/Player/InventoryUI.cs",
        "Assets/Editor/TheRailway/DiagTrem.cs", "Assets/Editor/TheRailway/TremFoto.cs", "Assets/Scripts/Combate/RodaDeArmas.cs",
    };

    public static void Rodar(bool aplicar)
    {
        var sb = new StringBuilder();
        Directory.CreateDirectory("Temp/TheRailway");
        // abre as cenas para limpar: nunca por cima de mudanças não salvas
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty) { File.WriteAllText("Temp/TheRailway/limpeza.txt", "PARADO: há cena com mudanças não salvas."); return; }
        sb.AppendLine(aplicar ? "== LIMPEZA (aplicando) ==" : "== LIMPEZA (só relatório) ==");
        long antes = TamanhoAssets();

        // --------------------------------------------------- 1. o que não é do jogo
        sb.AppendLine("\n-- amostras, demonstrações e cenas velhas --");
        foreach (var p in SemUso.Where(p => File.Exists(p) || Directory.Exists(p)))
        {
            sb.AppendLine($"  {Tam(p),7:0.0} MB  {p}");
            if (aplicar) AssetDatabase.DeleteAsset(p);
        }
        sb.AppendLine("\n-- scripts sem uso --");
        foreach (var p in ScriptsMortos.Where(File.Exists))
        {
            sb.AppendLine($"  {p}");
            if (aplicar) AssetDatabase.DeleteAsset(p);
        }

        // --------------------------------------------------- 2. o que as cenas não usam, nas pastas de terceiros
        var usados = Usados();
        var protegidos = Protegidos();
        sb.AppendLine("\n-- texturas, céus e arquivos-fonte que nada usa --");
        long poda = 0; int nPoda = 0;
        foreach (var pasta in PodaEm.Where(Directory.Exists))
            foreach (var f in Directory.GetFiles(pasta, "*", SearchOption.AllDirectories).Select(x => x.Replace('\\', '/')))
            {
                if (f.EndsWith(".meta") || !ExtensoesPoda.Contains(Path.GetExtension(f).ToLowerInvariant())) continue;
                if (usados.Contains(f) || protegidos.Contains(AssetDatabase.AssetPathToGUID(f)) || Citado(f)) continue;
                long t = new FileInfo(f).Length; poda += t; nPoda++;
                if (t > 2 * 1048576) sb.AppendLine($"  {t / 1048576f,7:0.0} MB  {f}");
                if (aplicar) AssetDatabase.DeleteAsset(f);
            }
        sb.AppendLine($"  (+ menores) total: {poda / 1048576f:0.0} MB em {nPoda} arquivos");
        if (aplicar) AssetDatabase.Refresh();

        // --------------------------------------------------- 3. o que pesa no jogo
        usados = Usados();
        sb.AppendLine("\n-- texturas usadas grandes demais (vão para no máximo 2048, com compressão) --");
        int nTex = 0;
        foreach (var p in usados)
        {
            if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
            if (p.Contains("/TextMesh Pro/") || ti.textureType == TextureImporterType.Sprite && !p.Contains("/Models/")) continue;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            int lado = tex != null ? Mathf.Max(tex.width, tex.height) : 0;
            bool grande = ti.maxTextureSize > 2048 && lado > 2048;
            bool semComp = ti.textureCompression == TextureImporterCompression.Uncompressed && lado >= 512;
            if (!grande && !semComp) continue;
            nTex++;
            sb.AppendLine($"  {lado,5}px  máx {ti.maxTextureSize,5}{(semComp ? "  sem compressão" : "")}  {p}");
            if (aplicar)
            {
                if (grande) ti.maxTextureSize = 2048;
                if (semComp) ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
        }
        sb.AppendLine($"  {nTex} texturas");

        sb.AppendLine("\n-- sons usados (comprimidos; os longos tocam em streaming) --");
        foreach (var p in usados)
        {
            if (!(AssetImporter.GetAtPath(p) is AudioImporter ai)) continue;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            float dur = clip != null ? clip.length : 0f;
            var s = ai.defaultSampleSettings;
            var tipo = dur > 20f ? AudioClipLoadType.Streaming : dur > 4f ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            bool muda = s.compressionFormat != AudioCompressionFormat.Vorbis || s.loadType != tipo || s.quality > 0.71f;
            sb.AppendLine($"  {dur,6:0.0} s  {new FileInfo(p).Length / 1048576f,6:0.0} MB  {s.compressionFormat}/{s.loadType} -> Vorbis/{tipo}  {p}");
            if (aplicar && muda)
            {
                s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.6f; s.loadType = tipo;
                ai.defaultSampleSettings = s;
                ai.SaveAndReimport();
            }
        }

        // --------------------------------------------------- 4. LOD nos modelos usados
        sb.AppendLine("\n-- LOD de malha (o Unity troca para uma malha mais simples de longe) --");
        var flag = typeof(ModelImporter).GetProperty("generateMeshLods", BindingFlags.Public | BindingFlags.Instance);
        sb.AppendLine(flag != null ? "  este Unity gera LOD de malha na importação (generateMeshLods)" : "  AVISO: este Unity não tem generateMeshLods");
        int nLod = 0;
        foreach (var p in usados)
        {
            if (!(AssetImporter.GetAtPath(p) is ModelImporter mi)) continue;
            var malhas = AssetDatabase.LoadAllAssetsAtPath(p).OfType<Mesh>().ToList();
            int tris = malhas.Sum(m => Tris(m));
            bool temPele = AssetDatabase.LoadAllAssetsAtPath(p).OfType<GameObject>().Any(g => g.GetComponentInChildren<SkinnedMeshRenderer>(true) != null);
            if (tris < 1500 || temPele) continue;
            bool ja = flag != null && (bool)flag.GetValue(mi);
            nLod++;
            sb.AppendLine($"  {tris,7} triângulos{(ja ? "  (já tem)" : "")}  {p}");
            if (aplicar && flag != null && !ja) { flag.SetValue(mi, true); mi.SaveAndReimport(); }
        }
        sb.AppendLine($"  {nLod} modelos");

        // --------------------------------------------------- 5. malhas com contorno precisam ser legíveis
        sb.AppendLine("\n-- modelos com contorno (o contorno lê a malha: Read/Write ligado) --");
        var legiveis = new HashSet<string>();
        foreach (var c in Cenas)
        {
            var cena = EditorSceneManager.OpenScene(c, OpenSceneMode.Single);
            foreach (var g in cena.GetRootGameObjects())
                foreach (var it in g.GetComponentsInChildren<Interagivel>(true).Where(i => !(i is TremInteragivel)))
                    foreach (var mf in it.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh != null && !mf.sharedMesh.isReadable) legiveis.Add(AssetDatabase.GetAssetPath(mf.sharedMesh));
            // os itens do kit de sobrevivência viram itens largados (copiados) e ganham contorno
            var kit = cena.GetRootGameObjects().FirstOrDefault(r => r.name == "Survival");
            if (kit != null) foreach (var mf in kit.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null && !mf.sharedMesh.isReadable) legiveis.Add(AssetDatabase.GetAssetPath(mf.sharedMesh));
        }
        foreach (var p in legiveis.Where(p => AssetImporter.GetAtPath(p) is ModelImporter))
        {
            sb.AppendLine($"  {p}");
            if (aplicar) { var mi = (ModelImporter)AssetImporter.GetAtPath(p); mi.isReadable = true; mi.SaveAndReimport(); }
        }

        // o trem inteiro não tem contorno (só a porta e o carvão, que são caixas-guia): sem cópia da malha na memória
        foreach (var p in new[] { "Assets/Models/steam-train.fbx", "Assets/Models/freight-train-car/source/vagon.fbx", "Assets/Models/metal-stairs/source/Modular_SciFi_SpaceStation_Set.fbx" })
            if (aplicar && AssetImporter.GetAtPath(p) is ModelImporter mt && mt.isReadable && !legiveis.Where(l => l != p).Contains(p)) { mt.isReadable = false; mt.SaveAndReimport(); }

        // --------------------------------------------------- 6. componentes com script faltando
        sb.AppendLine("\n-- componentes com script faltando (geravam milhares de avisos) --");
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid);
            if (!usados.Contains(p)) continue;
            var raiz = PrefabUtility.LoadPrefabContents(p);
            int n = raiz.GetComponentsInChildren<Transform>(true).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if (n > 0)
            {
                sb.AppendLine($"  {n} em {p}");
                if (aplicar)
                {
                    foreach (var t in raiz.GetComponentsInChildren<Transform>(true)) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                    PrefabUtility.SaveAsPrefabAsset(raiz, p);
                }
            }
            PrefabUtility.UnloadPrefabContents(raiz);
        }
        foreach (var c in Cenas)
        {
            var cena = EditorSceneManager.OpenScene(c, OpenSceneMode.Single);
            int n = 0;
            foreach (var g in cena.GetRootGameObjects())
                foreach (var t in g.GetComponentsInChildren<Transform>(true))
                {
                    int k = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                    if (k == 0) continue;
                    n += k;
                    if (aplicar) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                }
            if (n > 0)
            {
                sb.AppendLine($"  {n} na cena {c}");
                if (aplicar) { EditorSceneManager.MarkSceneDirty(cena); EditorSceneManager.SaveScene(cena); }
            }
        }
        EditorSceneManager.OpenScene("Assets/Scenes/CenaPrincipal.unity", OpenSceneMode.Single);

        if (aplicar) AssetDatabase.SaveAssets();
        long depois = TamanhoAssets();
        sb.AppendLine($"\npasta Assets: {antes / 1048576f:0} MB -> {depois / 1048576f:0} MB");
        Directory.CreateDirectory("Temp/TheRailway");
        File.WriteAllText("Temp/TheRailway/limpeza.txt", sb.ToString());
    }

    /// <summary>
    /// Apaga de uma pasta tudo o que o jogo não usa: fica o que as cenas usam, o que os montadores carregam
    /// pelo caminho exato (e o que isso puxa junto) e o que as configurações do projeto citam.
    /// Relatório: Temp/TheRailway/podar.txt.
    /// </summary>
    public static void PodarPasta(string pasta, bool aplicar)
    {
        var sb = new StringBuilder();
        Directory.CreateDirectory("Temp/TheRailway");
        // o executor de comandos manda o caminho em minúsculas: acha a grafia certa da pasta
        pasta = Directory.GetDirectories("Assets", "*", SearchOption.AllDirectories).Select(d => d.Replace('\\', '/'))
            .FirstOrDefault(d => string.Equals(d, pasta.TrimEnd('/'), System.StringComparison.OrdinalIgnoreCase)) ?? pasta;
        if (!Directory.Exists(pasta)) { File.WriteAllText("Temp/TheRailway/podar.txt", "pasta não existe: " + pasta); return; }
        for (int i = 0; i < UnityEditor.SceneManagement.EditorSceneManager.sceneCount; i++)
            if (UnityEditor.SceneManagement.EditorSceneManager.GetSceneAt(i).isDirty) { File.WriteAllText("Temp/TheRailway/podar.txt", "PARADO: há cena com mudanças não salvas."); return; }
        var fica = Usados();
        foreach (var cs in Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories))
            foreach (Match m in Regex.Matches(File.ReadAllText(cs), "\"(Assets/[^\"]+\\.[A-Za-z0-9]+)\""))
                if (File.Exists(m.Groups[1].Value))
                    foreach (var d in AssetDatabase.GetDependencies(m.Groups[1].Value, true)) fica.Add(d);
        // caminhos montados no código: Pasta + "/RetroWeaponsPack/..."
        foreach (var cs in Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories))
            foreach (Match m in Regex.Matches(File.ReadAllText(cs), "\"(/[^\"]+\\.[A-Za-z0-9]+)\""))
                foreach (var f in Directory.GetFiles(pasta, "*", SearchOption.AllDirectories).Select(x => x.Replace('\\', '/')))
                    if (f.EndsWith(m.Groups[1].Value))
                        foreach (var d in AssetDatabase.GetDependencies(f, true)) fica.Add(d);
        var protegidos = Protegidos();

        long apagado = 0, mantido = 0;
        sb.AppendLine($"== {pasta} ({(aplicar ? "apagando" : "só relatório")}) ==");
        sb.AppendLine("-- fica (o jogo usa) --");
        var apagar = new List<string>();
        foreach (var f in Directory.GetFiles(pasta, "*", SearchOption.AllDirectories).Select(x => x.Replace('\\', '/')).Where(x => !x.EndsWith(".meta")))
        {
            long t = new FileInfo(f).Length;
            if (fica.Contains(f) || protegidos.Contains(AssetDatabase.AssetPathToGUID(f))) { mantido += t; sb.AppendLine($"  {t / 1048576f,7:0.0} MB  {f}"); }
            else { apagado += t; apagar.Add(f); }
        }
        sb.AppendLine($"-- sai: {apagar.Count} arquivos, {apagado / 1048576f:0.0} MB (fica {mantido / 1048576f:0.0} MB) --");
        foreach (var f in apagar.OrderByDescending(x => new FileInfo(x).Length).Take(40)) sb.AppendLine($"  {new FileInfo(f).Length / 1048576f,7:0.0} MB  {f}");
        if (aplicar)
        {
            foreach (var f in apagar) AssetDatabase.DeleteAsset(f);
            // pastas que ficaram vazias
            foreach (var d in Directory.GetDirectories(pasta, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
                if (Directory.Exists(d) && !Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories).Any(x => !x.EndsWith(".meta")))
                    AssetDatabase.DeleteAsset(d.Replace('\\', '/'));
            AssetDatabase.Refresh();
        }
        File.WriteAllText("Temp/TheRailway/podar.txt", sb.ToString());
    }

    private static HashSet<string> Usados()
    {
        var u = new HashSet<string>(AssetDatabase.GetDependencies(Cenas, true));
        foreach (var r in Directory.GetDirectories("Assets", "Resources", SearchOption.AllDirectories))
            foreach (var f in Directory.GetFiles(r, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".meta")))
                foreach (var d in AssetDatabase.GetDependencies(f.Replace('\\', '/'), true)) u.Add(d);
        return u;
    }

    // GUIDs citados nas configurações do projeto (pipeline, cursor, ícones...) nunca são apagados
    private static HashSet<string> Protegidos()
    {
        var g = new HashSet<string>();
        foreach (var f in Directory.GetFiles("ProjectSettings", "*.asset"))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "guid: ([0-9a-f]{32})")) g.Add(m.Groups[1].Value);
        return g;
    }

    private static List<string> citados;
    // os montadores carregam alguns assets pelo caminho: esses ficam
    private static bool Citado(string f)
    {
        if (citados == null)
        {
            citados = new List<string>();
            foreach (var cs in Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(cs), "\"(Assets/[^\"]+)\""))
                    citados.Add(m.Groups[1].Value);
        }
        return citados.Any(c => f == c || (Path.HasExtension(c) == false && c.Length > 20 && f.StartsWith(c + "/")));
    }

    private static int Tris(Mesh m) { int t = 0; for (int i = 0; i < m.subMeshCount; i++) t += (int)m.GetIndexCount(i) / 3; return t; }
    private static float Tam(string p) => (File.Exists(p) ? new FileInfo(p).Length : Directory.GetFiles(p, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length)) / 1048576f;
    private static long TamanhoAssets() => Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
}
