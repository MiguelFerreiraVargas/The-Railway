using UnityEngine;

public class RailPieceCulling : MonoBehaviour
{
    [Header("Distância para renderizar")]
    public float renderDistance = 100f;

    private Transform target;
    private Renderer[] renderers;
    private bool ultimoEstado;
    private bool jaAplicou;

    void Start()
    {
        renderers = GetComponentsInChildren<Renderer>(true);

        // Procura automaticamente a câmera principal
        if (Camera.main != null)
            target = Camera.main.transform;
    }

    void Update()
    {
        if (target == null)
        {
            if (Camera.main != null)
                target = Camera.main.transform;

            return;
        }

        float distance = Vector3.Distance(
            transform.position,
            target.position
        );

        bool visible = distance <= renderDistance;

        // So mexe nos renderers quando o estado muda: estes trilhos estao em lote estatico e
        // escrever "enabled" em todos a cada quadro custava ~3 ms de CPU, mesmo sem mudar nada.
        if (jaAplicou && visible == ultimoEstado)
            return;

        ultimoEstado = visible;
        jaAplicou = true;

        foreach (Renderer renderer in renderers)
        {
            if (renderer != null && renderer.enabled != visible)
                renderer.enabled = visible;
        }
    }
}