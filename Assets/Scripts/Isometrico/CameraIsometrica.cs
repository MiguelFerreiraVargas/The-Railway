using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Câmera isométrica no estilo Project Zomboid: ortográfica, ângulo baixo e fixo, segue o jogador
/// com suavidade, corre um pouco para o lado do mouse e aproxima/afasta em degraus com a rodinha. Fica num CinemachineCamera
/// sem Body/Aim; este script posiciona o objeto e o Cinemachine só copia.
/// </summary>
[RequireComponent(typeof(CinemachineCamera))]
public class CameraIsometrica : MonoBehaviour
{
    public Transform alvo;
    [Tooltip("Altura do ponto que a câmera olha, acima dos pés do jogador.")]
    public float alturaFoco = 1.1f;
    [Range(20f, 80f)] public float inclinacao = 48f;
    public float giro = 45f;
    public float distancia = 20f;
    public float distanciaMin = 7f, distanciaMax = 34f;
    [Tooltip("Distância ao entrar numa casa (mais perto que lá fora).")]
    public float distanciaInterior = 12f;
    [Tooltip("Inclinação dentro de casa (mais de cima: as paredes tampam menos).")]
    [Range(20f, 85f)] public float inclinacaoInterior = 64f;

    /// <summary>Dentro de uma estrutura: usa a inclinação de interior.</summary>
    public bool Interior { get; set; }
    private float inclinacaoAtual = -1f;
    public float campoDeVisao = 30f;
    [Tooltip("Tempo de suavização do seguir (s).")]
    public float suavidade = 0.12f;
    public float velocidadeZoom = 0.012f;

    [Header("Jeito Project Zomboid")]
    [Tooltip("Projeção ortográfica (sem perspectiva), como no Zomboid.")]
    public bool ortografica = true;
    [Tooltip("Inclinação na ortográfica (o Zomboid é baixo, uns 30-35°).")]
    [Range(20f, 80f)] public float inclinacaoOrto = 36f;
    [Range(20f, 85f)] public float inclinacaoOrtoInterior = 46f;
    [Tooltip("Distância da câmera até o Cândido na ortográfica (não muda o tamanho, só o que fica na frente).")]
    public float recuoOrto = 30f;
    [Tooltip("Degraus do zoom (a roda pula de um para o outro).")]
    public float[] degrausZoom = { 8f, 11f, 15f, 20f, 26f, 33f };
    [Tooltip("Quanto a vista corre para o lado do mouse (m, no zoom médio).")]
    public float olharParaMouse = 2.6f;

    private CinemachineCamera cam;
    private Vector3 foco, velFoco, adiante, velAdiante;
    private float distAtual;
    private bool posicionada;

    private void Awake()
    {
        cam = GetComponent<CinemachineCamera>();
        cam.Lens.FieldOfView = campoDeVisao;
        cam.Lens.NearClipPlane = 0.3f;
        cam.Lens.FarClipPlane = 500f;
        distAtual = distancia;
    }

    private void OnEnable() => posicionada = false;

    public Quaternion Rotacao => Quaternion.Euler(inclinacaoAtual >= 0f ? inclinacaoAtual : InclinacaoFora, giro, 0f);

    private float InclinacaoFora => ortografica ? inclinacaoOrto : inclinacao;
    private float InclinacaoDentro => ortografica ? inclinacaoOrtoInterior : inclinacaoInterior;

    // o próximo degrau do zoom a partir da distância atual
    private float Degrau(float atual, int direcao)
    {
        if (degrausZoom == null || degrausZoom.Length == 0) return atual;
        if (direcao < 0) { for (int i = degrausZoom.Length - 1; i >= 0; i--) if (degrausZoom[i] < atual - 0.5f) return degrausZoom[i]; return degrausZoom[0]; }
        for (int i = 0; i < degrausZoom.Length; i++) if (degrausZoom[i] > atual + 0.5f) return degrausZoom[i];
        return degrausZoom[degrausZoom.Length - 1];
    }

    private float ultimaRoda;

    /// <summary>Testes automáticos desligam o olhar para o mouse (o mouse de verdade fica parado em qualquer lugar).</summary>
    public static bool SemOlharAdiante;

    private void LateUpdate()
    {
        if (alvo == null) return;

        bool parado = Time.timeScale == 0f || PauseMenu.IsPaused || Leitura.Aberta;
        if (!parado && Mouse.current != null)
        {
            float roda = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(roda) > 0.01f && !TelaMochila.Aberta)
            {
                if (ortografica)
                {
                    // em degraus, como no Zomboid (um degrau por "clique" da roda)
                    if (Time.unscaledTime - ultimaRoda > 0.12f) { distancia = Degrau(distancia, roda > 0f ? -1 : 1); ultimaRoda = Time.unscaledTime; }
                }
                else distancia = Mathf.Clamp(distancia - roda * velocidadeZoom * distancia, distanciaMin, distanciaMax);
            }
        }

