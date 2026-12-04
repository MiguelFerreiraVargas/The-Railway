using System;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Executa a configuração do menu sem precisar clicar em nada: quando o arquivo
/// Temp/TheRailway/comando.txt aparece, aplica a atmosfera na cena Menu, salva
/// e gera prévias em PNG em Temp/TheRailway/. Usado para iterar no visual.
/// Comandos: "apply" (aplica, salva e gera prévias) ou "preview" (só prévias).
/// </summary>
[InitializeOnLoad]
public static class MenuAutoRunner
{
    private const string Folder = "Temp/TheRailway";
    private const string CommandFile = Folder + "/comando.txt";
    private const string StatusFile = Folder + "/status.txt";
    private const string MenuScenePath = "Assets/Scenes/Menu.unity";

    private static double nextCheck;

    static MenuAutoRunner()
    {
        EditorApplication.update += Poll;
    }

    private static DateTime lastScriptWrite = DateTime.MinValue;

    /// <summary>
    /// Recompila sozinho quando um script do menu muda no disco, sem precisar
    /// trazer o Unity para frente (o Unity só atualiza ao ganhar foco).
    /// </summary>
    private static void RefreshIfScriptsChanged()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        DateTime newest = DateTime.MinValue;

        foreach (var dir in new[] { "Assets/Editor/TheRailway", "Assets/Scripts/Menu", "Assets/Scripts/Pause", "Assets/Scripts/Loading", "Assets/Scripts/Sobrevivencia", "Assets/Scripts/Prologo", "Assets/Scripts/SystemSave Menu" })
        {
            if (!Directory.Exists(dir)) continue;
            foreach (var file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                var t = File.GetLastWriteTimeUtc(file);
                if (t > newest) newest = t;
            }
        }

        if (lastScriptWrite == DateTime.MinValue)
        {
            lastScriptWrite = newest;
            return;
        }

