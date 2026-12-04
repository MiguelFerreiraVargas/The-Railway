using System.Collections;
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
    [Tooltip("Segundos para levantar do banco e ir até a beira da cabine.")]
    public float tempoAteABeira = 0.6f;
    [Tooltip("Segundos do degrau da cabine até o chão.")]
    public float tempoDescer = 0.5f;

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
    /// <summary>O Cândido está descendo da cabine (animação de saída).</summary>
    public bool Descendo { get; private set; }
    /// <summary>Subindo na cabine (anda até a porta, sobe o degrau e vai até o banco).</summary>
    public bool Subindo { get; private set; }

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
                float margem = 10f; // para perto: o obstáculo fica no farol, na frente da locomotiva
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

        if (!subidaFeita && !Subindo && !Descendo)
        {
            StopAllCoroutines();
            StartCoroutine(Subir());
            return;
        }
        subidaFeita = false;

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
    // SUBIR NA CABINE (o contrário da descida: até a porta, o degrau num impulso e o banco)
    // =========================================================

    private bool subidaFeita;

    IEnumerator Subir()
    {
        Subindo = true;
        var fpc = player.GetComponent<FirstPersonController>();
        if (fpc != null) fpc.enabled = false;
        if (characterController != null) characterController.enabled = false;
        StopPlayer();

        Vector3 inicio = player.position;
        Vector3 banco = trainSeat.TransformPoint(seatOffset);
        if (CaminhoDeSubida(inicio, out Vector3 chao, out Vector3 beira, out Vector3 paraDentro))
        {
            // anda até o pé da porta
            Vector3 ate = Vector3.ProjectOnPlane(chao - inicio, Vector3.up);
            float dist = ate.magnitude;
            Quaternion de = player.rotation;
            Quaternion paraPorta = dist > 0.05f ? Quaternion.LookRotation(ate / dist) : Quaternion.LookRotation(paraDentro);
            float tempoAndar = Mathf.Clamp(dist / 2.2f, 0.15f, 1.4f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / tempoAndar)
            {
                player.position = Vector3.Lerp(inicio, chao, Mathf.SmoothStep(0f, 1f, t));
                player.rotation = Quaternion.Slerp(de, paraPorta, Mathf.Clamp01(t * 3f));
                yield return null;
            }
            // vira para a cabine, agacha um pouco e sobe o degrau num impulso
            Quaternion paraCabine = Quaternion.LookRotation(paraDentro);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f)
            {
                player.rotation = Quaternion.Slerp(player.rotation, paraCabine, Mathf.Clamp01(Time.deltaTime * 14f));
                player.position = chao - Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.06f;
                yield return null;
            }
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, tempoDescer * 1.25f))
            {
                Vector3 p = Vector3.Lerp(chao, beira, Mathf.SmoothStep(0f, 1f, t));
                // a subida vem antes de andar para dentro: o pé sobe primeiro
                p.y = Mathf.Lerp(chao.y, beira.y, 1f - (1f - t) * (1f - t)) + Mathf.Sin(t * Mathf.PI) * 0.16f;
                player.position = p;
                player.rotation = Quaternion.Slerp(player.rotation, paraCabine, Mathf.Clamp01(Time.deltaTime * 12f));
                yield return null;
            }
            inicio = beira;
        }

        // anda até o banco e vira para a frente do trem
        Vector3 ateBanco = Vector3.ProjectOnPlane(banco - inicio, Vector3.up);
        Quaternion deBanco = player.rotation;
        Quaternion paraBanco = ateBanco.sqrMagnitude > 0.01f ? Quaternion.LookRotation(ateBanco.normalized) : player.rotation;
        Vector3 frenteTrem = Vector3.ProjectOnPlane(trainSeat.forward, Vector3.up);
        Quaternion sentado = frenteTrem.sqrMagnitude > 0.01f ? Quaternion.LookRotation(frenteTrem.normalized) : paraBanco;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, tempoAteABeira))
        {
            player.position = Vector3.Lerp(inicio, banco, Mathf.SmoothStep(0f, 1f, t));
            player.rotation = Quaternion.Slerp(deBanco, t < 0.7f ? paraBanco : sentado, Mathf.Clamp01(t < 0.7f ? t * 3f : (t - 0.7f) / 0.3f));
            yield return null;
        }
        player.rotation = sentado;

        if (characterController != null) characterController.enabled = true;
        if (fpc != null) fpc.enabled = true;
        Subindo = false;
        subidaFeita = true;
        EnterTrain();
    }

    /// <summary>Caminho de subida: o pé da porta do lado do trem em que o Cândido está, e a beira da cabine.</summary>
    bool CaminhoDeSubida(Vector3 de, out Vector3 chao, out Vector3 beira, out Vector3 paraDentro)
    {
        chao = beira = paraDentro = Vector3.zero;
        var ti = GetComponent<TremInteragivel>();
        if (ti == null || ti.Porta == null) return false;
        Vector3 porta = transform.InverseTransformPoint(ti.Porta.transform.position);
        float lado = Mathf.Abs(porta.z);
        float metro = 1f / Mathf.Max(1e-6f, transform.lossyScale.x);
        Vector3 banco = transform.InverseTransformPoint(trainSeat.TransformPoint(seatOffset));
        float preferido = transform.InverseTransformPoint(de).z >= 0f ? 1f : -1f;
        foreach (float s in new[] { preferido, -preferido })
        {
            Vector3 f = transform.TransformDirection(new Vector3(0f, 0f, s)); f.y = 0f; f.Normalize();
            Vector3 c = transform.TransformPoint(new Vector3(porta.x, banco.y, s * lado)) + f * 0.9f;
            if (!Chao(c, out float y)) continue;
            c.y = y;
            if (Ocupado(c)) continue;
            chao = c;
            beira = transform.TransformPoint(new Vector3(porta.x, banco.y, s * (lado - 0.35f * metro)));
            paraDentro = -f;
            return true;
        }
        return false;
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

        StopAllCoroutines();
        StartCoroutine(Descer());
    }

    // =========================================================
    // DESCER DA CABINE (pelo lado que a câmera vê, andando e pulando o degrau)
    // =========================================================

    IEnumerator Descer()
    {
        Descendo = true;
        var fpc = player.GetComponent<FirstPersonController>();
        if (fpc != null) fpc.enabled = false;
        if (characterController != null) characterController.enabled = false;
        StopPlayer();

        Vector3 inicio = player.position;
        Vector3 beira, chao, fora;
        if (!CaminhoDeDescida(inicio, out beira, out chao, out fora))
        {
            beira = inicio;
            chao = exitPoint.position;
            fora = Vector3.ProjectOnPlane(exitPoint.position - inicio, Vector3.up);
            fora = fora.sqrMagnitude > 0.001f ? fora.normalized : player.forward;
        }

        // levanta do banco e vai até a beira da cabine
        Vector3 ate = Vector3.ProjectOnPlane(beira - inicio, Vector3.up);
        Quaternion girouDe = player.rotation;
        Quaternion paraBeira = ate.sqrMagnitude > 0.01f ? Quaternion.LookRotation(ate.normalized) : Quaternion.LookRotation(fora);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, tempoAteABeira))
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            player.position = Vector3.Lerp(inicio, beira, e);
            player.rotation = Quaternion.Slerp(girouDe, paraBeira, Mathf.Clamp01(t * 3f));
            yield return null;
        }

        // vira para fora e desce o degrau num pulinho
        Quaternion paraFora = Quaternion.LookRotation(fora);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, tempoDescer))
        {
            Vector3 p = Vector3.Lerp(beira, chao, t);
            p.y = Mathf.Lerp(beira.y, chao.y, t * t) + Mathf.Sin(t * Mathf.PI) * 0.18f;
            player.position = p;
            player.rotation = Quaternion.Slerp(player.rotation, paraFora, Mathf.Clamp01(Time.deltaTime * 12f));
            yield return null;
        }
        player.position = chao;
        player.rotation = paraFora;

        if (characterController != null) characterController.enabled = true;
        if (fpc != null) fpc.enabled = true;
        Physics.SyncTransforms();
        StopPlayer();
        Descendo = false;
    }

    /// <summary>
    /// Caminho de saída pela porta da cabine, do lado do trem que fica de frente para a câmera isométrica
    /// (se esse lado estiver tomado por árvore ou pedra, desce pelo outro). Em coordenadas do trem, +z é o lado esquerdo.
    /// </summary>
    bool CaminhoDeDescida(Vector3 inicio, out Vector3 beira, out Vector3 chao, out Vector3 fora)
    {
        beira = chao = fora = Vector3.zero;
        var ti = GetComponent<TremInteragivel>();
        if (ti == null || ti.Porta == null) return false;
        Vector3 porta = transform.InverseTransformPoint(ti.Porta.transform.position);
        float lado = Mathf.Abs(porta.z);
        float metro = 1f / Mathf.Max(1e-6f, transform.lossyScale.x);

        // de que lado está a câmera (a isométrica; a de fora do trem volta para ela ao descer)
        Vector3 paraCamera;
        var iso = FindFirstObjectByType<CameraIsometrica>();
        if (iso != null) paraCamera = -(iso.Rotacao * Vector3.forward);
        else if (Camera.main != null) paraCamera = Camera.main.transform.position - transform.position;
        else paraCamera = transform.forward;
        float preferido = transform.InverseTransformDirection(paraCamera).z >= 0f ? 1f : -1f;
        LadoDaUltimaDescida = 0f;

        Vector3 inicioLocal = transform.InverseTransformPoint(inicio);
        foreach (float s in new[] { preferido, -preferido })
        {
            Vector3 b = transform.TransformPoint(new Vector3(porta.x, inicioLocal.y, s * (lado - 0.35f * metro)));
            Vector3 f = transform.TransformDirection(new Vector3(0f, 0f, s)); f.y = 0f; f.Normalize();
            Vector3 c = transform.TransformPoint(new Vector3(porta.x, inicioLocal.y, s * lado)) + f * 0.9f;
            if (!Chao(c, out float y)) continue;
            c.y = y;
            if (Ocupado(c)) continue;
            beira = b; chao = c; fora = f;
            LadoDaUltimaDescida = s;
            return true;
        }
        return false;
    }

    /// <summary>Para testes: +1 desceu pela esquerda do trem, -1 pela direita, 0 pelo ponto fixo de saída.</summary>
    public float LadoDaUltimaDescida { get; private set; }

    // altura do chão embaixo do ponto (ignora o próprio trem, o jogador e gatilhos)
    bool Chao(Vector3 p, out float y)
    {
        y = 0f;
        var hits = Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
        float melhor = float.MaxValue;
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(transform) || h.collider.transform.IsChildOf(player)) continue;
            if (h.distance < melhor) { melhor = h.distance; y = h.point.y; }
        }
        return melhor < float.MaxValue;
    }

    // tem árvore, pedra ou parede onde o Cândido ia pisar?
    bool Ocupado(Vector3 pe)
    {
        float raio = characterController != null ? characterController.radius : 0.4f;
        float altura = characterController != null ? characterController.height : 1.8f;
        var a = pe + Vector3.up * (raio + 0.1f);
        var b = pe + Vector3.up * Mathf.Max(raio + 0.1f, altura - raio);
        foreach (var c in Physics.OverlapCapsule(a, b, raio * 0.9f, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(transform) && !c.transform.IsChildOf(player) && !(c is TerrainCollider)) return true;
        return false;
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