using StarterAssets;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Corpo do Cândido: o modelo Retro PSX Character (Resources/Personagens/Candido, montado no editor por
/// CandidoBuilder a partir do FBX com o esqueleto refeito). Ao carregar uma cena, troca o corpo antigo
/// (male_casual) que estiver dentro do jogador pelo novo, com o mesmo CorpoAnimado (mesmas velocidades e
/// amplitudes). O controlador, a câmera, os colisores e o inventário não mudam. Assim a cena não precisa
/// ser salva de novo (a CenaPrincipal é montada à mão).
/// </summary>
public static class TrocaDoCorpo
{
    public const string Recurso = "Personagens/Candido";
    public const string NomeMalha = "Candido";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AoIniciar()
    {
        Trocar();
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
    }

    private static void AoCarregar(Scene s, LoadSceneMode m) => Trocar();

    /// <summary>Se este objeto já é o corpo novo.</summary>
    public static bool EhNovo(GameObject corpo)
    {
        if (corpo == null) return false;
        var smr = corpo.GetComponentInChildren<SkinnedMeshRenderer>(true);
        return smr != null && smr.sharedMesh != null && smr.sharedMesh.name == NomeMalha;
    }

    public static void Trocar()
    {
        GameObject prefab = null;
        foreach (var fpc in Object.FindObjectsByType<FirstPersonController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var velho = fpc.GetComponentInChildren<CorpoAnimado>(true);
            if (velho == null || EhNovo(velho.gameObject)) continue;
            if (prefab == null) prefab = Resources.Load<GameObject>(Recurso);
            if (prefab == null) { Debug.LogWarning("[TrocaDoCorpo] Resources/" + Recurso + " não encontrado: fica o corpo antigo"); return; }

            var pai = velho.transform.parent;
            var novo = Object.Instantiate(prefab, pai, false);
            novo.name = "Corpo";
            // a sola do modelo novo fica na origem dele: no pivô do jogador (o antigo tinha outro ajuste)
            var lp = velho.transform.localPosition;
            novo.transform.localPosition = new Vector3(lp.x, 0f, lp.z);
            novo.transform.localRotation = velho.transform.localRotation;
            novo.SetActive(velho.gameObject.activeSelf);
            // sombra e camada iguais às do corpo antigo (a câmera de primeira pessoa pode esconder o corpo pela camada)
            int camada = velho.gameObject.layer;
            foreach (var t in novo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = camada;
            var rVelho = velho.GetComponentInChildren<Renderer>(true);
            foreach (var r in novo.GetComponentsInChildren<Renderer>(true))
            {
                if (rVelho != null) { r.shadowCastingMode = rVelho.shadowCastingMode; r.receiveShadows = rVelho.receiveShadows; r.enabled = rVelho.enabled; }
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true; // o corpo nunca some na borda da tela
            }

            var anim = novo.GetComponent<CorpoAnimado>();
            if (anim == null) anim = novo.AddComponent<CorpoAnimado>(); // Awake: raiz = o jogador
            anim.raiz = velho.raiz != null ? velho.raiz : pai;
            anim.velocidadeAndar = velho.velocidadeAndar;
            anim.velocidadeCorrer = velho.velocidadeCorrer;
            anim.passadaAndar = velho.passadaAndar; anim.passadaCorrer = velho.passadaCorrer;
            anim.enabled = velho.enabled;

            // o antigo sai agora (nada pode achar os dois: a arma na mão e o final procuram o corpo pelo tipo)
            Object.DestroyImmediate(velho.gameObject);
        }
    }
}
