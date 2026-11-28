using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;
using StarterAssets;

public class TrainInteraction : MonoBehaviour, ISaveState
{
    [Header("Spline")]
    public SplineAnimate splineAnimate;

    [Header("Velocidade")]
    public float maxSpeed = 15f;
    public float accelerationTime = 8f;
    public float decelerationTime = 5f;

    [Header("Player")]
    public Transform player;
    public Transform trainSeat;

    [Header("Ajuste do assento")]
    public Vector3 seatOffset = Vector3.zero;

    [Header("Saída")]
    public Transform exitPoint;

    [Header("Player Input")]
    public StarterAssetsInputs playerInputs;

    [Header("Áudio do Trem")]
    [Tooltip("AudioSource usado para o som de movimento do trem (deixe em Loop).")]
    public AudioSource audioSourceMovimento;
    public AudioClip clipMovimento;

    [Tooltip("Pitch do som de movimento quando o trem está devagar/parando.")]
    public float pitchMinimo = 0.7f;

    [Tooltip("Pitch do som de movimento quando o trem está na velocidade máxima.")]
    public float pitchMaximo = 1.5f;

    [Tooltip("AudioSource usado para o som de freio (toca uma vez, não precisa de loop).")]
    public AudioSource audioSourceFreio;
    public AudioClip clipFreio;

    private SplineContainer splineContainer;
    private CharacterController characterController;

    // Carvão da locomotiva (opcional): sem ele o trem não sai e, se acabar, freia sozinho
    private CombustivelTrem combustivel;

    private bool insideTrain = false;

    // Permite que outros scripts saibam se o jogador está no trem
    public bool IsInsideTrain => insideTrain;

    private bool accelerating = false;
    private bool braking = false;
    private bool waitingToExit = false;

    private float currentSpeed = 0f;
    private float splinePosition = 0f;
    private float splineLength = 0f;

    // Controla transições de estado pra saber quando tocar o som de freio uma única vez
    private bool _estavaFreando = false;

    /// <summary>Onde o trem está no trilho (0 = começo, 1 = fim da linha).</summary>
    public float PosicaoNoTrilho => splinePosition;
    public float VelocidadeAtual => currentSpeed;
    /// <summary>Disparado uma vez quando o trem chega ao fim da linha.</summary>
    public static event System.Action ChegouAoFim;
    private bool avisouFim;
    private EventoFerrovia eventoParado;

    void Awake()
    {
        if (splineAnimate == null)
        {
            splineAnimate = GetComponent<SplineAnimate>();
        }

        if (splineAnimate != null)
        {
            splineContainer = splineAnimate.Container;
        }

        if (player != null)
        {
            characterController =
                player.GetComponent<CharacterController>();
        }

        combustivel = GetComponentInChildren<CombustivelTrem>();
    }

    void Start()
    {
        if (splineContainer == null)
        {
            Debug.LogError(
                "TrainInteraction: não encontrou o Spline Container!"
            );

            return;
        }

        splineLength =
            splineContainer.CalculateLength();

        if (splineAnimate != null)
        {
            splineAnimate.Pause();
        }

        if (audioSourceMovimento != null)
        {
            audioSourceMovimento.loop = true;
            audioSourceMovimento.playOnAwake = false;

            if (clipMovimento != null)
            {
                audioSourceMovimento.clip = clipMovimento;
            }
        }

        if (audioSourceFreio != null)
        {
            audioSourceFreio.loop = false;
            audioSourceFreio.playOnAwake = false;
        }
    }