        if (newest > lastScriptWrite)
        {
            lastScriptWrite = newest;
            AssetDatabase.Refresh();
        }
    }

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextCheck)
            return;

        nextCheck = EditorApplication.timeSinceStartup + 1.0;
        RefreshIfScriptsChanged();

        if (!File.Exists(CommandFile))
            return;

        // "parar" vale mesmo em Play (sai do Play que ficou aberto)
        if (EditorApplication.isPlaying && File.ReadAllText(CommandFile).Trim().ToLowerInvariant() == "parar")
        {
            File.Delete(CommandFile);
            EditorApplication.ExitPlaymode();
            return;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        string command = File.ReadAllText(CommandFile).Trim().ToLowerInvariant();

        if (command == "refresh")
        {
            File.Delete(CommandFile);
            AssetDatabase.Refresh();
            return;
        }

        if (command == "playtest")
        {
            File.Delete(CommandFile);
            MenuPlayTest.Start();
            return;
        }

        if (command == "murmurio")
        {
            File.Delete(CommandFile);
            var mlog = new StringBuilder();
            mlog.AppendLine($"comando: murmurio  ({DateTime.Now:HH:mm:ss})");
            try { GravarMurmurio(mlog); mlog.AppendLine("ok"); }
            catch (Exception e) { mlog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(mlog);
            return;
        }

        if (command == "movepause")
        {
            File.Delete(CommandFile);
            var mlog = new StringBuilder();
            const string oldPath = "Assets/Prefabs/Menu de Pausa.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(oldPath) != null &&
                AssetDatabase.LoadAssetAtPath<GameObject>(PauseMenuBuilder.PrefabPath) == null)
            {
                string error = AssetDatabase.MoveAsset(oldPath, PauseMenuBuilder.PrefabPath);
                mlog.AppendLine(string.IsNullOrEmpty(error) ? "movido para " + PauseMenuBuilder.PrefabPath : "ERRO ao mover: " + error);
            }
            else
            {
                mlog.AppendLine("nada a mover (já está em " + PauseMenuBuilder.PrefabPath + "?) existe: " +
                                (AssetDatabase.LoadAssetAtPath<GameObject>(PauseMenuBuilder.PrefabPath) != null));
            }
            mlog.AppendLine("ok");
            WriteStatus(mlog);
            return;
        }

        if (command == "prefabtest")
        {
            File.Delete(CommandFile);
            PausePrefabTest.Start();
            return;
        }

        if (command == "jogador" || command.StartsWith("jogadorinstall"))
        {
            File.Delete(CommandFile);
            var jlog = new StringBuilder();
            jlog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            bool sujo = false;
            if (command != "jogador") // criar o prefab não mexe em cenas; instalar sim
                for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                    if (EditorSceneManager.GetSceneAt(i).isDirty) { jlog.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas."); sujo = true; }
            if (!sujo)
            {
                try
                {
                    if (command == "jogador") { SistemaJogadorBuilder.Build(jlog); SistemaJogadorBuilder.Capture(jlog); }
                    else
                    {
                        SistemaJogadorBuilder.InstallInScene(PauseMenuBuilder.MainScenePath, jlog);
                        SistemaJogadorBuilder.InstallInScene(PauseMenuBuilder.TestScenePath, jlog);
                    }
                    jlog.AppendLine("ok");
                }
                catch (Exception e) { jlog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            }
            WriteStatus(jlog);
            return;
        }

        if (command == "arte")
        {
            File.Delete(CommandFile);
            var alog = new StringBuilder();
            try { ArteInspetor.Gerar(alog); alog.AppendLine("ok"); }
            catch (Exception e) { alog.AppendLine("ERRO: " + e); }
            WriteStatus(alog);
            return;
        }

        if (command == "menutest")
        {
            File.Delete(CommandFile);
            MenuJogarTest.Start();
            return;
        }

        if (command == "prologotest")
        {
            File.Delete(CommandFile);
            PrologoPlayTest.Start();
            return;
        }

        if (command == "gifs")
        {
            File.Delete(CommandFile);
            ArmasPlayTest.FazerGifs();
            WriteStatus(new StringBuilder("gifs refeitos"));
            return;
        }

        if (command.StartsWith("radioprologo"))
        {
            File.Delete(CommandFile);
            float giro = command.Contains(":") ? float.Parse(command.Substring(command.IndexOf(':') + 1), System.Globalization.CultureInfo.InvariantCulture) : 0f;
            RadioPrologo.Rodar(giro);
            return;
        }

        if (command == "copiacena")
        {
            File.Delete(CommandFile);
            var cena = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(cena, "Temp/TheRailway/copia_cena.unity", true);
            File.WriteAllText("Temp/TheRailway/copiacena.txt", cena.path + " dirty " + cena.isDirty);
            return;
        }

        if (command.StartsWith("prologolayout"))
        {
            File.Delete(CommandFile);
            var partes = command.Split(':');
            if (partes.Length >= 3)
            {
                PrologoBuilder.GiroVaso = float.Parse(partes[1], System.Globalization.CultureInfo.InvariantCulture);
                PrologoBuilder.GiroPia = float.Parse(partes[2], System.Globalization.CultureInfo.InvariantCulture);
            }
            var sbl = new StringBuilder();
            PrologoBuilder.AjustarLayout(sbl);
            PrologoFotos.Rodar();
            File.WriteAllText("Temp/TheRailway/prologolayout.txt", sbl.ToString());
            return;
        }

        if (command == "prologoassets")
        {
            File.Delete(CommandFile);
            var sba = new StringBuilder();
            PrologoBuilder.MelhorarAssets(sba);
            File.WriteAllText("Temp/TheRailway/prologoassets.txt", sba.ToString());
            return;
        }

        if (command == "eventos")
        {
            File.Delete(CommandFile);
            var sbe = new StringBuilder();
            try { SistemasBuilder.SoEventos(sbe); } catch (System.Exception e) { sbe.AppendLine("ERRO: " + e); }
            File.WriteAllText("Temp/TheRailway/eventos.txt", sbe.ToString());
            return;
        }

        if (command == "icones")
        {
            File.Delete(CommandFile);
            var sbi = new StringBuilder();
            try
            {
                // modelos que o jogo carrega por Resources (máscara no rosto e no chão)
                MascaraBuilder.Montar(sbi);
                IconesDosItens.Rodar(sbi); sbi.AppendLine("ok");
            } catch (Exception e) { sbi.AppendLine("ERRO: " + e); }
            File.WriteAllText("Temp/TheRailway/icones.txt", sbi.ToString());
            return;
        }

        if (command == "virustest")
        {
            File.Delete(CommandFile);
            VirusTest.Start();
            return;
        }

        if (command == "pegartest")
        {
            File.Delete(CommandFile);
            PegarTest.Start();
            return;
        }

        if (command == "prologocasa")
        {
            File.Delete(CommandFile);
            PrologoCasaTest.Start();
            return;
        }

        if (command == "prologoiso")
        {
            File.Delete(CommandFile);
            var pl = new StringBuilder();
            try { PrologoIso.Converter(pl); } catch (Exception e) { pl.AppendLine("ERRO: " + e); }
            File.WriteAllText("Temp/TheRailway/prologoiso.txt", pl.ToString());
            return;
        }

        if (command == "diagtrem")
        {
            File.Delete(CommandFile);
            try { DiagCasas.Trem(); } catch (Exception e) { File.WriteAllText("Temp/TheRailway/diagtrem.txt", "ERRO: " + e); }
            return;
        }

        if (command == "diagcasas")
        {
            File.Delete(CommandFile);
            try { DiagCasas.Rodar(); } catch (Exception e) { File.WriteAllText("Temp/TheRailway/diagcasas.txt", "ERRO: " + e); }
            return;
        }

        if (command == "paginas")
        {
            File.Delete(CommandFile);
            DiagPaginas.Rodar();
            return;
        }

        if (command == "fotobiscoito")
        {
            File.Delete(CommandFile);
            var sbf = new StringBuilder();
            int k = 0;
            foreach (var it in UnityEngine.Object.FindObjectsByType<ItemColetavel>(FindObjectsSortMode.None))
            {
                if (it.ItemId != "biscoito" || k >= 2) continue;
                var c = it.GetComponent<Renderer>().bounds.center;
                PrologoFotos.Foto($"biscoito_{++k}", c + it.transform.right * 0.28f + it.transform.forward * 0.22f + Vector3.up * 0.26f, c);
                sbf.AppendLine($"{it.name} em {c:F2}, colisor {it.GetComponent<BoxCollider>()?.size:F2}");
            }
            File.WriteAllText("Temp/TheRailway/fotobiscoito.txt", sbf.ToString());
            return;
        }

        if (command == "fotopacote")
        {
            File.Delete(CommandFile);
            try { PacoteDeBiscoito.Foto(); File.WriteAllText("Temp/TheRailway/fotopacote.txt", "ok"); }
            catch (System.Exception e) { File.WriteAllText("Temp/TheRailway/fotopacote.txt", "ERRO: " + e); }
            return;
        }

        if (command == "biscoito")
        {
            File.Delete(CommandFile);
            var sbb = new StringBuilder();
            try { PacoteDeBiscoito.Rodar(sbb); } catch (System.Exception e) { sbb.AppendLine("ERRO: " + e); }
            File.WriteAllText("Temp/TheRailway/biscoito.txt", sbb.ToString());
            return;
        }

        if (command == "fotoprologo")
        {
            File.Delete(CommandFile);
            PrologoFotos.Rodar();
            return;
        }

        if (command == "diagkit")
        {
            File.Delete(CommandFile);
            DiagKit.Rodar();
            return;
        }

        if (command == "documentos" || command == "documentos:corrigir")
        {
            File.Delete(CommandFile);
            Documentos.Rodar(command == "documentos:corrigir");
            return;
        }

        if (command == "checagembuild")
        {
            File.Delete(CommandFile);
            ChecagemBuild.Rodar();
            return;
        }

        if (command == "perftest")
        {
            File.Delete(CommandFile);
            PerfTest.Start();
            return;
        }

        if (command.StartsWith("podar:ver:") || command.StartsWith("podar:aplicar:"))
        {
            File.Delete(CommandFile);
            bool aplicar = command.StartsWith("podar:aplicar:");
            Limpeza.PodarPasta(command.Substring(command.IndexOf(':', 6) + 1).Trim(), aplicar);
            return;
        }

        if (command == "limpeza:ver" || command == "limpeza:aplicar")
        {
            File.Delete(CommandFile);
            Limpeza.Rodar(command == "limpeza:aplicar");
            WriteStatus(new StringBuilder("limpeza feita: Temp/TheRailway/limpeza.txt"));
            return;
        }

        if (command == "auditoria")
        {
            File.Delete(CommandFile);
            Auditoria.Rodar();
            return;
        }

        if (command == "tremtest")
        {
            File.Delete(CommandFile);
            TremTest.Start();
            return;
        }

        if (command == "fogueirafix")
        {
            File.Delete(CommandFile);
            var flog = new StringBuilder();
            flog.AppendLine($"comando: fogueirafix  ({DateTime.Now:HH:mm:ss})");
            if (EditorSceneManager.GetActiveScene().path != IsometricoBuilder.ScenePath) EditorSceneManager.OpenScene(IsometricoBuilder.ScenePath, OpenSceneMode.Single);
            SistemasBuilder.EndireitarFogueira(flog);
            flog.AppendLine("ok");
            WriteStatus(flog);
            return;
        }

        if (command == "limitetest")
        {
            File.Delete(CommandFile);
            LimiteTest.Start();
            return;
        }

        if (command == "musicatest")
        {
            File.Delete(CommandFile);
            MusicaTest.Start();
            return;
        }

        if (command.StartsWith("diagcolisores:"))
        {
            File.Delete(CommandFile);
            var dl = new StringBuilder();
            dl.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            try { DiagColisores.Rodar(command.Substring(14).Trim(), dl); dl.AppendLine("ok"); }
            catch (Exception e) { dl.AppendLine("ERRO: " + e); }
            WriteStatus(dl);
            return;
        }

        if (command == "principalarrumar")
        {
            File.Delete(CommandFile);
            var pa = new StringBuilder();
            pa.AppendLine($"comando: principalarrumar  ({DateTime.Now:HH:mm:ss})");
            try { PrincipalArrumar.Rodar(pa); pa.AppendLine("ok"); }
            catch (Exception e) { pa.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(pa);
            return;
        }

        if (command == "prologoarrumar")
        {
            File.Delete(CommandFile);
            var pl = new StringBuilder();
            pl.AppendLine($"comando: prologoarrumar  ({DateTime.Now:HH:mm:ss})");
            try { PrologoArrumar.Rodar(pl); pl.AppendLine("ok"); }
            catch (Exception e) { pl.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(pl);
            return;
        }

        if (command.StartsWith("arvore:"))
        {
            File.Delete(CommandFile);
            var al = new StringBuilder();
            var partes = File.Exists(CommandFile) ? new string[0] : command.Substring(7).Split(':');
            al.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            try { DiagArvore.Rodar(partes[0], partes[1], al); al.AppendLine("ok"); }
            catch (Exception e) { al.AppendLine("ERRO: " + e); }
            WriteStatus(al);
            return;
        }

        if (command.StartsWith("perfdiag:"))
        {
            File.Delete(CommandFile);
            PerfDiag.Start(command.Substring(9).Trim());
            return;
        }

        if (command.StartsWith("passeio:"))
        {
            File.Delete(CommandFile);
            PasseioTest.Start(command.Substring(8).Trim());
            return;
        }

        if (command == "moveistest")
        {
            File.Delete(CommandFile);
            MoveisTest.Start();
            return;
        }

        if (command == "moveis")
        {
            File.Delete(CommandFile);
            var ml = new StringBuilder();
            ml.AppendLine($"comando: moveis  ({DateTime.Now:HH:mm:ss})");
            try { MoveisBuilder.Montar(ml); ml.AppendLine("ok"); }
            catch (Exception e) { ml.AppendLine("ERRO: " + e); Debug.LogException(e); }
            for (int i = 0; i < EditorSceneManager.sceneCount; i++) ml.AppendLine($"cena {EditorSceneManager.GetSceneAt(i).name}: alterada {EditorSceneManager.GetSceneAt(i).isDirty}");
            WriteStatus(ml);
            return;
        }

        if (command == "acampamento")
        {
            File.Delete(CommandFile);
            var alog = new StringBuilder();
            alog.AppendLine($"comando: acampamento  ({DateTime.Now:HH:mm:ss})");
            try { AcampamentoBuilder.Montar(alog); alog.AppendLine("ok"); }
            catch (Exception e) { alog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(alog);
            return;
        }

        if (command.StartsWith("girarprefab:"))
        {
            File.Delete(CommandFile);
            var gl = new StringBuilder();
            gl.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            try
            {
                var ps = File.Exists(CommandFile) ? null : command.Substring(12).Split(':');
                JogoArrumar.GirarPrefab(ps[0], ps[1][0], float.Parse(ps[2], System.Globalization.CultureInfo.InvariantCulture), gl);
                gl.AppendLine("ok");
            }
            catch (Exception e) { gl.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(gl);
            return;
        }

        if (command == "mobiliarcasas" || command == "mobiliarcasas:refazer")
        {
            File.Delete(CommandFile);
            var ml = new StringBuilder();
            ml.AppendLine($"comando: mobiliarcasas  ({DateTime.Now:HH:mm:ss})");
            try { MobiliarCasas.Rodar(command.EndsWith("refazer"), ml); ml.AppendLine("ok"); }
            catch (Exception e) { ml.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(ml);
            return;
        }

        if (command.StartsWith("fatiarcasas"))
        {
            File.Delete(CommandFile);
            var fl = new StringBuilder();
            fl.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            try { var ps = command.Split(':'); FatiarCasas.Rodar(ps.Length > 1 && ps[1] == "desfazer", ps.Length > 2 ? ps[2] : ps.Length > 1 && ps[1] != "desfazer" ? ps[1] : "", fl); fl.AppendLine("ok"); }
            catch (Exception e) { fl.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(fl);
            return;
        }

        if (command.StartsWith("casazomboid:"))
        {
            File.Delete(CommandFile);
            var zl = new StringBuilder();
            zl.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            try { CasaZomboid.Rodar(command.Substring(12).Trim(), zl); zl.AppendLine("ok"); } catch (Exception e) { zl.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(zl);
            return;
        }

        if (command == "folhamoveis")
        {
            File.Delete(CommandFile);
            var fl2 = new StringBuilder();
            string V = "Assets/CalebeAssets3D/VNB - Home Set/Prefabs/";
            var lista = new[] { "Livingroom/Sofa", "Livingroom/Chair 2", "Livingroom/Coffee Table", "Gaming Room/TV 1", "Livingroom/Modern Shelves", "Livingroom/Dining Table", "Livingroom/Chair", "Kitchen/Counter (Connected)", "Kitchen/Counter (Connected - Sink)", "Kitchen/Fridge", "Kitchen/Oven", "Bedroom/2P Bed", "Bedroom/1P Bed", "Bedroom/Bed Table", "Bedroom/Wardrobe", "Bedroom/Drawer 1", "Bathroom/Toilet", "Bathroom/Sink", "Bathroom/Bathtub", "Decoration/Rug Tile", "Decoration/Plant Deco 1", "Decoration/Painting 1", "Building/Windows/Window 1", "Building/Door 1" }.Select(n => V + n + ".prefab").ToArray();
            try { JogoArrumar.Folha(lista, Path.Combine(Folder, "folha_moveis.png"), fl2); fl2.AppendLine("ok"); } catch (Exception e) { fl2.AppendLine("ERRO: " + e); }
            WriteStatus(fl2);
            return;
        }

        if (command == "casafotos")
        {
            File.Delete(CommandFile);
            CasaFotosTest.Start();
            return;
        }

        if (command == "diagpassagem" || command == "diagpassagem:tirar")
        {
            File.Delete(CommandFile);
            var pl = new StringBuilder();
            pl.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            try { JogoArrumar.DiagPassagem(command.EndsWith("tirar"), pl); pl.AppendLine("ok"); } catch (Exception e) { pl.AppendLine("ERRO: " + e); }
            WriteStatus(pl);
            return;
        }

        if (command == "diagmoveis")
        {
            File.Delete(CommandFile);
            var dl2 = new StringBuilder();
            try { JogoArrumar.DiagMoveis(dl2); dl2.AppendLine("ok"); } catch (Exception e) { dl2.AppendLine("ERRO: " + e); }
            WriteStatus(dl2);
            return;
        }

        if (command == "jogoarrumar")
        {
            File.Delete(CommandFile);
            var jl = new StringBuilder();
            jl.AppendLine($"comando: jogoarrumar  ({DateTime.Now:HH:mm:ss})");
            try { JogoArrumar.Rodar(jl); jl.AppendLine("ok"); }
            catch (Exception e) { jl.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(jl);
            return;
        }

        if (command == "otimizar" || command.StartsWith("otimizar:"))
        {
            File.Delete(CommandFile);
            var clog = new StringBuilder();
            clog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            try { Otimizacoes.Rodar(command.Contains(":") ? command.Substring(command.IndexOf(':') + 1) : "", clog); clog.AppendLine("ok"); }
            catch (Exception e) { clog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(clog);
            return;
        }

        if (command == "candido")
        {
            File.Delete(CommandFile);
            var clog = new StringBuilder();
            clog.AppendLine($"comando: candido  ({DateTime.Now:HH:mm:ss})");
            try { CandidoBuilder.Montar(clog); clog.AppendLine("ok"); }
            catch (Exception e) { clog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(clog);
            return;
        }

        if (command == "portatest" || command.StartsWith("portatest:"))
        {
            File.Delete(CommandFile);
            PortaTest.Start(command.Contains(":") ? command.Substring(command.IndexOf(':') + 1) : "");
            return;
        }

        if (command == "gestotest")
        {
            File.Delete(CommandFile);
            GestoTest.Start();
            return;
        }

        if (command == "hudtest")
        {
            File.Delete(CommandFile);
            HudTest.Start();
            return;
        }

        if (command == "mascaratest")
        {
            File.Delete(CommandFile);
            MascaraTest.Start();
            return;
        }

        if (command == "viagemtest")
        {
            File.Delete(CommandFile);
            ViagemTest.Start();
            return;
        }

        if (command == "instanciatest")
        {
            File.Delete(CommandFile);
            InstanciaTest.Start();
            return;
        }

        if (command == "acordartest")
        {
            File.Delete(CommandFile);
            AcordarTest.Start();
            return;
        }

        if (command == "corpotest")
        {
            File.Delete(CommandFile);
            CorpoTest.Start();
            return;
        }

        if (command == "ocultartest")
        {
            File.Delete(CommandFile);
            OcultarTest.Start();
            return;
        }

        if (command == "mapatest")
        {
            File.Delete(CommandFile);
            MapaTest.Start();
            return;
        }

        if (command == "finaltest")
        {
            File.Delete(CommandFile);
            FinalTest.Start();
            return;
        }

        if (command == "arvoretest")
        {
            File.Delete(CommandFile);
            ArvoreTest.Start();
            return;
        }

        if (command == "chaotest")
        {
            File.Delete(CommandFile);
            ChaoTest.Start();
            return;
        }

        if (command == "subirtest")
        {
            File.Delete(CommandFile);
            SubirTest.Start();
            return;
        }

        if (command == "eventostest")
        {
            File.Delete(CommandFile);
            EventosTest.Start();
            return;
        }

        if (command == "posearmas")
        {
            File.Delete(CommandFile);
            PoseArmasTest.Start();
            return;
        }

        if (command == "copatest")
        {
            File.Delete(CommandFile);
            CopaTest.Start();
            return;
        }

        if (command == "camtest")
        {
            File.Delete(CommandFile);
            CamTest.Start();
            return;
        }

        if (command == "funcs")
        {
            File.Delete(CommandFile);
            FuncTest.Start();
            return;
        }

        if (command == "savetest")
        {
            File.Delete(CommandFile);
            SaveTest.Start();
            return;
        }

        if (command == "previacalebe")
        {
            File.Delete(CommandFile);
            var clog = new StringBuilder();
            try { AssetsCalebe.Montar(clog); AssetsCalebe.Previa(clog, AssetsCalebe.PrefabsMontados()); clog.AppendLine("ok"); }
            catch (Exception e) { clog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(clog);
            return;
        }

        if (command == "calebe")
        {
            // modelos da pasta CalebeAssets3D no jogo: carvão do prólogo, móveis/tralha das estruturas e armas
            File.Delete(CommandFile);
            var clog = new StringBuilder();
            clog.AppendLine($"comando: calebe  ({DateTime.Now:HH:mm:ss})");
            try
            {
                AssetsCalebe.Montar(clog);
                var pro = EditorSceneManager.OpenScene(PrologoBuilder.ScenePath, OpenSceneMode.Single);
                clog.AppendLine($"prólogo: {AssetsCalebe.CarvaoNaCena()} pedras viraram carvão escaneado");
                EditorSceneManager.MarkSceneDirty(pro); EditorSceneManager.SaveScene(pro);
                EstruturasBuilder.Construir(clog);
                SistemasBuilder.Construir(clog);
                clog.AppendLine("ok");
            }
            catch (Exception e) { clog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(clog);
            return;
        }

        if (command == "armastest")
        {
            File.Delete(CommandFile);
            ArmasPlayTest.Start();
            return;
        }

        if (command == "isotest")
        {
            File.Delete(CommandFile);
            IsometricoPlayTest.Start();
            return;
        }

        if (command == "dx11")
        {
            File.Delete(CommandFile);
            var glog = new StringBuilder();
            glog.AppendLine($"comando: dx11  ({DateTime.Now:HH:mm:ss})");
            try
            {
                foreach (var alvo in new[] { BuildTarget.StandaloneWindows64, BuildTarget.StandaloneWindows })
                {
                    PlayerSettings.SetUseDefaultGraphicsAPIs(alvo, false);
                    PlayerSettings.SetGraphicsAPIs(alvo, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
                    glog.AppendLine($"{alvo}: {string.Join(", ", PlayerSettings.GetGraphicsAPIs(alvo))}");
                }
                AssetDatabase.SaveAssets();
                glog.AppendLine("editor agora: " + SystemInfo.graphicsDeviceType + " (vale depois de reiniciar o Unity)");
                glog.AppendLine("ok");
            }
            catch (Exception e) { glog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(glog);
            return;
        }

        if (command == "mundo")
        {
            File.Delete(CommandFile);
            var wlog = new StringBuilder();
            wlog.AppendLine($"comando: mundo  ({DateTime.Now:HH:mm:ss})");
            bool sujo = false;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) { wlog.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas."); sujo = true; }
            if (!sujo)
            {
                string voltar = EditorSceneManager.GetActiveScene().path;
                try { MundoBuilder.Preparar(wlog); wlog.AppendLine("ok"); }
                catch (Exception e) { wlog.AppendLine("ERRO: " + e); Debug.LogException(e); }
                finally
                {
                    if (!string.IsNullOrEmpty(voltar) && voltar != IsometricoBuilder.ScenePath && File.Exists(voltar))
                        EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
                }
            }
            WriteStatus(wlog);
            return;
        }

        if (command == "estruturas" || command == "estruturasfoto")
        {
            File.Delete(CommandFile);
            var elog = new StringBuilder();
            elog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            bool sujo = false;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) { elog.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas."); sujo = true; }
            if (!sujo)
            {
                string voltar = EditorSceneManager.GetActiveScene().path;
                try
                {
                    if (command == "estruturas") EstruturasBuilder.Construir(elog);
                    EstruturasBuilder.Capturar(elog);
                    elog.AppendLine("ok");
                }
                catch (Exception e) { elog.AppendLine("ERRO: " + e); Debug.LogException(e); }
                finally
                {
                    if (!string.IsNullOrEmpty(voltar) && voltar != IsometricoBuilder.ScenePath && File.Exists(voltar))
                        EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
                }
            }
            WriteStatus(elog);
            return;
        }

        if (command == "isometrica")
        {
            File.Delete(CommandFile);
            var ilog = new StringBuilder();
            ilog.AppendLine($"comando: isometrica  ({DateTime.Now:HH:mm:ss})");
            bool sujo = false;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) { ilog.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas."); sujo = true; }
            if (!sujo)
            {
                string voltar = EditorSceneManager.GetActiveScene().path;
                try { IsometricoBuilder.Instalar(ilog); ilog.AppendLine("ok"); }
                catch (Exception e) { ilog.AppendLine("ERRO: " + e); Debug.LogException(e); }
                finally
                {
                    if (!string.IsNullOrEmpty(voltar) && voltar != IsometricoBuilder.ScenePath && File.Exists(voltar))
                        EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
                }
            }
            WriteStatus(ilog);
            return;
        }

        if (command.StartsWith("previacasa"))
        {
            File.Delete(CommandFile);
            var mlog = new StringBuilder();
            mlog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            string caminhoCasa = command.Contains(":") ? command.Substring(command.IndexOf(':') + 1).Trim() : "Assets/Models/CASAS/old-russian-house (1)/source/Dom.fbx";
            try { PreviaCasa(caminhoCasa, mlog); mlog.AppendLine("ok"); }
            catch (Exception e) { mlog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(mlog);
            return;
        }

        if (command == "descartar")
        {
            // recarrega do disco a cena aberta (joga fora mudanças que um builder deixou pela metade)
            File.Delete(CommandFile);
            var xlog = new StringBuilder();
            string atual = EditorSceneManager.GetActiveScene().path;
            xlog.AppendLine($"comando: descartar ({atual}, suja: {EditorSceneManager.GetActiveScene().isDirty})");
            if (File.Exists(atual)) EditorSceneManager.OpenScene(atual, OpenSceneMode.Single);
            xlog.AppendLine("ok");
            WriteStatus(xlog);
            return;
        }

        if (command == "sistemas")
        {
            File.Delete(CommandFile);
            var slog = new StringBuilder();
            slog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            bool sujo = false;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) { slog.AppendLine("PARADO: há cena com mudanças não salvas."); sujo = true; }
            if (!sujo)
            {
                string voltar = EditorSceneManager.GetActiveScene().path;
                try { SistemasBuilder.Construir(slog); slog.AppendLine("ok"); }
                catch (Exception e) { slog.AppendLine("ERRO: " + e); Debug.LogException(e); }
                finally
                {
                    if (!string.IsNullOrEmpty(voltar) && voltar != EditorSceneManager.GetActiveScene().path && File.Exists(voltar))
                        EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
                }
            }
            WriteStatus(slog);
            return;
        }

        if (command == "mapa")
        {
            File.Delete(CommandFile);
            var mlog = new StringBuilder();
            mlog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            bool sujo = false;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) { mlog.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas."); sujo = true; }
            if (!sujo)
            {
                string voltar = EditorSceneManager.GetActiveScene().path;
                try { MapaBuilder.Construir(mlog); mlog.AppendLine("ok"); }
                catch (Exception e) { mlog.AppendLine("ERRO: " + e); Debug.LogException(e); }
                finally
                {
                    if (!string.IsNullOrEmpty(voltar) && voltar != EditorSceneManager.GetActiveScene().path && File.Exists(voltar))
                        EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
                }
            }
            WriteStatus(mlog);
            return;
        }

        if (command == "bracosaplicar")
        {
            File.Delete(CommandFile);
            var alog = new StringBuilder();
            alog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            bool sujo = false;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) { alog.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas."); sujo = true; }
            if (!sujo)
            {
                string voltar = EditorSceneManager.GetActiveScene().path;
                try { BracosPrevia.Aplicar(alog); alog.AppendLine("ok"); }
                catch (Exception e) { alog.AppendLine("ERRO: " + e); Debug.LogException(e); }
                finally
                {
                    if (!string.IsNullOrEmpty(voltar) && voltar != EditorSceneManager.GetActiveScene().path && File.Exists(voltar))
                        EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
                }
            }
            WriteStatus(alog);
            return;
        }

        if (command.StartsWith("bracos"))
        {
            File.Delete(CommandFile);
            var blog = new StringBuilder();
            blog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            try
            {
                foreach (var a in (command.Contains(":") ? command.Substring(command.IndexOf(':') + 1) : "").Split('|'))
                    BracosPrevia.Rodar(a.Trim(), blog);
                blog.AppendLine("ok");
            }
            catch (Exception e) { blog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(blog);
            return;
        }

        if (command.StartsWith("previamao"))
        {
            File.Delete(CommandFile);
            var mlog = new StringBuilder();
            mlog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            try { PreviaNaCamera("Assets/Prefabs/ArmPrincipal.prefab", mlog); mlog.AppendLine("ok"); }
            catch (Exception e) { mlog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(mlog);
            return;
        }

        if (command == "pecascasa" || command.StartsWith("estrutura:"))
        {
            File.Delete(CommandFile);
            var dlog = new StringBuilder();
            dlog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            try
            {
                if (command == "pecascasa") DiagEstruturas.PecasFbx("Assets/Models/CASAS/old-stash-house/source/House.fbx", dlog);
                else if (command == "estrutura:animais") DiagEstruturas.Animais(dlog); else if (command == "estrutura:fotos") DiagEstruturas.FotosFerrovia(dlog);
                else DiagEstruturas.Estrutura(command.Substring(10), dlog);
                dlog.AppendLine("ok");
            }
            catch (Exception e) { dlog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(dlog);
            return;
        }

        if (command.StartsWith("reimportar:"))
        {
            File.Delete(CommandFile);
            var rlog = new StringBuilder();
            string caminho = command.Substring(11).Trim();
            rlog.AppendLine($"comando: reimportar {caminho}  ({DateTime.Now:HH:mm:ss})");
            try
            {
                AssetDatabase.ImportAsset(caminho, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                var imp = AssetImporter.GetAtPath(caminho) as ModelImporter;
                if (imp != null)
                {
                    rlog.AppendLine($"  tipo {imp.animationType}, importAnimation {imp.importAnimation}, takes {imp.importedTakeInfos?.Length}, clips definidos {imp.clipAnimations?.Length}, avatarSetup {imp.avatarSetup}, optimizeBones {imp.optimizeBones}");
                    foreach (var tk in imp.importedTakeInfos ?? new TakeInfo[0]) rlog.AppendLine($"    take {tk.name} {tk.startTime:0.00}-{tk.stopTime:0.00}");
                }
                foreach (var a in AssetDatabase.LoadAllAssetsAtPath(caminho)) rlog.AppendLine($"  asset {a.GetType().Name}: {a.name}");
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) rlog.AppendLine($"  renderer {r.name} {r.GetType().Name}{(r is SkinnedMeshRenderer smr ? $" ossos {smr.bones.Length}" : "")}");
                rlog.AppendLine("ok");
            }
            catch (Exception e) { rlog.AppendLine("ERRO: " + e); }
            WriteStatus(rlog);
            return;
        }

        if (command == "modelo" || command.StartsWith("modelo:"))
        {
            File.Delete(CommandFile);
            var mlog = new StringBuilder();
            mlog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            string caminhoModelo = command.StartsWith("modelo:") ? command.Substring(7).Trim() : "Assets/Packages/male_casual/male_casual.fbx";
            try
            {
                foreach (var a in AssetDatabase.LoadAllAssetsAtPath(caminhoModelo))
                    if (a is AnimationClip || a is Avatar || a is Material || a is Mesh) mlog.AppendLine($"  asset {a.GetType().Name}: {a.name}{(a is AnimationClip ac ? $" ({ac.length:0.00} s)" : "")}{(a is Avatar av ? $" humano {av.isHuman} válido {av.isValid}" : "")}");
                PreviaModelo(caminhoModelo, mlog); mlog.AppendLine("ok");
            }
            catch (Exception e) { mlog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(mlog);
            return;
        }

        if (command.StartsWith("dumpcena"))
        {
            File.Delete(CommandFile);
            var dlog = new StringBuilder();
            dlog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            string cenaPath = command.Contains(":") ? command.Substring(command.IndexOf(':') + 1).Trim() : "Assets/Scenes/CenaPrincipal.unity";
            bool sujo = false;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty && EditorSceneManager.GetSceneAt(i).path != cenaPath) { dlog.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas."); sujo = true; }
            if (!sujo)
            {
                string voltar = EditorSceneManager.GetActiveScene().path;
                try
                {
                    var sc = EditorSceneManager.GetActiveScene().path == cenaPath ? EditorSceneManager.GetActiveScene() : EditorSceneManager.OpenScene(cenaPath, OpenSceneMode.Single);
                    void Dump(Transform t, int d, int max)
                    {
                        var comps = string.Join(", ", t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name));
                        var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                        string pf = src != null && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) ? $" [prefab {AssetDatabase.GetAssetPath(src)}]" : "";
                        var rs = t.GetComponentsInChildren<Renderer>();
                        string b = "";
                        if (rs.Length > 0) { var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); b = $" bounds c{bb.center:F1} s{bb.size:F1}"; }
                        dlog.AppendLine($"{new string(' ', d * 2)}{t.name}{(t.gameObject.activeInHierarchy ? "" : " (inativo)")} pos{t.position:F1} rot{t.eulerAngles:F0} [{comps}]{pf}{b} filhos={t.childCount}");
                        if (d < max) foreach (Transform c in t) Dump(c, d + 1, max);
                    }
                    foreach (var r in sc.GetRootGameObjects())
                    {
                        int max = r.name.Contains("Player") || r.name.Contains("Camera") || r.name == "Dom" || r.name == "steam-train" ? 4 : 1;
                        Dump(r.transform, 0, max);
                    }
                    dlog.AppendLine("ok");
                }
                catch (Exception e) { dlog.AppendLine("ERRO: " + e); Debug.LogException(e); }
                finally
                {
                    if (!string.IsNullOrEmpty(voltar) && voltar != cenaPath && File.Exists(voltar))
                        EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
                }
            }
            WriteStatus(dlog);
            return;
        }

        if (command == "carvaomonte")
        {
            File.Delete(CommandFile);
            var clog = new StringBuilder();
            clog.AppendLine($"comando: carvaomonte  ({DateTime.Now:HH:mm:ss})");
            bool sujo = false;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) { clog.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas."); sujo = true; }
            if (!sujo)
            {
                string voltar = EditorSceneManager.GetActiveScene().path;
                try { PrologoBuilder.ConverterMonteDeCarvao(clog); clog.AppendLine("ok"); }
                catch (Exception e) { clog.AppendLine("ERRO: " + e); Debug.LogException(e); }
                finally
                {
                    if (!string.IsNullOrEmpty(voltar) && voltar != PrologoBuilder.ScenePath && File.Exists(voltar))
                        EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
                }
            }
            WriteStatus(clog);
            return;
        }

        if (command == "prologo" || command == "prologocaptura")
        {
            File.Delete(CommandFile);
            var plog = new StringBuilder();
            plog.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");
            bool sujo = false;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) { plog.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas."); sujo = true; }
            if (!sujo)
            {
                string voltar = EditorSceneManager.GetActiveScene().path;
                try
                {
                    if (command == "prologo") PrologoBuilder.Build(plog);
                    else EditorSceneManager.OpenScene(PrologoBuilder.ScenePath, OpenSceneMode.Single);
                    PrologoBuilder.Capture(plog);
                    plog.AppendLine("ok");
                }
                catch (Exception e) { plog.AppendLine("ERRO: " + e); Debug.LogException(e); }
                finally
                {
                    if (!string.IsNullOrEmpty(voltar) && voltar != PrologoBuilder.ScenePath && File.Exists(voltar))
                        EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
                }
            }
            WriteStatus(plog);
            return;
        }

        if (command == "loading")
        {
            File.Delete(CommandFile);
            var llog = new StringBuilder();
            llog.AppendLine($"comando: loading  ({DateTime.Now:HH:mm:ss})");
            bool dirtyScene = false;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) { llog.AppendLine("PARADO: cena com mudanças não salvas."); dirtyScene = true; }
            if (!dirtyScene)
            {
                try { LoadingScreenBuilder.Build(llog); LoadingScreenBuilder.Capture(llog); llog.AppendLine("ok"); }
                catch (Exception e) { llog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            }
            WriteStatus(llog);
            return;
        }

        if (command == "loadtest")
        {
            File.Delete(CommandFile);
            LoadingPlayTest.Start();
            return;
        }

        if (command == "pausemain")
        {
            File.Delete(CommandFile);
            var ilog = new StringBuilder();
            ilog.AppendLine($"comando: pausemain  ({DateTime.Now:HH:mm:ss})");
            bool dirty = false;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) { ilog.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas."); dirty = true; }
            if (!dirty)
            {
                try { PauseMenuBuilder.InstallPrefabInScene(PauseMenuBuilder.MainScenePath, ilog); ilog.AppendLine("ok"); }
                catch (Exception e) { ilog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            }
            WriteStatus(ilog);
            return;
        }

        if (command == "pausetest:main")
        {
            File.Delete(CommandFile);
            PausePlayTest.Start(PauseMenuBuilder.MainScenePath);
            return;
        }

        if (command == "pausetest")
        {
            File.Delete(CommandFile);
            PausePlayTest.Start();
            return;
        }

        if (command == "pause")
        {
            File.Delete(CommandFile);
            var plog = new StringBuilder();
            plog.AppendLine($"comando: pause  ({DateTime.Now:HH:mm:ss})");
            try
            {
                bool dirty = false;
                for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                    if (EditorSceneManager.GetSceneAt(i).isDirty) { plog.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas."); dirty = true; }
                if (!dirty) { PauseMenuBuilder.BuildForTestScene(plog); plog.AppendLine("ok"); }
            }
            catch (Exception e) { plog.AppendLine("ERRO: " + e); Debug.LogException(e); }
            WriteStatus(plog);
            return;
        }

        File.Delete(CommandFile);

        var log = new StringBuilder();
        log.AppendLine($"comando: {command}  ({DateTime.Now:HH:mm:ss})");

        try
        {
            if (command.Contains("build3d") || command.Contains("preview3d"))
            {
                for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                {
                    var sc = EditorSceneManager.GetSceneAt(i);

                    // Cena sem nome deixada por uma construção nossa que falhou: pode descartar.
                    bool ours = string.IsNullOrEmpty(sc.path) && sc.GetRootGameObjects().Any(g => g.name == "CameraRig" || g.name == "Cenario");

                    if (sc.isDirty && !ours)
                    {
                        log.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas; salve-a e tente de novo.");
                        WriteStatus(log);
                        return;
                    }
                }

                if (command.Contains("build3d"))
                    Menu3DBuilder.Build(log);
                else
                    EditorSceneManager.OpenScene(Menu3DBuilder.ScenePath, OpenSceneMode.Single);

                Menu3DBuilder.Capture(log);
                log.AppendLine("ok");
                WriteStatus(log);
                return;
            }

            if (!EnsureMenuSceneOpen(log))
            {
                WriteStatus(log);
                return;
            }

            if (command.Contains("apply"))
            {
                var report = MenuAtmosphereSetup.ApplyAll();
                foreach (var line in report)
                    log.AppendLine("- " + line);

                bool saved = EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                log.AppendLine(saved ? "cena salva" : "FALHA ao salvar a cena");
            }

            if (command.Contains("info"))
                WriteInfo();

            CapturePreviews(log);
            log.AppendLine("ok");
        }
        catch (Exception e)
        {
            log.AppendLine("ERRO: " + e);
            Debug.LogException(e);
        }

        WriteStatus(log);
    }

    private static bool EnsureMenuSceneOpen(StringBuilder log)
    {
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
        {
            if (EditorSceneManager.GetSceneAt(i).isDirty)
            {
                log.AppendLine($"PARADO: a cena \"{EditorSceneManager.GetSceneAt(i).name}\" tem mudanças não salvas; salve-a e tente de novo.");
                return false;
            }
        }

        // Sempre recarrega do disco, para nunca trabalhar sobre uma versão velha da cena.
        EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
        log.AppendLine("cena Menu recarregada do disco");

        // Trava de segurança: a cena do menu precisa ter o trem.
        bool hasTrain = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Any(t => t.name.Contains("steam-train"));

        if (!hasTrain)
        {
            log.AppendLine("PARADO: a cena Menu não tem o trem (steam-train). Nada foi alterado nem salvo.");
            return false;
        }

        return true;
    }

    /// <summary>Despeja posições e medidas úteis da cena em info.txt.</summary>
    private static void WriteInfo()
    {
        var sb = new StringBuilder();
        var cam = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();

        if (cam != null)
            sb.AppendLine($"CAMERA {cam.name} pos={cam.transform.position} rot={cam.transform.eulerAngles} fov={cam.fieldOfView} near={cam.nearClipPlane} far={cam.farClipPlane} hasAnimator={cam.GetComponent<Animator>() != null}");

        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r.transform.parent != null && r.transform.parent.GetComponent<Renderer>() != null)
                continue;

            string dist = cam != null ? Vector3.Distance(cam.transform.position, r.bounds.center).ToString("0.0") : "?";
            sb.AppendLine($"RENDERER {GetPath(r.transform)} center={r.bounds.center} size={r.bounds.size} dist={dist} type={r.GetType().Name}");
        }

        foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string dist = cam != null ? Vector3.Distance(cam.transform.position, l.transform.position).ToString("0.0") : "?";
            sb.AppendLine($"LIGHT {GetPath(l.transform)} type={l.type} pos={l.transform.position} rot={l.transform.eulerAngles} int={l.intensity} range={l.range} angle={l.spotAngle} dist={dist} active={l.isActiveAndEnabled}");
        }

        sb.AppendLine($"FOG on={RenderSettings.fog} mode={RenderSettings.fogMode} density={RenderSettings.fogDensity}");

        var canvas = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.transform.Find("ButtonController") != null);

        if (canvas != null)
        {
            foreach (var rt in canvas.GetComponentsInChildren<RectTransform>(true))
            {
                var lg = rt.GetComponent<UnityEngine.UI.LayoutGroup>();
                var mask = rt.GetComponent<UnityEngine.UI.RectMask2D>() != null || rt.GetComponent<UnityEngine.UI.Mask>() != null;
                sb.AppendLine($"UI {GetPath(rt)} active={rt.gameObject.activeSelf} aMin={rt.anchorMin} aMax={rt.anchorMax} pivot={rt.pivot} pos={rt.anchoredPosition} size={rt.sizeDelta} rect={rt.rect.size} scale={rt.localScale} layout={(lg != null ? lg.GetType().Name : "-")} mask={mask}");
            }
        }

        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder, "info.txt"), sb.ToString());
    }

    private static string GetPath(Transform t)
    {
        var path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }

    // Grava em WAV algumas frases murmuradas, com o mesmo ritmo das legendas, para ouvir fora do jogo.
    private static void GravarMurmurio(StringBuilder log)
    {
        var frases = new[]
        {
            (VozMurmurio.Tipo.Candido, "Onde... onde eu tô?"),
            (VozMurmurio.Tipo.Candido, "Nossa... que dor de cabeça."),
            (VozMurmurio.Tipo.Candido, "Que sede... minha boca tá seca. Preciso achar água."),
            (VozMurmurio.Tipo.Radio, "...aqui é a estação de Vila Serena, alguém na escuta?"),
        };
        const int sr = 44100;
        const float letra = 1f / 30f, volume = 0.32f;
        var mix = new System.Collections.Generic.List<float>();
        foreach (var (tipo, frase) in frases)
        {
            int baseIdx = mix.Count;
            float t = 0f, ultima = -1f;
            float total = 0f;
            for (int i = 0; i < frase.Length; i++) total += letra * PausaDe(frase, i);
            int tamanho = Mathf.CeilToInt((total + 1f) * sr);
            mix.AddRange(new float[tamanho]);
            for (int i = 0; i < frase.Length; i++)
            {
                bool vogal = Vogal(frase[i]);
                if (vogal && (i == 0 || !Vogal(frase[i - 1])) && t - ultima > 0.085f)
                {
                    var clip = VozMurmurio.Silaba(tipo);
                    var d = new float[clip.samples];
                    clip.GetData(d, 0);
                    float pitch = UnityEngine.Random.Range(0.93f, 1.08f), vol = volume * UnityEngine.Random.Range(0.75f, 1f);
                    int ini = baseIdx + Mathf.RoundToInt(t * sr);
                    for (int k = 0; ini + k < mix.Count; k++)
                    {
                        float src = k * pitch;
                        int j = (int)src;
                        if (j + 1 >= d.Length) break;
                        mix[ini + k] += Mathf.Lerp(d[j], d[j + 1], src - j) * vol;
                    }
                    ultima = t;
                }
                t += letra * PausaDe(frase, i);
            }
        }

        float pico = 0f;
        foreach (var v in mix) pico = Mathf.Max(pico, Mathf.Abs(v));
        string caminho = Path.Combine(Folder, "murmurio.wav");
        using (var w = new BinaryWriter(File.Create(caminho)))
        {
            int bytes = mix.Count * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(sr); w.Write(sr * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (var v in mix) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767));
        }
        log.AppendLine($"gravado {caminho}: {mix.Count / (float)sr:0.0}s, pico {pico:0.00}");
    }

    private static bool Vogal(char c) => "aeiouáéíóúâêôãõàAEIOUÁÉÍÓÚÂÊÔÃÕÀ".IndexOf(c) >= 0;

    private static float PausaDe(string s, int i)
    {
        bool fim = i + 1 >= s.Length || s[i + 1] == ' ';
        switch (s[i])
        {
            case ',': case ';': return 6f;
            case '.': return fim ? 10f : 4f;
            case '!': case '?': return 10f;
            case ' ': return 1.4f;
            default: return 1f;
        }
    }

    // Casa vista de cima sem telhado/teto e de fora, com as partes listadas.
    private static void PreviaCasa(string caminho, StringBuilder log)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
        var ps = EditorSceneManager.NewPreviewScene();
        try
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ps);
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            log.AppendLine($"casa: centro {b.center:F2} tamanho {b.size:F2}");
            foreach (var r in rs)
            {
                var mf = r.GetComponent<MeshFilter>();
                log.AppendLine($"  {r.name}: c{r.bounds.center:F2} s{r.bounds.size:F2} mats {string.Join("/", r.sharedMaterials.Select(m => m ? m.name : "null"))} vertices {(mf && mf.sharedMesh ? mf.sharedMesh.vertexCount : 0)}");
            }
            var luz = new GameObject("luz").AddComponent<Light>();
            luz.type = LightType.Directional; luz.transform.rotation = Quaternion.Euler(60f, -30f, 0f); luz.intensity = 1.2f;
            SceneManager.MoveGameObjectToScene(luz.gameObject, ps);
            var camGo = new GameObject("cam");
            SceneManager.MoveGameObjectToScene(camGo, ps);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = ps; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.25f, 0.3f, 0.25f);
            var rt = new RenderTexture(1000, 1000, 24);
            cam.targetTexture = rt;
            void Foto(string nome)
            {
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(1000, 1000, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1000, 1000), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(Folder, nome), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                log.AppendLine("prévia: " + nome);
            }
            cam.orthographic = false; cam.fieldOfView = 40f;
            string pre = Path.GetFileNameWithoutExtension(caminho).Replace(" ", "_") + "_";
            foreach (var (nome, dir) in new[] { (pre + "frente.png", new Vector3(0f, 0.5f, 1f)), (pre + "tras.png", new Vector3(0f, 0.5f, -1f)), (pre + "esq.png", new Vector3(-1f, 0.5f, 0f)), (pre + "dir.png", new Vector3(1f, 0.5f, 0f)) })
            {
                camGo.transform.position = b.center + dir.normalized * b.size.magnitude * 1.5f;
                camGo.transform.LookAt(b.center);
                Foto(nome);
            }
            // de cima sem telhado e teto
            foreach (var r in rs) if (r.bounds.center.y > b.min.y + 2.6f) r.enabled = false;
            cam.orthographic = true; cam.orthographicSize = Mathf.Max(b.size.x, b.size.z) * 0.55f;
            camGo.transform.position = b.center + Vector3.up * 30f;
            camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Foto(pre + "planta.png");
            log.AppendLine("planta: x para a direita, z para cima");
            cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt);
        }
        finally { EditorSceneManager.ClosePreviewScene(ps); }
    }

    // Mostra um prefab preso à câmera (como em primeira pessoa), com o transform local dele.
    private static void PreviaNaCamera(string caminho, StringBuilder log)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
        var ps = EditorSceneManager.NewPreviewScene();
        try
        {
            var camGo = new GameObject("cam");
            SceneManager.MoveGameObjectToScene(camGo, ps);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = ps; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.3f, 0.33f, 0.36f);
            cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ps);
            var lp = go.transform.localPosition; var lr = go.transform.localRotation; var ls = go.transform.localScale;
            go.transform.SetParent(camGo.transform, false);
            go.transform.localPosition = lp; go.transform.localRotation = lr; go.transform.localScale = ls;
            log.AppendLine($"local pos {lp:F2} rot {lr.eulerAngles:F0} escala {ls:F2}");
            var rs = go.GetComponentsInChildren<Renderer>();
            foreach (var r in rs) log.AppendLine($"  renderer {r.name} ({r.GetType().Name}) bounds c{r.bounds.center:F2} s{r.bounds.size:F2} mat {(r.sharedMaterial ? r.sharedMaterial.name : "null")}");
            var an = go.GetComponentInChildren<Animator>();
            if (an != null && an.runtimeAnimatorController != null)
            {
                var clip = an.runtimeAnimatorController.animationClips.FirstOrDefault(c => c.name.Contains("relax"));
                if (clip != null) { clip.SampleAnimation(an.gameObject, 0.1f); log.AppendLine("pose: " + clip.name); }
                log.AppendLine("clipes: " + string.Join(", ", an.runtimeAnimatorController.animationClips.Select(c => c.name).Distinct()));
            }
            var luz = new GameObject("luz").AddComponent<Light>();
            luz.type = LightType.Directional; luz.transform.rotation = Quaternion.Euler(40f, -30f, 0f); luz.intensity = 1.3f;
            SceneManager.MoveGameObjectToScene(luz.gameObject, ps);
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(Folder, "previa_mao.png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt);
            log.AppendLine("prévia: previa_mao.png");
        }
        finally { EditorSceneManager.ClosePreviewScene(ps); }
    }

    // Renderiza um modelo numa cena de prévia (não mexe na cena aberta) e lista os ossos.
    private static void PreviaModelo(string caminho, StringBuilder log)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
        var ps = EditorSceneManager.NewPreviewScene();
        try
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ps);
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            log.AppendLine($"bounds centro {b.center:F2} tamanho {b.size:F2}");
            foreach (var t in go.GetComponentsInChildren<Transform>())
                log.AppendLine($"  {t.name}: pos {t.position:F2} rot {t.eulerAngles:F0} escala {t.lossyScale:F2} cima {t.up:F2} frente {t.forward:F2} direita {t.right:F2}");
            foreach (var r in rs) log.AppendLine($"  renderer {r.name} {r.GetType().Name} mat {(r.sharedMaterial != null ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "null")} caixa {r.bounds.center:F2} tam {r.bounds.size:F2}");

            var luz = new GameObject("luz").AddComponent<Light>();
            luz.type = LightType.Directional; luz.transform.rotation = Quaternion.Euler(40f, 150f, 0f); luz.intensity = 1.5f;
            SceneManager.MoveGameObjectToScene(luz.gameObject, ps);
            var camGo = new GameObject("cam");
            SceneManager.MoveGameObjectToScene(camGo, ps);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = ps; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.35f, 0.38f, 0.42f);
            cam.fieldOfView = 30f;
            var rt = new RenderTexture(900, 900, 24);
            cam.targetTexture = rt;
            foreach (var (nome, dir) in new[] { ("frente", Vector3.forward), ("lado", Vector3.right), ("iso", new Vector3(-1f, 1.1f, -1f)) })
            {
                float dist = b.size.magnitude * 2.1f;
                camGo.transform.position = b.center + dir.normalized * dist;
                camGo.transform.LookAt(b.center);
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(900, 900, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 900, 900), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(Folder, $"modelo_{nome}.png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                log.AppendLine($"prévia: modelo_{nome}.png");
            }
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
        }
        finally { EditorSceneManager.ClosePreviewScene(ps); }
    }

    private static void WriteStatus(StringBuilder log)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(StatusFile, log.ToString());
    }

    // ----------------------------------------------------------------- Prévias

    private static void CapturePreviews(StringBuilder log)
    {
        var cam = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();

        if (cam == null)
        {
            log.AppendLine("sem câmera para a prévia");
            return;
        }

        var canvas = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.transform.Find("ButtonController") != null);

        Transform root = canvas != null ? canvas.transform : null;
        var buttons = root?.Find("ButtonController")?.GetComponent<CanvasGroup>();
        var press = root?.Find("Press")?.gameObject;
        var save = root?.Find("Save")?.gameObject;
        var startButton = root?.Find("ButtonController/Start");
        var titleRect = root?.Find("Ttile") as RectTransform;
        var tuning = MenuTuning.Load();
        Vector2 prevTitlePos = titleRect != null ? titleRect.anchoredPosition : Vector2.zero;

        // Guarda o estado para restaurar depois.
        var prevMode = canvas != null ? canvas.renderMode : RenderMode.ScreenSpaceOverlay;
        var prevCam = canvas != null ? canvas.worldCamera : null;
        float prevPlane = canvas != null ? canvas.planeDistance : 100f;
        float prevButtonsAlpha = buttons != null ? buttons.alpha : 1f;
        bool prevPress = press != null && press.activeSelf;
        bool prevSave = save != null && save.activeSelf;

        var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
        var prevTarget = cam.targetTexture;

        try
        {
            cam.targetTexture = rt;

            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = Mathf.Max(cam.nearClipPlane + 0.1f, 0.5f);
            }

            // 1) Abertura
            SetUi(buttons, 0f, press, true, save, false);
            Shot(cam, rt, "1_abertura.png", log);

            // 2) Menu com o primeiro botão selecionado
            // (com o título na posição final da animação "Anim title")
            SetUi(buttons, 1f, press, false, save, false);
            if (titleRect != null)
                titleRect.anchoredPosition = new Vector2(prevTitlePos.x, tuning.previewTitleY);
            using (new FakeSelection(startButton))
                Shot(cam, rt, "2_menu.png", log);
            if (titleRect != null)
                titleRect.anchoredPosition = prevTitlePos;

            // 3) Painel de saves
            SetUi(buttons, 0f, press, false, save, true);
            Shot(cam, rt, "3_saves.png", log);

            // 4) Trem passando (meio da animação "Trem anim", x ≈ 0)
            var train = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(t => t.parent == null && t.name.Contains("steam-train"));

            if (train != null)
            {
                Vector3 trainPos = train.localPosition;
                try
                {
                    SetUi(buttons, 1f, press, false, save, false);
                    if (titleRect != null)
                        titleRect.anchoredPosition = new Vector2(prevTitlePos.x, tuning.previewTitleY);
                    train.localPosition = new Vector3(2f, trainPos.y, trainPos.z);
                    Shot(cam, rt, "4_trem_passando.png", log);
                }
                finally
                {
                    train.localPosition = trainPos;
                    if (titleRect != null)
                        titleRect.anchoredPosition = prevTitlePos;
                }
            }
        }
        finally
        {
            cam.targetTexture = prevTarget;

            if (canvas != null)
            {
                canvas.renderMode = prevMode;
                canvas.worldCamera = prevCam;
                canvas.planeDistance = prevPlane;
            }

            SetUi(buttons, prevButtonsAlpha, press, prevPress, save, prevSave);

            if (titleRect != null)
                titleRect.anchoredPosition = prevTitlePos;
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }

    private static void SetUi(CanvasGroup buttons, float alpha, GameObject press, bool pressOn, GameObject save, bool saveOn)
    {
        if (buttons != null) buttons.alpha = alpha;
        if (press != null) press.SetActive(pressOn);
        if (save != null)
        {
            save.SetActive(saveOn);
            var group = save.GetComponent<CanvasGroup>();
            if (group != null && saveOn) group.alpha = 1f;
            if (saveOn) save.transform.localScale = Vector3.one;
        }
    }

    private static void Shot(Camera cam, RenderTexture rt, string fileName, StringBuilder log)
    {
        Canvas.ForceUpdateCanvases();
        cam.Render();

        var previous = RenderTexture.active;
        RenderTexture.active = rt;

        var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        texture.Apply();

        RenderTexture.active = previous;

        Directory.CreateDirectory(Folder);
        File.WriteAllBytes(Path.Combine(Folder, fileName), texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);

        log.AppendLine("prévia: " + fileName);
    }

    /// <summary>Mostra um botão como selecionado só durante a captura.</summary>
    private sealed class FakeSelection : IDisposable
    {
        private readonly TMP_Text label;
        private readonly CanvasGroup marker;
        private readonly Color labelColor;
        private readonly float spacing;
        private readonly float markerAlpha;

        public FakeSelection(Transform button)
        {
            if (button == null)
                return;

            label = button.GetComponentInChildren<TMP_Text>(true);
            marker = button.Find("Marcador")?.GetComponent<CanvasGroup>();

            if (label != null)
            {
                labelColor = label.color;
                spacing = label.characterSpacing;
                label.color = new Color(1f, 0.74f, 0.38f, 1f);
                label.characterSpacing = spacing + 8f;
            }

            if (marker != null)
            {
                markerAlpha = marker.alpha;
                marker.alpha = 1f;
            }
        }

        public void Dispose()
        {
            if (label != null)
            {
                label.color = labelColor;
                label.characterSpacing = spacing;
            }

            if (marker != null)
                marker.alpha = markerAlpha;
        }
    }
}
