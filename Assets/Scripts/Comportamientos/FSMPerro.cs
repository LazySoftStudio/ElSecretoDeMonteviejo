using UnityEngine;
using UnityEngine.AI;
using BehaviourAPI.Core;
using BehaviourAPI.Core.Actions;
using BehaviourAPI.Core.Perceptions;
using BehaviourAPI.StateMachines;
using BehaviourAPI.UnityToolkit;

[RequireComponent(typeof(NavMeshAgent))]
public class PerroBehaviourRunner : BehaviourRunner
{
    public enum EstadoPerro
    {
        Caminando,
        Idle,
        Girando,
        Sentado,
        Levantandose,
        Oliendo,
        Ladrando,
        Corriendo,
        Saltando,
        Aullando
    }

    [Header("Parametros de movimiento y percepcion")]
    [SerializeField] private float turnSpeed = 240f;
    [SerializeField] private float moveSpeed = 2.0f;
    [SerializeField] private float runSpeed = 5.5f;
    [SerializeField] private float interactionRange = 2.5f;
    [SerializeField] private float detectionRadius = 3.0f;
    [SerializeField] private float barkDuration = 2.0f;
    [SerializeField] private float howlDelay = 10f;
    [SerializeField] private float sniffDuration = 3.0f;
    [Range(0f, 100f)][SerializeField] private float jumpProbability = 15f;
    [SerializeField] private float characterDetectionRadius = 4.0f;

    [Header("Proximidad con el jugador")]
    [SerializeField] private Transform jugador;
    [SerializeField] private string tagJugador = "Player";
    [SerializeField] private float distanciaSentarse = 2.5f;
    [SerializeField] private float margenSalida = 2.0f;
    [SerializeField] private float cooldownReSentarse = 1.5f;
    [SerializeField] private bool sentarseSoloSiEstaCerca = true;

    [Header("Capas de deteccion")]
    [SerializeField] private LayerMask capaProps;
    [SerializeField] private LayerMask capaPersonajes;
    [Range(0f, 1f)][SerializeField] private float probOlerProp = 0.35f;
    [Range(0f, 1f)][SerializeField] private float probLadrarPersonaje = 0.25f;
    [SerializeField] private float cooldownDeteccion = 4.0f;

    [Header("Sniff aleatorio")]
    [SerializeField] private float intervaloChequeoSniff = 1.5f;
    [Range(0f, 1f)][SerializeField] private float probSniffAleatorio = 0.12f;

    [Header("Navegacion, peleas y animacion")]
    [SerializeField] private float radioBusquedaDestino = 12f;
    [SerializeField] private float distanciaLlegada = 0.35f;
    [SerializeField] private float distanciaLlegadaPelea = 2.2f;
    [SerializeField] private Vector2 rangoEsperaIdle = new Vector2(1.0f, 2.5f);
    [SerializeField] private float duracionLevantarse = 1.0f;
    [SerializeField] private float duracionSalto = 0.8f;
    [SerializeField] private float duracionAullido = 4.0f;
    [SerializeField] private Animator animator;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clipLadrido;
    [SerializeField] private AudioClip clipAullido;

    [Header("Obstaculos y anti-atasco")]
    [SerializeField] private float distanciaObstaculo = 1.1f;
    [SerializeField] private LayerMask capaObstaculos = ~0;
    [SerializeField] private float tiempoAtascoParaGirar = 1.0f;
    [SerializeField] private float tiempoMaximoCaminando = 8.0f;

    private NavMeshAgent agent;
    private EstadoPerro estadoActual;
    private EstadoPerro estadoAnterior;
    private bool tieneEventoPendiente;
    private EstadoPerro eventoPendiente;
    private float temporizador;
    private float temporizadorCooldown;
    private float temporizadorCooldownSentarse;
    private float temporizadorAullidoNocturno;
    private float temporizadorChequeoSniff;
    private float tiempoSinAvanzar;
    private float tiempoCaminandoActual;
    private bool forzarGiroPorObstaculo;
    private bool esDeNoche;
    private Quaternion rotacionObjetivo;
    private Transform objetivoInteraccion;
    private Transform objetivoLadrido;
    private Vector3 destinoPelea;