    void Update()
    {
        if (splineContainer == null)
            return;

        if (!insideTrain && !braking)
        {
            AtualizarSomMovimento();
            return;
        }

        // =====================================================
        // ACELERAÇÃO
        // =====================================================

        if (accelerating)
        {
            float acceleration =
                maxSpeed /
                Mathf.Max(
                    accelerationTime,
                    0.01f
                );

            currentSpeed =
                Mathf.MoveTowards(
                    currentSpeed,
                    maxSpeed,
                    acceleration * Time.deltaTime
                );

            if (currentSpeed >= maxSpeed)
            {
                currentSpeed = maxSpeed;
                accelerating = false;
            }
        }

        // =====================================================
        // FREIO
        // =====================================================

        if (braking)
        {
            // Assim que o freio começa, toca o som de freio uma única vez
            if (!_estavaFreando)
            {
                TocarSomFreio();
            }

            float deceleration =
                maxSpeed /
                Mathf.Max(
                    decelerationTime,
                    0.01f
                );

            currentSpeed =
                Mathf.MoveTowards(
                    currentSpeed,
                    0f,
                    deceleration * Time.deltaTime
                );

            // =================================================
            // TREM PAROU
            // =================================================

            if (currentSpeed <= 0.001f)
            {
                currentSpeed = 0f;
                braking = false;

                SetTrainPosition();

                if (waitingToExit)
                {
                    waitingToExit = false;

                    ExitPlayer();
                }
            }
        }

        _estavaFreando = braking;

        // =====================================================
        // MOVIMENTO
        // =====================================================

        if (currentSpeed > 0f &&
            splineLength > 0f)
        {
            // gasta carvão pelo caminho; acabou, freia (o jogador continua sentado)
            if (combustivel != null &&
                !combustivel.Gastar(currentSpeed * Time.deltaTime) &&
                !braking)
            {
                accelerating = false;
                braking = true;
                Narrador.Falar("Acabou o carvão... ela tá parando.");
            }

            float movement =
                (currentSpeed / splineLength) *
                Time.deltaTime;

            // obstáculo nos trilhos à frente: freia a tempo e não passa dele
            float tBloq = EventoFerrovia.ProximoBloqueio(splinePosition, out var evento);
            if (tBloq <= 1f)
            {
                float margem = 14f;
                float metros = (tBloq - splinePosition) * splineLength - margem;
                float desacel = maxSpeed / Mathf.Max(decelerationTime, 0.01f);
                float paraFrear = currentSpeed * currentSpeed / (2f * desacel);
                if (metros <= paraFrear + 1f && !braking)
                {
                    accelerating = false;
                    braking = true;
                    if (evento != eventoParado) Narrador.Falar("Tem alguma coisa nos trilhos! Freia, freia...");
                }
                float limite = tBloq - margem / splineLength;
                if (splinePosition + movement >= limite)
                {
                    movement = Mathf.Max(0f, limite - splinePosition);
                    currentSpeed = 0f;
                    accelerating = false;
                    braking = false;
                    if (evento != null && evento != eventoParado) { eventoParado = evento; evento.TremParou(); }
                }
            }

            splinePosition += movement;

            splinePosition =
                Mathf.Clamp01(
                    splinePosition
                );

            SetTrainPosition();

            // =================================================
            // FINAL DO SPLINE
            // =================================================

            if (splinePosition >= 1f)
            {
                splinePosition = 1f;

                currentSpeed = 0f;
                accelerating = false;
                braking = false;

                SetTrainPosition();

                Debug.Log(
                    "Trem chegou ao final do spline."
                );
                if (!avisouFim) { avisouFim = true; ChegouAoFim?.Invoke(); }

                if (waitingToExit)
                {
                    waitingToExit = false;

                    ExitPlayer();
                }
            }
        }

        AtualizarSomMovimento();
    }

    // Toca/ajusta o som de movimento do trem. O pitch varia de acordo
    // com a proporção entre a velocidade atual e a velocidade máxima.
    void AtualizarSomMovimento()
    {
        if (audioSourceMovimento == null || clipMovimento == null)
            return;

        bool deveTocar = currentSpeed > 0.01f;

        if (deveTocar)
        {
            float proporcaoVelocidade = Mathf.Clamp01(currentSpeed / maxSpeed);

            audioSourceMovimento.pitch =
                Mathf.Lerp(pitchMinimo, pitchMaximo, proporcaoVelocidade);

            if (!audioSourceMovimento.isPlaying)
            {
                audioSourceMovimento.Play();
            }
        }
        else if (audioSourceMovimento.isPlaying)
        {
            audioSourceMovimento.Stop();
        }
    }

    // Toca o som de freio uma única vez, no instante em que o freio começa.
    void TocarSomFreio()
    {
        if (audioSourceFreio == null || clipFreio == null)
            return;

        audioSourceFreio.PlayOneShot(clipFreio);
    }

    // ---------------------------------------------------------- save
    public string ChaveSave => "trem.posicao";

    public string CapturarEstado() => JsonUtility.ToJson(new PosicaoSalva { t = splinePosition });

