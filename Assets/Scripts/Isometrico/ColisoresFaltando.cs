using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Coisas soltas nas casas que vieram do modelo sem colisão (sacos de lixo): ganham uma caixa
/// quando a cena da viagem carrega, para o Cândido não atravessar. Não mexe na cena salva.
/// </summary>
public static class ColisoresFaltando
{
    private static readonly string[] nomes = { "Saco de Lixo" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AoIniciar()
    {
        Instalar();
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
    }

    private static void AoCarregar(Scene s, LoadSceneMode m) => Instalar();

    private static void Instalar()
    {
        if (Object.FindFirstObjectByType<ChegadaBase>(FindObjectsInactive.Include) == null) return;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool quer = false;
            foreach (var n in nomes) if (t.name.StartsWith(n)) { quer = true; break; }
            if (!quer || t.GetComponentInChildren<Collider>(true) != null) continue;
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) mf.gameObject.AddComponent<BoxCollider>();
        }
    }
}