    protected override void Init()
    {
        agent = GetComponent<NavMeshAgent>();
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
        if (jugador == null && !string.IsNullOrEmpty(tagJugador))
        {
            GameObject objJugador = GameObject.FindGameObjectWithTag(tagJugador);
            if (objJugador != null)
            {
                jugador = objJugador.transform;
            }
        }

        temporizadorChequeoSniff = intervaloChequeoSniff;
        estadoAnterior = EstadoPerro.Caminando;
        base.Init();
    }

    private void Update()
    {
        if (temporizadorCooldown > 0f)
        {
            temporizadorCooldown -= Time.deltaTime;
        }

        if (temporizadorCooldownSentarse > 0f)
        {
            temporizadorCooldownSentarse -= Time.deltaTime;
        }

        ActualizarTemporizadorAullidoNocturno();
        ActualizarProximidadJugador();
    }

    protected override BehaviourGraph CreateGraph()
    {
        FSM fsm = new FSM();

        State caminando = fsm.CreateState("Caminando", new FunctionalAction(EntrarCaminando, ActualizarCaminando));
        State idle = fsm.CreateState("Idle", new FunctionalAction(EntrarIdle, ActualizarIdle));
        State girando = fsm.CreateState("Girando", new FunctionalAction(EntrarGirando, ActualizarGirando));
        State sentado = fsm.CreateState("Sentado", new FunctionalAction(EntrarSentado, ActualizarSentado));
        State levantandose = fsm.CreateState("Levantandose", new FunctionalAction(EntrarLevantandose, ActualizarLevantandose));
        State oliendo = fsm.CreateState("Oliendo", new FunctionalAction(EntrarOliendo, ActualizarOliendo));
        State ladrando = fsm.CreateState("Ladrando", new FunctionalAction(EntrarLadrando, ActualizarLadrando));
        State corriendo = fsm.CreateState("Corriendo", new FunctionalAction(EntrarCorriendo, ActualizarCorriendo));
        State saltando = fsm.CreateState("Saltando", new FunctionalAction(EntrarSaltando, ActualizarSaltando));
        State aullando = fsm.CreateState("Aullando", new FunctionalAction(EntrarAullando, ActualizarAullando));

        // Patrulla base
        fsm.CreateTransition("LlegarDestino", caminando, idle, new ConditionPerception(HaLlegadoADestino));
        fsm.CreateTransition("FinIdle", idle, girando, new ConditionPerception(TemporizadorTerminado));
        fsm.CreateTransition("FinGiro", girando, caminando, new ConditionPerception(HaTerminadoGiro));

        // Reacciones locales desde Caminando
        fsm.CreateTransition("CaminarAOler", caminando, oliendo, new ConditionPerception(DebeOler));
        fsm.CreateTransition("CaminarALadrar", caminando, ladrando, new ConditionPerception(DebeLadrar));
        fsm.CreateTransition("FinOler", oliendo, idle, new ConditionPerception(TemporizadorTerminado));
        fsm.CreateTransition("FinLadrar", ladrando, idle, new ConditionPerception(TemporizadorTerminado));

        // Proximidad con el jugador
        ConditionPerception percCerca = new ConditionPerception(JugadorCerca);
        fsm.CreateTransition("CaminarASentado", caminando, sentado, percCerca);
        fsm.CreateTransition("IdleASentado", idle, sentado, percCerca);
        fsm.CreateTransition("GirarASentado", girando, sentado, percCerca);
        fsm.CreateTransition("OlerASentado", oliendo, sentado, percCerca);
        fsm.CreateTransition("LadrarASentado", ladrando, sentado, percCerca);

        fsm.CreateTransition("SentadoALevantarse", sentado, levantandose, new ConditionPerception(JugadorLejos));
        fsm.CreateTransition("LevantarseACaminar", levantandose, caminando, new ConditionPerception(TemporizadorTerminado));

        // Eventos push (pelea, salto, aullido)
        ConditionPerception percCorrer = new ConditionPerception(DebeCorrerAPelea);
        fsm.CreateTransition("CaminarACorrer", caminando, corriendo, percCorrer);
        fsm.CreateTransition("IdleACorrer", idle, corriendo, percCorrer);
        fsm.CreateTransition("GirarACorrer", girando, corriendo, percCorrer);
        fsm.CreateTransition("OlerACorrer", oliendo, corriendo, percCorrer);
        fsm.CreateTransition("LadrarACorrer", ladrando, corriendo, percCorrer);
        fsm.CreateTransition("CorrerALadrar", corriendo, ladrando, new ConditionPerception(HaLlegadoAPelea));

        ConditionPerception percSaltar = new ConditionPerception(DebeSaltar);
        fsm.CreateTransition("CaminarASaltar", caminando, saltando, percSaltar);
        fsm.CreateTransition("IdleASaltar", idle, saltando, percSaltar);
        fsm.CreateTransition("GirarASaltar", girando, saltando, percSaltar);
        fsm.CreateTransition("OlerASaltar", oliendo, saltando, percSaltar);
        fsm.CreateTransition("LadrarASaltar", ladrando, saltando, percSaltar);
        fsm.CreateTransition("SaltarACaminar", saltando, caminando, new ConditionPerception(SaltoACaminar));
        fsm.CreateTransition("SaltarAIdle", saltando, idle, new ConditionPerception(SaltoAIdle));

        ConditionPerception percAullar = new ConditionPerception(DebeAullar);
        fsm.CreateTransition("CaminarAAullar", caminando, aullando, percAullar);
        fsm.CreateTransition("IdleAAullar", idle, aullando, percAullar);
        fsm.CreateTransition("GirarAAullar", girando, aullando, percAullar);
        fsm.CreateTransition("OlerAAullar", oliendo, aullando, percAullar);
        fsm.CreateTransition("LadrarAAullar", ladrando, aullando, percAullar);
        fsm.CreateTransition("AullarACaminar", aullando, caminando, new ConditionPerception(TemporizadorTerminado));

        return fsm;
    }