        float alvoInclinacao = Interior ? InclinacaoDentro : InclinacaoFora;
        inclinacaoAtual = inclinacaoAtual < 0f || !posicionada ? alvoInclinacao
            : Mathf.MoveTowards(inclinacaoAtual, alvoInclinacao, 60f * Time.unscaledDeltaTime);

        Vector3 alvoFoco = alvo.position + Vector3.up * alturaFoco;
        if (!posicionada)
        {
            foco = alvoFoco;
            distAtual = distancia;
            velFoco = Vector3.zero;
            posicionada = true;
        }
        else
        {
            foco = Vector3.SmoothDamp(foco, alvoFoco, ref velFoco, suavidade, Mathf.Infinity, Time.unscaledDeltaTime);
            distAtual = Mathf.Lerp(distAtual, distancia, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
        }

        var rot = Rotacao;

        // a vista corre um pouco para o lado do mouse (olhar adiante, como no Zomboid)
        Vector3 alvoAdiante = Vector3.zero;
        if (olharParaMouse > 0f && !parado && Mouse.current != null && !TelaMochila.Aberta && !MapaDoMundo.Aberto && Application.isFocused && PainelDoItem.MouseTeste == null && !SemOlharAdiante)
        {
            Vector2 m = Mouse.current.position.ReadValue();
            if (m.x >= 0f && m.y >= 0f && m.x <= Screen.width && m.y <= Screen.height)
            {
                Vector2 c = new Vector2((m.x / Screen.width - 0.5f) * 2f * Screen.width / Mathf.Max(1f, Screen.height), (m.y / Screen.height - 0.5f) * 2f);
                if (c.magnitude > 1.4f) c = c.normalized * 1.4f;
                // zona morta no meio: o mouse perto do Cândido não mexe a vista
                float forca = Mathf.Clamp01((c.magnitude - 0.25f) / 1.0f);
                Vector3 direita = Vector3.ProjectOnPlane(rot * Vector3.right, Vector3.up).normalized;
                Vector3 frente = Vector3.ProjectOnPlane(rot * Vector3.forward, Vector3.up).normalized;
                if (c.sqrMagnitude > 0.0001f)
                    alvoAdiante = (direita * c.x + frente * c.y / Mathf.Max(0.3f, Mathf.Sin(rot.eulerAngles.x * Mathf.Deg2Rad))).normalized * forca * olharParaMouse * (distAtual / 20f);
            }
        }
        adiante = Vector3.SmoothDamp(adiante, alvoAdiante, ref velAdiante, 0.45f, Mathf.Infinity, Time.unscaledDeltaTime);

        Vector3 treme = Vector3.zero;
        if (tremor > 0.001f && !parado)
        {
            treme = (rot * new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f)) * tremor * 0.25f;
            tremor = Mathf.MoveTowards(tremor, 0f, Time.deltaTime * 2.5f);
        }
        if (ortografica)
        {
            // o tamanho da vista vem da "distância" (mesmo enquadramento que a perspectiva teria)
            float tam = distAtual * Mathf.Tan(campoDeVisao * 0.5f * Mathf.Deg2Rad);
            transform.SetPositionAndRotation(foco + adiante - rot * Vector3.forward * recuoOrto + treme, rot);
            if (!Mathf.Approximately(cam.Lens.OrthographicSize, tam)) cam.Lens.OrthographicSize = tam;
            var principal = Camera.main;
            if (principal != null && !principal.orthographic && principal.GetComponent<CinemachineBrain>() != null) principal.orthographic = true;
        }
        else
        {
            transform.SetPositionAndRotation(foco + adiante - rot * Vector3.forward * distAtual + treme, rot);
            var principal = Camera.main;
            if (principal != null && principal.orthographic && principal.GetComponent<CinemachineBrain>() != null) principal.orthographic = false;
        }
        if (!Mathf.Approximately(cam.Lens.FieldOfView, campoDeVisao)) cam.Lens.FieldOfView = campoDeVisao;
    }

    private static float tremor;

    /// <summary>Um tranco curto na câmera (tiro, pancada).</summary>
    public static void Tremer(float forca) => tremor = Mathf.Max(tremor, forca);

    /// <summary>Cola a câmera no jogador sem suavizar (ex.: depois de teleportar).</summary>
    public void Recentrar() => posicionada = false;
}
