using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Câmera do jogador: isométrica estilo Project Zomboid o jogo todo (não tem mais primeira pessoa).
/// Dentro das casas e estruturas ela chega mais perto e olha mais de cima, sozinha.
/// Na isométrica o WASD anda em relação à tela, o Cândido vira para onde anda, o corpo aparece e o mouse fica livre.
/// Usa o mesmo FirstPersonController (gravidade, stamina, passos continuam iguais).
/// </summary>
[DefaultExecutionOrder(-50)] // antes do FirstPersonController ler o input
public class ModoCamera : MonoBehaviour
{
    public enum Modo { Isometrico, PrimeiraPessoa }

    [SerializeField] private CameraIsometrica cameraIsometrica;
    [Tooltip("Câmera de primeira pessoa (PlayerFollowCamera).")]
    [SerializeField] private CinemachineVirtualCameraBase cameraPrimeiraPessoa;
    [SerializeField] private Transform corpo;
    [Tooltip("Renderers que só fazem sentido em primeira pessoa (cápsula, lanterna na câmera...).")]
    [SerializeField] private Renderer[] soEmPrimeiraPessoa;
    [Tooltip("Graus por segundo que o Cândido gira para a direção em que anda.")]
    [SerializeField] private float velocidadeGiro = 720f;
    [SerializeField] private float tempoDeTransicao = 0.8f;
    [Tooltip("Segundos que o jogador precisa ficar dentro/fora antes de trocar (evita piscar na porta).")]
    [SerializeField] private float tempoParaTrocar = 0.15f;

    public static ModoCamera Instance { get; private set; }

    /// <summary>Só para testes automáticos: substitui o WASD (mesmo formato do input).</summary>
    public static Vector2? MoverTeste;
    /// <summary>Enquanto true o corpo não anda nem vira (ex.: o Cândido levantando do chão no prólogo).</summary>
    public static bool Travado;
    public Modo Atual { get; private set; }
    public bool Isometrico => Atual == Modo.Isometrico;

    private StarterAssetsInputs inputs;
    private FirstPersonController fpc;
    private InputAction acaoMover;
    private Renderer[] rendCorpo;
    private bool dentroAntes;
    private TrainInteraction[] trens = new TrainInteraction[0];
    private float mudouEm;

    private void Awake()
    {
        Instance = this;
        inputs = GetComponent<StarterAssetsInputs>();
        fpc = GetComponent<FirstPersonController>();
        var pi = GetComponent<PlayerInput>();
        acaoMover = pi != null ? pi.actions.FindAction("Move") : null;
        rendCorpo = corpo != null ? corpo.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        var brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
        if (brain != null)
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, tempoDeTransicao);
        trens = FindObjectsByType<TrainInteraction>(FindObjectsSortMode.None);
        dentroAntes = Estrutura.AlgumaComJogador;
        Aplicar(ModoPara(dentroAntes), instantaneo: true);
        mudouEm = -1f;
    }

    public void Definir(Modo modo)
    {
        if (modo != Atual) Aplicar(modo, instantaneo: false);
    }

    /// <summary>Sempre isométrica; dentro ou fora só muda a distância (ver Update).</summary>
    private static Modo ModoPara(bool dentro) => Modo.Isometrico;

    private float distanciaFora = -1f;

    private void Aplicar(Modo modo, bool instantaneo)
    {
        Atual = modo;
        bool iso = modo == Modo.Isometrico;

        if (cameraIsometrica != null)
        {
            var vc = cameraIsometrica.GetComponent<CinemachineCamera>();
            vc.Priority = iso ? 30 : 0;
            if (iso) cameraIsometrica.Recentrar();
            if (instantaneo && Camera.main != null && Camera.main.TryGetComponent<CinemachineBrain>(out var brain))
                brain.ResetState(); // começa já na câmera certa, sem transição
        }

        foreach (var r in rendCorpo)
            if (r != null) r.shadowCastingMode = iso ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        foreach (var r in soEmPrimeiraPessoa)
            if (r != null) r.enabled = !iso;

        if (inputs != null)
        {
            inputs.look = Vector2.zero;
            inputs.cursorInputForLook = !iso;
            inputs.cursorLocked = !iso;
        }

        // a mira do centro da tela só faz sentido em primeira pessoa
        foreach (var img in FindObjectsByType<UnityEngine.UI.Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (img.name == "Mira") img.enabled = !iso;

        if (!iso && !PauseMenu.IsPaused && !Leitura.Aberta)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void Update()
    {
        bool dentro = Estrutura.AlgumaComJogador;
        if (dentro != dentroAntes) { dentroAntes = dentro; mudouEm = Time.time; }
        else if (mudouEm >= 0f && Time.time - mudouEm >= tempoParaTrocar)
        {
            mudouEm = -1f;
            // dentro da estrutura a câmera isométrica chega mais perto e olha mais de cima
            if (cameraIsometrica != null)
            {
                if (dentro && !cameraIsometrica.Interior) { distanciaFora = cameraIsometrica.distancia; cameraIsometrica.distancia = cameraIsometrica.distanciaInterior; }
                else if (!dentro && cameraIsometrica.Interior && distanciaFora > 0f) cameraIsometrica.distancia = distanciaFora;
                cameraIsometrica.Interior = dentro;
            }
            Definir(ModoPara(dentro));
        }

        if (inputs == null) return;
        Vector2 cru = MoverTeste ?? (acaoMover != null ? acaoMover.ReadValue<Vector2>() : inputs.move);

        if (!Isometrico)
        {
            inputs.move = cru;
            return;
        }

        // Isométrico: o mouse não gira a câmera nem o corpo
        inputs.look = Vector2.zero;

        bool sentado = false;
        foreach (var t in trens) if (t != null && t.IsInsideTrain) { sentado = true; break; }

        if (cru.sqrMagnitude < 0.01f || fpc == null || !fpc.enabled || sentado || Travado || Cutscene.Ativa)
        {
            inputs.move = Vector2.zero;
            return;
        }

        // Direção em relação à tela (a câmera isométrica olha na diagonal)
        var camT = Camera.main != null ? Camera.main.transform : transform;
        Vector3 frente = Vector3.ProjectOnPlane(camT.forward, Vector3.up).normalized;
        Vector3 direita = Vector3.ProjectOnPlane(camT.right, Vector3.up).normalized;
        Vector3 desejada = (frente * cru.y + direita * cru.x).normalized;

        var alvo = Quaternion.LookRotation(desejada, Vector3.up);
        // vira suave: rápido no começo da curva e assentando no fim (sem o giro duro de velocidade fixa)
        var suave = Quaternion.Slerp(transform.rotation, alvo, 1f - Mathf.Exp(-14f * Time.deltaTime));
        transform.rotation = Quaternion.RotateTowards(transform.rotation, suave, velocidadeGiro * Time.deltaTime);

        // Anda para a frente do corpo; numa virada grande, freia um pouco até alinhar
        float alinhado = Mathf.Clamp01(Vector3.Dot(transform.forward, desejada) * 0.6f + 0.4f);
        inputs.move = new Vector2(0f, Mathf.Min(1f, cru.magnitude) * alinhado);
    }

    private void LateUpdate()
    {
        // Câmera de fora do trem (V): o mouse gira a câmera, então fica travado e escondido
        if (TrainCameraView.Ativa && !PauseMenu.IsPaused && !Leitura.Aberta)
        {
            if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.visible) Cursor.visible = false;
            return;
        }
        // Mouse livre na isométrica (outros scripts travam ele ao fechar painéis)
        if (Isometrico && !PauseMenu.IsPaused && !Leitura.Aberta)
        {
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }
    }
}