    // --- API publica compatible con FSMPerro ---
    public void EstablecerEsDeNoche(bool deNoche)
    {
        esDeNoche = deNoche;
        if (!esDeNoche)
        {
            temporizadorAullidoNocturno = 0f;
        }
    }

    public void RecibirPeleaCerca(Vector3 posicionPelea)
    {
        if (estadoActual == EstadoPerro.Sentado)
        {
            return;
        }

        destinoPelea = posicionPelea;
        objetivoLadrido = null;
        tieneEventoPendiente = true;
        eventoPendiente = EstadoPerro.Corriendo;
    }

    public void RecibirEventoSalto()
    {
        if (estadoActual == EstadoPerro.Sentado || estadoActual == EstadoPerro.Levantandose)
        {
            return;
        }

        float tirada = Random.Range(0f, 100f);
        if (tirada <= jumpProbability)
        {
            estadoAnterior = estadoActual;
            tieneEventoPendiente = true;
            eventoPendiente = EstadoPerro.Saltando;
        }
    }

    public void RecibirHoraAullar()
    {
        if (estadoActual == EstadoPerro.Sentado || estadoActual == EstadoPerro.Levantandose)
        {
            return;
        }

        temporizadorAullidoNocturno = 0f;
        tieneEventoPendiente = true;
        eventoPendiente = EstadoPerro.Aullando;
    }

