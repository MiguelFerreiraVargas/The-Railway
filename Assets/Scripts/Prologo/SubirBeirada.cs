using System.Collections;
using StarterAssets;
using UnityEngine;

/// <summary>
/// O jogo não tem pulo: se o Cândido cair da plataforma, andar de frente contra a beirada (até ~1 m de altura)
/// faz ele subir sozinho, apoiando as mãos. Só vale nas superfícies da lista (o piso da plataforma), para não
/// sair escalando bancos, trem ou caixotes. Vai no mesmo objeto do CharacterController do jogador.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class SubirBeirada : MonoBehaviour
{
    [SerializeField] private float alturaMinima = 0.3f;
    [SerializeField] private float alturaMaxima = 1.05f;
    [Tooltip("Segundos empurrando a beirada antes de subir (evita subir sem querer ao esbarrar).")]
    [SerializeField] private float empurrarPor = 0.15f;
    [SerializeField] private float tempoSubindo = 0.55f;
    [Tooltip("Nomes (começo) dos objetos em que dá para subir. Vazio = qualquer coisa menos o terreno.")]
    [SerializeField] private string[] superficies = { "Piso da Plataforma" };

    /// <summary>Só para testes: substitui o W (anda para a frente).</summary>
    public static bool ForcarFrente;
    public bool Subindo { get; private set; }

    private CharacterController cc;
    private StarterAssetsInputs inputs;
    private FirstPersonController fpc;
    private float empurrando;

    private void Awake()
    {
        cc = GetComponent<CharacterController>();
        inputs = GetComponent<StarterAssetsInputs>();
        fpc = GetComponent<FirstPersonController>();
    }

    private void Update()
    {
        if (Subindo || cc == null || !cc.enabled) return;
        bool frente = ForcarFrente || (inputs != null && inputs.move.y > 0.5f);
        if (!frente || !cc.isGrounded || !Beirada(out var destino)) { empurrando = 0f; return; }
        empurrando += Time.deltaTime;
        if (empurrando >= empurrarPor) StartCoroutine(Subir(destino));
    }

    private bool Beirada(out Vector3 destino)
    {
        destino = Vector3.zero;
        float escala = transform.lossyScale.y;
        float r = cc.radius * escala;
        Vector3 pe = transform.position;
        Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

        // tem uma parede baixa logo à frente, na altura do joelho?
        if (!Physics.Raycast(pe + Vector3.up * (alturaMinima * 0.7f), f, out var parede, r + 0.4f, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (parede.collider.transform.IsChildOf(transform)) return false;

        // e o topo dela: de cima para baixo, um pouco depois da beirada
        Vector3 acima = parede.point + f * (r + 0.1f);
        acima.y = pe.y + alturaMaxima + 0.3f;
        if (!Physics.Raycast(acima, Vector3.down, out var topo, alturaMaxima + 0.3f, ~0, QueryTriggerInteraction.Ignore)) return false;
        float h = topo.point.y - pe.y;
        if (h < alturaMinima || h > alturaMaxima || topo.normal.y < 0.7f || !Permitido(topo.collider)) return false;

        // cabe em cima?
        float altura = cc.height * escala;
        Vector3 a = topo.point + Vector3.up * (r + 0.05f), b = topo.point + Vector3.up * Mathf.Max(r + 0.05f, altura - r);
        foreach (var c in Physics.OverlapCapsule(a, b, r * 0.9f, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(transform)) return false;

        destino = topo.point;
        return true;
    }

    private bool Permitido(Collider c)
    {
        if (c is TerrainCollider) return false;
        if (superficies == null || superficies.Length == 0) return true;
        foreach (var s in superficies) if (!string.IsNullOrEmpty(s) && c.name.StartsWith(s)) return true;
        return false;
    }

    private IEnumerator Subir(Vector3 destino)
    {
        Subindo = true;
        empurrando = 0f;
        bool tinhaFpc = fpc != null && fpc.enabled;
        if (tinhaFpc) fpc.enabled = false;
        cc.enabled = false;
        if (inputs != null) inputs.MoveInput(Vector2.zero);

        Vector3 de = transform.position;
        // primeiro sobe (mãos na beirada), depois passa o corpo para cima
        Vector3 meio = new Vector3(Vector3.Lerp(de, destino, 0.35f).x, destino.y + 0.08f, Vector3.Lerp(de, destino, 0.35f).z);
        float t1 = tempoSubindo * 0.6f, t2 = tempoSubindo * 0.4f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / t1)
        {
            transform.position = Vector3.Lerp(de, meio, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / t2)
        {
            transform.position = Vector3.Lerp(meio, destino + Vector3.up * 0.02f, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        transform.position = destino + Vector3.up * 0.02f;

        cc.enabled = true;
        if (tinhaFpc) fpc.enabled = true;
        Physics.SyncTransforms();
        Subindo = false;
    }
}
