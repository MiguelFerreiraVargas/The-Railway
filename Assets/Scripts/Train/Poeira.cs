using UnityEngine;

/// <summary>
/// Nuvenzinhas de poeira e lascas soltas uma vez só (pedra caindo, árvore arrastada, golpe de machado).
/// O material vem de Resources/Particulas/Poeira (entra no build); o sistema se apaga sozinho.
/// </summary>
public static class Poeira
{
    private static Material mat;

    private static Material Mat()
    {
        if (mat != null) return mat;
        mat = Resources.Load<Material>("Particulas/Poeira");
        if (mat == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh != null) mat = new Material(sh);
        }
        return mat;
    }

    /// <summary>Poeira que sobe devagar e some.</summary>
    public static void Soltar(Vector3 onde, int quantidade = 14, float tamanho = 0.6f, Color? cor = null)
        => Criar(onde, quantidade, tamanho * 0.5f, tamanho, 0.2f, 1.1f, -0.03f, 0.9f, 1.8f, cor ?? new Color(0.55f, 0.5f, 0.42f, 0.45f));

    /// <summary>Lascas de madeira que pulam e caem (golpe de machado).</summary>
    public static void Lascas(Vector3 onde, int quantidade = 12)
        => Criar(onde, quantidade, 0.03f, 0.07f, 1.8f, 3.2f, 1.2f, 0.5f, 0.9f, new Color(0.62f, 0.47f, 0.3f, 1f));

    private static void Criar(Vector3 onde, int qtd, float tamMin, float tamMax, float velMin, float velMax, float gravidade, float vidaMin, float vidaMax, Color cor)
    {
        var m = Mat();
        if (m == null) return;
        var go = new GameObject("Poeira");
        go.transform.position = onde;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // o cone aponta para cima
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false; main.playOnAwake = false; main.duration = 0.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(vidaMin, vidaMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(velMin, velMax);
        main.startSize = new ParticleSystem.MinMaxCurve(tamMin, tamMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravidade;
        main.startColor = cor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)qtd) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 55f; sh.radius = 0.25f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var tam = ps.sizeOverLifetime; tam.enabled = true; tam.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f));
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
        ps.Play();
    }
}