    public void EmpezarInteraccion(Transform objetivo)
    {
        if (estadoActual == EstadoPerro.Sentado)
        {
            return;
        }

        objetivoInteraccion = objetivo;
        estadoAnterior = (estadoActual == EstadoPerro.Levantandose) ? EstadoPerro.Caminando : estadoActual;
        tieneEventoPendiente = true;
        eventoPendiente = EstadoPerro.Sentado;
    }

    public void TerminarInteraccion()
    {
        if (estadoActual != EstadoPerro.Sentado)
        {
            return;
        }

        objetivoInteraccion = null;
        temporizadorCooldownSentarse = cooldownReSentarse;
        tieneEventoPendiente = true;
        eventoPendiente = EstadoPerro.Levantandose;
    }

    // --- Logica de proximidad y noche ---
    private void ActualizarProximidadJugador()
    {
        if (!sentarseSoloSiEstaCerca)
        {
            return;
        }

        if (jugador == null)
        {
            if (estadoActual == EstadoPerro.Sentado)
            {
                TerminarInteraccion();
            }
            return;
        }

        if (estadoActual == EstadoPerro.Corriendo || estadoActual == EstadoPerro.Aullando || estadoActual == EstadoPerro.Levantandose)
        {
            return;
        }

        float distancia = Vector3.Distance(transform.position, jugador.position);

        if (estadoActual == EstadoPerro.Sentado)
        {
            if (distancia > distanciaSentarse + margenSalida)
            {
                TerminarInteraccion();
            }
        }
        else
        {
            if (temporizadorCooldownSentarse <= 0f && distancia <= distanciaSentarse)
            {
                EmpezarInteraccion(jugador);
            }
        }
    }

    private void ActualizarTemporizadorAullidoNocturno()
    {
        if (!esDeNoche)
        {
            return;
        }

        if (estadoActual == EstadoPerro.Sentado || estadoActual == EstadoPerro.Aullando)
        {
            return;
        }

        temporizadorAullidoNocturno += Time.deltaTime;
        if (temporizadorAullidoNocturno >= howlDelay)
        {
            RecibirHoraAullar();
        }
    }

    private bool AgenteListo()
    {
        return agent != null && agent.enabled && agent.isOnNavMesh;
    }

    private void ResetearTriggers()
    {
        if (animator == null)
        {
            return;
        }
        animator.ResetTrigger("Levantarse");
        animator.ResetTrigger("Oler");
        animator.ResetTrigger("Ladrar");
        animator.ResetTrigger("Saltar");
        animator.ResetTrigger("Aullar");
    }

    private bool HayObstaculoDelante()
    {
        Vector3 origen = transform.position + Vector3.up * 0.4f;
        RaycastHit[] impactos = Physics.RaycastAll(origen, transform.forward, distanciaObstaculo, capaObstaculos, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < impactos.Length; i++)
        {
            Transform hitTransform = impactos[i].transform;
            if (hitTransform == transform || hitTransform.IsChildOf(transform))
            {
                continue;
            }
            if (jugador != null && (hitTransform == jugador || hitTransform.IsChildOf(jugador)))
            {
                continue;
            }
            return true;
        }
        return false;
    }

    private Transform BuscarPersonajeCercano()
    {
        Collider[] personajes = Physics.OverlapSphere(transform.position, characterDetectionRadius, capaPersonajes);
        for (int i = 0; i < personajes.Length; i++)
        {
            if (personajes[i] == null)
            {
                continue;
            }

            Transform t = personajes[i].transform;
            if (t == transform || t.IsChildOf(transform))
            {
                continue;
            }
            return t;
        }
        return null;
    }

    // --- Acciones FSM ---
    private void EntrarCaminando()
    {
        estadoActual = EstadoPerro.Caminando;
        ResetearTriggers();
        tiempoSinAvanzar = 0f;
        tiempoCaminandoActual = 0f;
        forzarGiroPorObstaculo = false;

        if (AgenteListo())
        {
            agent.isStopped = false;
            agent.updateRotation = true;
            agent.speed = moveSpeed;
        }
        if (animator != null)
        {
            animator.SetBool("Sentado", false);
            animator.SetBool("Corriendo", false);
            animator.SetBool("Caminando", true);
            animator.SetFloat("Velocidad", AgenteListo() ? agent.velocity.magnitude : 0f);
        }
        ElegirNuevoDestino();
    }

