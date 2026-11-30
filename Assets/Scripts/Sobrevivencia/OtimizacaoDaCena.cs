using System.Collections;
using StarterAssets;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

/// <summary>
/// Tira as sombras que não aparecem na câmera isométrica e só custam desenho: os pedaços do trilho
/// (centenas, rentes ao chão) e os objetos pequenos (garrafas, latas, enfeites). Cada objeto com
/// sombra é desenhado de novo em cada cascata da sombra. Instala-se sozinho nas cenas de jogo.
/// </summary>
public class OtimizacaoDaCena : MonoBehaviour
{
    [Tooltip("Objetos menores que isto (maior lado, em metros) não projetam sombra.")]
    public float tamanhoMinimoSombra = 0.7f;

    public int SemSombra { get; private set; }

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
        if (FindFirstObjectByType<OtimizacaoDaCena>() != null) return;
        if (FindFirstObjectByType<FirstPersonController>(FindObjectsInactive.Include) == null) return;
        new GameObject("Otimizacao da Cena").AddComponent<OtimizacaoDaCena>();
    }

    private IEnumerator Start()
    {
        // o trilho é gerado pelo SplineInstantiate; espera ele montar os pedaços
        yield return null;
        yield return null;
        Aplicar();
        yield return new WaitForSeconds(3f);
        Aplicar(); // o que nasceu depois (árvores e itens da primeira leva)
    }

    public void Aplicar()
    {
        foreach (var si in FindObjectsByType<SplineInstantiate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (var r in si.GetComponentsInChildren<Renderer>(true))
                Desligar(r);
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.shadowCastingMode == ShadowCastingMode.Off || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
            var s = r.bounds.size;
            if (Mathf.Max(s.x, s.y, s.z) < tamanhoMinimoSombra) Desligar(r);
        }
    }

    private void Desligar(Renderer r)
    {
        if (r.shadowCastingMode != ShadowCastingMode.On) return;
        r.shadowCastingMode = ShadowCastingMode.Off;
        SemSombra++;
    }
}
