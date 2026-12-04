using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Correções salvas na CenaPrincipal (comando "jogoarrumar"):
///  - eventos da ferrovia: eram 12, um a cada ~7% da linha (o trem parava a cada meio minuto e parecia bug).
///    Ficam 5, bem espaçados e de tipos variados; os outros 7 ficam desligados (não apagados: é só religar
///    o objeto no Inspector). Saem os de cervos, que andavam para fora da linha antes do trem chegar e o
///    trem parava "por nada";
///  - contornos (QuickOutline) esquecidos nos modelos: as latas do mercadinho tinham um contorno branco sempre
///    aceso. O único contorno do jogo é o do DestaqueItem, só com o mouse em cima.
/// </summary>
public static class JogoArrumar
{
    /// <summary>Marcas dos eventos que continuam: árvore (12%), lobos (27%), pedras (47%), árvore (62%), pedras (80%).</summary>
    public static readonly string[] EventosAtivos = { "ferrovia.evento2", "ferrovia.evento4", "ferrovia.evento7", "ferrovia.evento9", "ferrovia.evento11" };

    /// <summary>
    /// HUD (prefab do Sistema do Jogador): o painel de necessidades sobe 40 px (o "ESTAMINA" saía da tela).
    /// O SistemaJogadorBuilder já monta assim; isto acerta o prefab que existe sem reconstruir tudo.
    /// </summary>
    public static void Hud(StringBuilder log)
    {
        var raiz = UnityEditor.PrefabUtility.LoadPrefabContents(SistemaJogadorBuilder.PrefabPath);
        try
        {
            var painel = raiz.transform.Find("Tela/HUD/Painel") as RectTransform;
            var dicas = raiz.transform.Find("Tela/HUD/Dicas Consumo") as RectTransform;
            if (painel == null) { log.AppendLine("  AVISO: Tela/HUD/Painel não encontrado"); return; }
            if (painel.offsetMin.y >= 39f) { log.AppendLine("  HUD: painel já está no lugar"); return; }
            painel.offsetMin += new Vector2(0f, 40f); painel.offsetMax += new Vector2(0f, 40f);
            if (dicas != null) dicas.anchoredPosition += new Vector2(0f, 40f);
            UnityEditor.PrefabUtility.SaveAsPrefabAsset(raiz, SistemaJogadorBuilder.PrefabPath);
            log.AppendLine("  HUD: painel de necessidades 40 px acima");
        }
        finally { UnityEditor.PrefabUtility.UnloadPrefabContents(raiz); }
    }

    /// <summary>
    /// Gira o modelo de dentro de um prefab (os filhos da raiz) em volta de um eixo e o põe de volta em pé no chão,
    /// centrado na raiz (comando "girarprefab:caminho:x|y|z:graus"). Para prefabs que vieram deitados do modelo.
    /// </summary>
    public static void GirarPrefab(string caminho, char eixo, float graus, StringBuilder log)
    {
        var raiz = PrefabUtility.LoadPrefabContents(caminho);
        try
        {
            if (eixo == 'e')
            {
                // "e" = escala: o modelo inteiro fica "graus" vezes maior (0,75 = 75%)
                foreach (Transform f in raiz.transform) { f.localPosition *= graus; f.localScale *= graus; }
            }
            else
            {
                var giro = Quaternion.AngleAxis(graus, eixo == 'x' ? Vector3.right : eixo == 'y' ? Vector3.up : Vector3.forward);
                foreach (Transform f in raiz.transform)
                {
                    f.localPosition = giro * f.localPosition;
                    f.localRotation = giro * f.localRotation;
                }
            }
            var b = ArrumarCasas.Limites(raiz);
            var desl = new Vector3(raiz.transform.position.x - b.center.x, raiz.transform.position.y - b.min.y, raiz.transform.position.z - b.center.z);
            foreach (Transform f in raiz.transform) f.position += desl;
            foreach (var bc in raiz.GetComponentsInChildren<BoxCollider>(true))
                if (bc.GetComponent<MeshFilter>() != null) ColisoresDosMoveis.Ajustar(bc.transform);
            PrefabUtility.SaveAsPrefabAsset(raiz, caminho);
            b = ArrumarCasas.Limites(raiz);
            log.AppendLine($"  {caminho}: girado {graus}° em {eixo}; agora {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m");
        }
        finally { PrefabUtility.UnloadPrefabContents(raiz); }
    }

    public static void Rodar(StringBuilder log)
    {
        Hud(log);
        var ativa = EditorSceneManager.GetActiveScene();
        if (ativa.isDirty) { log.AppendLine($"PARADO: a cena {ativa.name} tem mudanças não salvas."); return; }
        string voltar = ativa.path;
        var cena = EditorSceneManager.OpenScene(IsometricoBuilder.ScenePath, OpenSceneMode.Single);

        foreach (var e in Object.FindObjectsByType<EventoFerrovia>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(e => e.t))
        {
            bool fica = EventosAtivos.Contains(e.flag);
            if (e.gameObject.activeSelf != fica) e.gameObject.SetActive(fica);
            log.AppendLine($"  evento {e.flag} ({e.tipo}, t {e.t:0.00}): {(fica ? "ativo" : "desligado")}");
        }

        // minimapa: o novo (redondo, do mapa de papel) entra; o antigo (câmera de cima + imagem esticada) fica desligado
        var mapa = Object.FindFirstObjectByType<MapaDoMundo>(FindObjectsInactive.Include);
        if (mapa != null && Object.FindFirstObjectByType<Minimapa>(FindObjectsInactive.Include) == null)
        {
            var mm = new GameObject("Minimapa").AddComponent<Minimapa>();
            mm.mapa = mapa;
            log.AppendLine("  minimapa novo na cena");
        }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if ((t.name == "Minimap" && t.GetComponent<RectTransform>() != null) || t.GetComponent<MinimapCameraFollow>() != null)
            {
                if (t.gameObject.activeSelf) { t.gameObject.SetActive(false); log.AppendLine($"  minimapa antigo desligado: {t.name}"); }
            }

        int contornos = 0;
        foreach (var o in Object.FindObjectsByType<Outline>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Object.DestroyImmediate(o, true);
            contornos++;
        }
        log.AppendLine($"  contornos esquecidos removidos: {contornos}");

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        log.AppendLine("cena salva: " + IsometricoBuilder.ScenePath);
        if (!string.IsNullOrEmpty(voltar) && voltar != IsometricoBuilder.ScenePath) EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
    }
}