    private Status ActualizarCaminando()
    {
        float velocidadActual = AgenteListo() ? agent.velocity.magnitude : 0f;
        if (animator != null)
        {
            animator.SetFloat("Velocidad", velocidadActual);
        }

        tiempoCaminandoActual += Time.deltaTime;
        if (velocidadActual < 0.15f)
        {
            tiempoSinAvanzar += Time.deltaTime;
        }
        else
        {
            tiempoSinAvanzar = 0f;
        }

        if ((HayObstaculoDelante() && tiempoSinAvanzar >= 0.35f) ||
            tiempoSinAvanzar >= tiempoAtascoParaGirar ||
            tiempoCaminandoActual >= tiempoMaximoCaminando)
        {
            tiempoSinAvanzar = 0f;
            tiempoCaminandoActual = 0f;
            forzarGiroPorObstaculo = true;
        }

        return Status.Running;
    }

    private void EntrarIdle()
    {
        estadoActual = EstadoPerro.Idle;
        ResetearTriggers();
        if (AgenteListo())
        {
            agent.isStopped = true;
            agent.updateRotation = false;
        }
        temporizador = Random.Range(rangoEsperaIdle.x, rangoEsperaIdle.y);
        if (animator != null)
        {
            animator.SetBool("Sentado", false);
            animator.SetBool("Corriendo", false);
            animator.SetBool("Caminando", false);
            animator.SetFloat("Velocidad", 0f);
        }
    }

    private Status ActualizarIdle()
    {
        temporizador -= Time.deltaTime;
        return Status.Running;
    }

    private void EntrarGirando()
    {
        estadoActual = EstadoPerro.Girando;
        forzarGiroPorObstaculo = false;
        if (AgenteListo())
        {
            agent.isStopped = true;
            agent.updateRotation = false;
        }
        float anguloAleatorio = Random.Range(-135f, 135f);
        rotacionObjetivo = Quaternion.Euler(0f, transform.eulerAngles.y + anguloAleatorio, 0f);
        if (animator != null)
        {
            animator.SetBool("Caminando", false);
            animator.SetFloat("Velocidad", 0f);
        }
    }

    private Status ActualizarGirando()
    {
        transform.rotation = Quaternion.RotateTowards(transform.rotation, rotacionObjetivo, turnSpeed * Time.deltaTime);
        return Status.Running;
    }

    private void EntrarSentado()
    {
        estadoActual = EstadoPerro.Sentado;
        if (tieneEventoPendiente && eventoPendiente == EstadoPerro.Sentado)
        {
            tieneEventoPendiente = false;
        }
        ResetearTriggers();
        if (AgenteListo())
        {
            agent.isStopped = true;
            agent.updateRotation = false;
        }
        if (animator != null)
        {
            animator.SetBool("Corriendo", false);
            animator.SetBool("Caminando", false);
            animator.SetFloat("Velocidad", 0f);
            animator.SetBool("Sentado", true);
        }
    }

    private Status ActualizarSentado()
    {
        if (objetivoInteraccion != null)
        {
            GirarHacia(objetivoInteraccion.position);
        }
        return Status.Running;
    }

    private void EntrarLevantandose()
    {
        estadoActual = EstadoPerro.Levantandose;
        if (tieneEventoPendiente && eventoPendiente == EstadoPerro.Levantandose)
        {
            tieneEventoPendiente = false;
        }
        ResetearTriggers();
        temporizadorCooldownSentarse = cooldownReSentarse;
        temporizador = duracionLevantarse;
        if (AgenteListo())
        {
            agent.isStopped = true;
            agent.updateRotation = false;
        }
        if (animator != null)
        {
            animator.SetBool("Sentado", false);
            animator.SetTrigger("Levantarse");
        }
    }

