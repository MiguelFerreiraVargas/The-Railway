using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Arruma a CenaPrincipal e salva (o que antes só entrava no Play vira objeto de verdade, editável):
///  - o corpo do Cândido é o novo (Retro PSX Character);
///  - o acampamento da base do rádio fica montado na cena (Base dos Sobreviventes/Acampamento);
///  - a colisão de cada móvel fica no próprio modelo;
///  - as casas ficam só com as portas que dão para fora (as de dentro ficam desligadas, dá para religar);
///  - a mochila do kit fica do tamanho de uma mochila.
/// Comando "principalarrumar". Não roda com a cena aberta com mudanças não salvas.
/// </summary>
public static class PrincipalArrumar
{
    public static void Rodar(StringBuilder log)
    {
        var ativa = EditorSceneManager.GetActiveScene();
        if (ativa.isDirty) { log.AppendLine($"PARADO: a cena {ativa.name} tem mudanças não salvas."); return; }
        string voltar = ativa.path;
        var cena = EditorSceneManager.OpenScene(IsometricoBuilder.ScenePath, OpenSceneMode.Single);

        ArrumarCasas.TrocarCorpo(log);

        if (Object.FindFirstObjectByType<AcampamentoDaBase>(FindObjectsInactive.Include) == null)
        {
            AcampamentoDaBase.Instalar();
            var a = Object.FindFirstObjectByType<AcampamentoDaBase>(FindObjectsInactive.Include);
            log.AppendLine(a != null ? $"  acampamento montado na cena ({a.GetComponentsInChildren<Renderer>().Length} peças)" : "  AVISO: acampamento não montou");
        }
        else log.AppendLine("  acampamento já está na cena");

        log.AppendLine($"  colisão no modelo: {ColisoresDosMoveis.ArrumarTodos()} móveis");

        foreach (var est in Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None).OrderBy(e => e.name))
        {
            if (est.GetComponentInParent<TrainInteraction>() != null || est.transform.root.GetComponentInChildren<TrainInteraction>(true) != null) continue;
            ArrumarCasas.SoPortasDeFora(est, log);
        }

        Mochila(log);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        log.AppendLine("cena salva: " + IsometricoBuilder.ScenePath);
        if (!string.IsNullOrEmpty(voltar) && voltar != IsometricoBuilder.ScenePath) EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
    }

    // a mochila do kit estava do tamanho da cintura do Cândido: fica com uns 50 cm
    private static void Mochila(StringBuilder log)
    {
        foreach (var it in Object.FindObjectsByType<ItemColetavel>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(i => i.ItemId == "mochila"))
        {
            var b = ArrumarCasas.Limites(it.gameObject);
            float alto = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (alto < 0.65f) { log.AppendLine($"  mochila {it.name}: já está com {alto:0.00} m"); continue; }
            float k = 0.5f / alto;
            Vector3 chao = new Vector3(b.center.x, b.min.y, b.center.z);
            it.transform.localScale *= k;
            Physics.SyncTransforms();
            var b2 = ArrumarCasas.Limites(it.gameObject);
            it.transform.position += chao - new Vector3(b2.center.x, b2.min.y, b2.center.z);
            log.AppendLine($"  mochila {it.name}: {alto:0.00} m -> 0,50 m");
        }
    }
}