    public void RestaurarEstado(string json)
    {
        // o trem volta parado no ponto em que estava (não anda sozinho ao carregar)
        splinePosition = Mathf.Clamp01(JsonUtility.FromJson<PosicaoSalva>(json).t);
        currentSpeed = 0f;
        accelerating = false;
        braking = false;
        avisouFim = splinePosition >= 1f;
        SetTrainPosition();
    }

    [System.Serializable]
    private class PosicaoSalva { public float t; }

    void SetTrainPosition()
    {
        if (splineContainer == null)
            return;

        if (!splineContainer.Evaluate(
            splinePosition,
            out float3 position,
            out float3 tangent,
            out float3 upVector))
        {
            return;
        }

        if (math.lengthsq(tangent) < 0.0001f)
            return;

        transform.position =
            (Vector3)position;

        Quaternion rotation =
            Quaternion.LookRotation(
                ((Vector3)tangent).normalized,
                ((Vector3)upVector).normalized
            );

        rotation *=
            Quaternion.Euler(
                0f,
                -90f,
                0f
            );

        transform.rotation =
            rotation;
    }

    void LateUpdate()
    {
        if (!insideTrain)
            return;

        if (player == null ||
            trainSeat == null)
            return;

        if (playerInputs != null)
        {
            playerInputs.MoveInput(
                Vector2.zero
            );

            playerInputs.JumpInput(
                false
            );

            playerInputs.SprintInput(
                false
            );
        }

        Vector3 seatPosition =
            trainSeat.TransformPoint(
                seatOffset
            );

        player.position =
            seatPosition;
    }

    public void ToggleTrain()
    {
        Debug.Log(
            "ToggleTrain() FOI CHAMADO!"
        );

        if (insideTrain)
        {
            RequestExitTrain();
        }
        else
        {
            EnterTrain();
        }
    }

    void EnterTrain()
    {
        Debug.Log(
            "ENTRANDO NO TREM!"
        );

        if (splineContainer == null)
        {
            Debug.LogError(
                "ERRO: Spline Container não encontrado!"
            );

            return;
        }

        if (player == null)
        {
            Debug.LogError(
                "ERRO: Player não configurado!"
            );

            return;
        }

        if (trainSeat == null)
        {
            Debug.LogError(
                "ERRO: Train Seat não configurado!"
            );

            return;
        }

        insideTrain = true;
        accelerating = combustivel == null || combustivel.TemCarvao;

        if (!accelerating)
        {
            Narrador.Falar("Sem carvão no tênder ela não sai do lugar.");
        }
        braking = false;
        waitingToExit = false;

        currentSpeed = 0f;

        SetTrainPosition();

        if (characterController != null)
        {
            characterController.enabled = false;
        }

        player.position =
            trainSeat.TransformPoint(
                seatOffset
            );

        if (characterController != null)
        {
            characterController.enabled = true;
        }

        StopPlayer();

        Debug.Log(
            "Trem começou a acelerar!"
        );
    }

    // =========================================================
    // PEDIDO PARA SAIR
    // =========================================================

    void RequestExitTrain()
    {
        Debug.Log(
            "SAÍDA SOLICITADA - TREM VAI PARAR PRIMEIRO!"
        );

        if (currentSpeed <= 0.001f)
        {
            currentSpeed = 0f;
            braking = false;
            accelerating = false;

            ExitPlayer();

            return;
        }

        accelerating = false;
        braking = true;

        waitingToExit = true;

        Debug.Log(
            "Jogador continua dentro do trem enquanto ele freia."
        );
    }

    // =========================================================
    // SAIR DE VERDADE
    // =========================================================

    void ExitPlayer()
    {
        Debug.Log(
            "TREM PAROU - AGORA O PLAYER VAI SAIR!"
        );

        insideTrain = false;
        accelerating = false;
        braking = false;
        waitingToExit = false;

        if (exitPoint == null)
        {
            Debug.LogError(
                "ERRO: ExitPoint não configurado!"
            );

            return;
        }

        if (characterController != null)
        {
            characterController.enabled = false;
        }

        player.position =
            exitPoint.position;

        player.rotation =
            exitPoint.rotation;

        if (characterController != null)
        {
            characterController.enabled = true;
        }

        StopPlayer();
    }

    void StopPlayer()
    {
        if (playerInputs == null)
            return;

        playerInputs.MoveInput(
            Vector2.zero
        );

        playerInputs.JumpInput(
            false
        );

        playerInputs.SprintInput(
            false
        );
    }
}