    private Status ActualizarLevantandose()
    {
        temporizador -= Time.deltaTime;
        return Status.Running;
    }

    private void EntrarOliendo()
    {
        estadoActual = EstadoPerro.Oliendo;
        ResetearTriggers();
        if (AgenteListo())
        {
            agent.isStopped = true;
            agent.updateRotation = false;
        }
        temporizador = sniffDuration;
        temporizadorCooldown = cooldownDeteccion;
        if (animator != null)
        {
            animator.SetBool("Corriendo", false);
            animator.SetBool("Caminando", false);
            animator.SetFloat("Velocidad", 0f);
            animator.SetTrigger("Oler");
        }
    }

    private Status ActualizarOliendo()
    {
        temporizador -= Time.deltaTime;
        return Status.Running;
    }

    private void EntrarLadrando()
    {
        estadoActual = EstadoPerro.Ladrando;
        ResetearTriggers();
        if (AgenteListo())
        {
            agent.isStopped = true;
            agent.updateRotation = false;
        }
        temporizador = barkDuration;
        temporizadorCooldown = cooldownDeteccion;
        if (animator != null)
        {
            animator.SetBool("Corriendo", false);
            animator.SetBool("Caminando", false);
            animator.SetFloat("Velocidad", 0f);
            animator.SetTrigger("Ladrar");
        }
        if (audioSource != null && clipLadrido != null)
        {
            audioSource.PlayOneShot(clipLadrido);
        }
    }

    private Status ActualizarLadrando()
    {
        if (objetivoLadrido != null)
        {
            GirarHacia(objetivoLadrido.position);
        }
        temporizador -= Time.deltaTime;
        if (temporizador <= 0f)
        {
            objetivoLadrido = null;
        }
        return Status.Running;
    }

    private void EntrarCorriendo()
    {
        estadoActual = EstadoPerro.Corriendo;
        if (tieneEventoPendiente && eventoPendiente == EstadoPerro.Corriendo)
        {
            tieneEventoPendiente = false;
        }
        ResetearTriggers();
        if (AgenteListo())
        {
            agent.isStopped = false;
            agent.updateRotation = true;
            agent.speed = runSpeed;
        }
        if (animator != null)
        {
            animator.SetBool("Sentado", false);
            animator.SetBool("Caminando", false);
            animator.SetBool("Corriendo", true);
        }
        if (AgenteListo())
        {
            NavMeshHit hit;
            if (NavMesh.SamplePosition(destinoPelea, out hit, 3.0f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
            }
        }
    }

    private Status ActualizarCorriendo()
    {
        if (animator != null)
        {
            animator.SetFloat("Velocidad", AgenteListo() ? agent.velocity.magnitude : 0f);
        }
        return Status.Running;
    }

    private void EntrarSaltando()
    {
        estadoActual = EstadoPerro.Saltando;
        if (tieneEventoPendiente && eventoPendiente == EstadoPerro.Saltando)
        {
            tieneEventoPendiente = false;
        }
        temporizador = duracionSalto;
        if (animator != null)
        {
            animator.SetTrigger("Saltar");
        }
    }

    private Status ActualizarSaltando()
    {
        temporizador -= Time.deltaTime;
        return Status.Running;
    }

    private void EntrarAullando()
    {
        estadoActual = EstadoPerro.Aullando;
        if (tieneEventoPendiente && eventoPendiente == EstadoPerro.Aullando)
        {
            tieneEventoPendiente = false;
        }
        ResetearTriggers();
        if (AgenteListo())
        {
            agent.isStopped = true;
            agent.updateRotation = false;
        }
        temporizador = duracionAullido;
        if (animator != null)
        {
            animator.SetBool("Corriendo", false);
            animator.SetBool("Caminando", false);
            animator.SetFloat("Velocidad", 0f);
            animator.SetTrigger("Aullar");
        }
        if (audioSource != null && clipAullido != null)
        {
            audioSource.PlayOneShot(clipAullido);
        }
    }

    private Status ActualizarAullando()
    {
        temporizador -= Time.deltaTime;
        return Status.Running;
    }

    // --- Percepciones ---
    private bool HaLlegadoADestino()
    {
        if (forzarGiroPorObstaculo)
        {
            return true;
        }
        if (!AgenteListo() || agent.pathPending)
        {
            return false;
        }
        if (agent.pathStatus == NavMeshPathStatus.PathInvalid)
        {
            return true;
        }
        float umbral = Mathf.Max(distanciaLlegada, agent.stoppingDistance + 0.1f);
        return agent.remainingDistance <= umbral;
    }

    private bool HaLlegadoAPelea()
    {
        if (!AgenteListo() || agent.pathPending)
        {
            return false;
        }
        return agent.remainingDistance <= distanciaLlegadaPelea;
    }

    private bool TemporizadorTerminado()
    {
        return temporizador <= 0f;
    }

    private bool HaTerminadoGiro()
    {
        return Quaternion.Angle(transform.rotation, rotacionObjetivo) <= 1.5f;
    }

    private bool DebeLadrar()
    {
        if (temporizadorCooldown > 0f)
        {
            return false;
        }
        Transform candidato = BuscarPersonajeCercano();
        if (candidato != null && Random.value <= probLadrarPersonaje)
        {
            objetivoLadrido = candidato;
            return true;
        }
        return false;
    }

    private bool DebeOler()
    {
        if (temporizadorCooldown > 0f)
        {
            return false;
        }
        temporizadorChequeoSniff -= Time.deltaTime;
        if (temporizadorChequeoSniff <= 0f)
        {
            temporizadorChequeoSniff = intervaloChequeoSniff;
            if (Random.value <= probSniffAleatorio)
            {
                return true;
            }
        }
        return false;
    }

    private bool JugadorCerca()
    {
        return tieneEventoPendiente && eventoPendiente == EstadoPerro.Sentado;
    }

    private bool JugadorLejos()
    {
        return tieneEventoPendiente && eventoPendiente == EstadoPerro.Levantandose;
    }

    private bool DebeCorrerAPelea()
    {
        return tieneEventoPendiente && eventoPendiente == EstadoPerro.Corriendo;
    }

    private bool DebeSaltar()
    {
        return tieneEventoPendiente && eventoPendiente == EstadoPerro.Saltando;
    }

    private bool DebeAullar()
    {
        return tieneEventoPendiente && eventoPendiente == EstadoPerro.Aullando;
    }

    private bool SaltoACaminar()
    {
        if (temporizador > 0f)
        {
            return false;
        }
        return estadoAnterior != EstadoPerro.Idle;
    }

    private bool SaltoAIdle()
    {
        if (temporizador > 0f)
        {
            return false;
        }
        return estadoAnterior == EstadoPerro.Idle;
    }

    private void GirarHacia(Vector3 posicionDestino)
    {
        Vector3 direccion = posicionDestino - transform.position;
        direccion.y = 0f;
        if (direccion.sqrMagnitude > 0.001f)
        {
            Quaternion mirada = Quaternion.LookRotation(direccion);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                mirada,
                turnSpeed * Time.deltaTime
            );
        }
    }

    private void ElegirNuevoDestino()
    {
        if (!AgenteListo())
        {
            return;
        }

        for (int i = 0; i < 6; i++)
        {
            Vector3 candidato = transform.position + Random.insideUnitSphere * radioBusquedaDestino;
            candidato.y = transform.position.y;

            NavMeshHit hit;
            if (NavMesh.SamplePosition(candidato, out hit, 2.5f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
    }
}