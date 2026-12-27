using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using BehaviourAPI.Core;
using BehaviourAPI.Core.Actions;
using BehaviourAPI.Core.Perceptions;
using BehaviourAPI.UnityToolkit;
using BehaviourAPI.StateMachines;

[RequireComponent(typeof(NavMeshAgent))]
public class PerroBehaviurRunner : BehaviourRunner
{
    public enum EstadoPerro
    {
        Walk,
        Idle,
        Turn,
        SitDown,
        StandUp,
        Sniff,
        Bark,
        Run,
        Jump,
        Howl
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
    private float tiempoMismaPosicion;
    private Vector3 ultimaPosicionAntiAtasco;
    private bool forzarGiroPorObstaculo;
    private bool esDeNoche;
    private Quaternion rotacionObjetivo;
    private Transform objetivoInteraccion;
    private Transform objetivoLadrido;
    private Transform ultimoLadrado;
    private Vector3 destinoPelea;

    protected override void Init()
    {
        agent = GetComponent<NavMeshAgent>();
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }
        if (animator != null)
        {
            animator.applyRootMotion = false;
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
        estadoAnterior = EstadoPerro.Walk;
        ultimaPosicionAntiAtasco = transform.position;
        base.Init();
    }

    protected override void OnUpdated()
    {
        if (temporizadorCooldown > 0f)
            temporizadorCooldown -= Time.deltaTime;

        if (temporizadorCooldownSentarse > 0f)
            temporizadorCooldownSentarse -= Time.deltaTime;

        ActualizarTemporizadorAullidoNocturno();
        ActualizarProximidadJugador();

        base.OnUpdated(); // esto hace avanzar la FSM
    }

    protected override BehaviourGraph CreateGraph()
    {
        FSM Perro = new FSM();

        State Walk = Perro.CreateState(new FunctionalAction(EntrarWalk, ActualizarWalk));
        State Idle = Perro.CreateState(new FunctionalAction(EntrarIdle, ActualizarIdle));
        State Turn = Perro.CreateState(new FunctionalAction(EntrarTurn, ActualizarTurn));
        State SitDown = Perro.CreateState(new FunctionalAction(EntrarSitDown, ActualizarSitDown));
        State StandUp = Perro.CreateState(new FunctionalAction(EntrarStandUp, ActualizarStandUp));
        State Sniff = Perro.CreateState(new FunctionalAction(EntrarSniff, ActualizarSniff));
        State Bark = Perro.CreateState(new FunctionalAction(EntrarBark, ActualizarBark));
        State Run = Perro.CreateState(new FunctionalAction(EntrarRun, ActualizarRun));
        State Jump = Perro.CreateState(new FunctionalAction(EntrarJump, ActualizarJump));
        State Howl = Perro.CreateState(new FunctionalAction(EntrarHowl, ActualizarHowl));

        // Patrulla base + giro directo ante obstaculo/atasco
        Perro.CreateTransition(Walk, Turn, new ConditionPerception(DebeGirarPorObstaculo));
        Perro.CreateTransition(Walk, Idle, new ConditionPerception(HaLlegadoADestino));
        Perro.CreateTransition(Idle, Turn, new ConditionPerception(TemporizadorTerminado));
        Perro.CreateTransition(Turn, Walk, new ConditionPerception(HaTerminadoGiro));

        // Reacciones locales desde Walk
        Perro.CreateTransition(Walk, Sniff, new ConditionPerception(DebeOler));
        Perro.CreateTransition(Walk, Bark, new ConditionPerception(DebeLadrar));
        Perro.CreateTransition(Sniff, Idle, new ConditionPerception(TemporizadorTerminado));
        Perro.CreateTransition(Bark, Idle, new ConditionPerception(TemporizadorTerminado));

        // Proximidad con el jugador
        ConditionPerception percCerca = new ConditionPerception(JugadorCerca);
        Perro.CreateTransition(Walk, SitDown, percCerca);
        Perro.CreateTransition(Idle, SitDown, percCerca);
        Perro.CreateTransition(Turn, SitDown, percCerca);
        Perro.CreateTransition(Sniff, SitDown, percCerca);
        Perro.CreateTransition(Bark, SitDown, percCerca);

        Perro.CreateTransition(SitDown, StandUp, new ConditionPerception(JugadorLejos));
        Perro.CreateTransition(StandUp, Walk, new ConditionPerception(TemporizadorTerminado));

        // Eventos externos (pelea, salto, aullido)
        ConditionPerception percCorrer = new ConditionPerception(DebeCorrerAPelea);
        Perro.CreateTransition(Walk, Run, percCorrer);
        Perro.CreateTransition(Idle, Run, percCorrer);
        Perro.CreateTransition(Turn, Run, percCorrer);
        Perro.CreateTransition(Sniff, Run, percCorrer);
        Perro.CreateTransition(Bark, Run, percCorrer);
        Perro.CreateTransition(Run, Bark, new ConditionPerception(HaLlegadoAPelea));

        ConditionPerception percSaltar = new ConditionPerception(DebeSaltar);
        Perro.CreateTransition(Walk, Jump, percSaltar);
        Perro.CreateTransition(Idle, Jump, percSaltar);
        Perro.CreateTransition(Turn, Jump, percSaltar);
        Perro.CreateTransition(Sniff, Jump, percSaltar);
        Perro.CreateTransition(Bark, Jump, percSaltar);
        Perro.CreateTransition(Jump, Walk, new ConditionPerception(SaltoAWalk));
        Perro.CreateTransition(Jump, Idle, new ConditionPerception(SaltoAIdle));

        ConditionPerception percAullar = new ConditionPerception(DebeAullar);
        Perro.CreateTransition(Walk, Howl, percAullar);
        Perro.CreateTransition(Idle, Howl, percAullar);
        Perro.CreateTransition(Turn, Howl, percAullar);
        Perro.CreateTransition(Sniff, Howl, percAullar);
        Perro.CreateTransition(Bark, Howl, percAullar);
        Perro.CreateTransition(Howl, Walk, new ConditionPerception(TemporizadorTerminado));

        return Perro;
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
        if (estadoActual == EstadoPerro.SitDown)
        {
            return;
        }

        destinoPelea = posicionPelea;
        objetivoLadrido = null;
        tieneEventoPendiente = true;
        eventoPendiente = EstadoPerro.Run;
    }

    public void RecibirEventoSalto()
    {
        if (estadoActual == EstadoPerro.SitDown || estadoActual == EstadoPerro.StandUp)
        {
            return;
        }

        float tirada = UnityEngine.Random.Range(0f, 100f);
        if (tirada <= jumpProbability)
        {
            estadoAnterior = estadoActual;
            tieneEventoPendiente = true;
            eventoPendiente = EstadoPerro.Jump;
        }
    }

    public void RecibirHoraAullar()
    {
        if (estadoActual == EstadoPerro.SitDown || estadoActual == EstadoPerro.StandUp)
        {
            return;
        }

        temporizadorAullidoNocturno = 0f;
        tieneEventoPendiente = true;
        eventoPendiente = EstadoPerro.Howl;
    }

    public void EmpezarInteraccion(Transform objetivo)
    {
        if (estadoActual == EstadoPerro.SitDown)
        {
            return;
        }

        objetivoInteraccion = objetivo;
        estadoAnterior = (estadoActual == EstadoPerro.StandUp) ? EstadoPerro.Walk : estadoActual;
        tieneEventoPendiente = true;
        eventoPendiente = EstadoPerro.SitDown;
    }

    public void TerminarInteraccion()
    {
        if (estadoActual != EstadoPerro.SitDown)
        {
            return;
        }

        objetivoInteraccion = null;
        temporizadorCooldownSentarse = cooldownReSentarse;
        tieneEventoPendiente = true;
        eventoPendiente = EstadoPerro.StandUp;
    }

    // --- Logica interna ---
    private void ActualizarProximidadJugador()
    {
        if (!sentarseSoloSiEstaCerca)
        {
            return;
        }

        if (jugador == null)
        {
            if (estadoActual == EstadoPerro.SitDown)
            {
                TerminarInteraccion();
            }
            return;
        }

        if (estadoActual == EstadoPerro.Run || estadoActual == EstadoPerro.Howl || estadoActual == EstadoPerro.StandUp)
        {
            return;
        }

        float distancia = Vector3.Distance(transform.position, jugador.position);

        if (estadoActual == EstadoPerro.SitDown)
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

        if (estadoActual == EstadoPerro.SitDown || estadoActual == EstadoPerro.Howl)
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
        animator.ResetTrigger("Sentarse");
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
    private void EntrarWalk()
    {
        estadoActual = EstadoPerro.Walk;
        ResetearTriggers();
        tiempoSinAvanzar = 0f;
        tiempoCaminandoActual = 0f;
        tiempoMismaPosicion = 0f;
        ultimaPosicionAntiAtasco = transform.position;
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

    private Status ActualizarWalk()
    {
        Debug.Log("ActualizarWalk ejecutándose");
        float velocidadActual = AgenteListo() ? agent.velocity.magnitude : 0f;
        if (animator != null)
        {
            animator.SetFloat("Velocidad", velocidadActual);
        }

        tiempoCaminandoActual += Time.deltaTime;

        float desplazado = Vector3.Distance(transform.position, ultimaPosicionAntiAtasco);
        if (desplazado < 0.08f && velocidadActual < 0.35f)
        {
            tiempoMismaPosicion += Time.deltaTime;
        }
        else
        {
            ultimaPosicionAntiAtasco = transform.position;
            tiempoMismaPosicion = 0f;
        }

        if (velocidadActual < 0.25f)
        {
            tiempoSinAvanzar += Time.deltaTime;
        }
        else
        {
            tiempoSinAvanzar = 0f;
        }

        bool rutaRota = false;
        if (AgenteListo() && !agent.pathPending)
        {
            if (agent.pathStatus == NavMeshPathStatus.PathInvalid || agent.pathStatus == NavMeshPathStatus.PathPartial)
            {
                rutaRota = true;
            }
        }

        bool obstaculoCerca = HayObstaculoDelante();
        if (rutaRota ||
            (obstaculoCerca && tiempoMismaPosicion >= 0.2f) ||
            tiempoMismaPosicion >= tiempoAtascoParaGirar ||
            tiempoSinAvanzar >= tiempoAtascoParaGirar ||
            tiempoCaminandoActual >= tiempoMaximoCaminando)
        {
            tiempoSinAvanzar = 0f;
            tiempoMismaPosicion = 0f;
            tiempoCaminandoActual = 0f;
            ultimaPosicionAntiAtasco = transform.position;
            forzarGiroPorObstaculo = true;
            if (AgenteListo())
            {
                agent.ResetPath();
            }
        }

        return Status.Running;
    }

    private void EntrarIdle()
    {
        estadoActual = EstadoPerro.Idle;
        ResetearTriggers();
        if (AgenteListo())
        {
            agent.ResetPath();
            agent.isStopped = true;
            agent.updateRotation = false;
        }
        temporizador = UnityEngine.Random.Range(rangoEsperaIdle.x, rangoEsperaIdle.y);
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

    private void EntrarTurn()
    {
        estadoActual = EstadoPerro.Turn;
        forzarGiroPorObstaculo = false;
        if (AgenteListo())
        {
            agent.ResetPath();
            agent.isStopped = true;
            agent.updateRotation = false;
        }
        float anguloAleatorio = UnityEngine.Random.Range(90f, 180f);
        if (UnityEngine.Random.value < 0.5f)
        {
            anguloAleatorio = -anguloAleatorio;
        }
        rotacionObjetivo = Quaternion.Euler(0f, transform.eulerAngles.y + anguloAleatorio, 0f);
        if (animator != null)
        {
            animator.SetBool("Caminando", false);
            animator.SetFloat("Velocidad", 0f);
        }
    }

    private Status ActualizarTurn()
    {
        transform.rotation = Quaternion.RotateTowards(transform.rotation, rotacionObjetivo, turnSpeed * Time.deltaTime);
        return Status.Running;
    }

    private void EntrarSitDown()
    {
        estadoActual = EstadoPerro.SitDown;
        if (tieneEventoPendiente && eventoPendiente == EstadoPerro.SitDown)
        {
            tieneEventoPendiente = false;
        }
        ResetearTriggers();
        if (AgenteListo())
        {
            agent.ResetPath();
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
        animator.SetBool("Sentado", true);
        animator.SetTrigger("Sentarse");
    }

    private Status ActualizarSitDown()
    {
        if (objetivoInteraccion != null)
        {
            GirarHacia(objetivoInteraccion.position);
        }
        return Status.Running;
    }

    private void EntrarStandUp()
    {
        estadoActual = EstadoPerro.StandUp;
        if (tieneEventoPendiente && eventoPendiente == EstadoPerro.StandUp)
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

    private Status ActualizarStandUp()
    {
        temporizador -= Time.deltaTime;
        return Status.Running;
    }

    private void EntrarSniff()
    {
        estadoActual = EstadoPerro.Sniff;
        ResetearTriggers();
        if (AgenteListo())
        {
            agent.ResetPath();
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

    private Status ActualizarSniff()
    {
        temporizador -= Time.deltaTime;
        return Status.Running;
    }

    private void EntrarBark()
    {
        estadoActual = EstadoPerro.Bark;
        ResetearTriggers();
        if (AgenteListo())
        {
            agent.ResetPath();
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

    private Status ActualizarBark()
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

    private void EntrarRun()
    {
        estadoActual = EstadoPerro.Run;
        if (tieneEventoPendiente && eventoPendiente == EstadoPerro.Run)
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

    private Status ActualizarRun()
    {
        if (animator != null)
        {
            animator.SetFloat("Velocidad", AgenteListo() ? agent.velocity.magnitude : 0f);
        }
        return Status.Running;
    }

    private void EntrarJump()
    {
        estadoActual = EstadoPerro.Jump;
        if (tieneEventoPendiente && eventoPendiente == EstadoPerro.Jump)
        {
            tieneEventoPendiente = false;
        }
        temporizador = duracionSalto;
        if (animator != null)
        {
            animator.SetTrigger("Saltar");
        }
    }

    private Status ActualizarJump()
    {
        temporizador -= Time.deltaTime;
        return Status.Running;
    }

    private void EntrarHowl()
    {
        estadoActual = EstadoPerro.Howl;
        if (tieneEventoPendiente && eventoPendiente == EstadoPerro.Howl)
        {
            tieneEventoPendiente = false;
        }
        ResetearTriggers();
        if (AgenteListo())
        {
            agent.ResetPath();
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

    private Status ActualizarHowl()
    {
        temporizador -= Time.deltaTime;
        return Status.Running;
    }

    // --- Percepciones ---
    private bool DebeGirarPorObstaculo()
    {
        return forzarGiroPorObstaculo;
    }

    private bool HaLlegadoADestino()
    {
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
        Transform candidato = BuscarPersonajeCercano();

        if (candidato == null)
        {
            ultimoLadrado = null; // ya se alejó
            return false;
        }

        if (temporizadorCooldown > 0f || candidato == ultimoLadrado)
            return false;

        if (UnityEngine.Random.value > probLadrarPersonaje)
            return false;

        objetivoLadrido = candidato;
        ultimoLadrado = candidato;
        return true;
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
            if (UnityEngine.Random.value <= probSniffAleatorio)
            {
                return true;
            }
        }
        return false;
    }

    private bool JugadorCerca()
    {
        return tieneEventoPendiente && eventoPendiente == EstadoPerro.SitDown;
    }

    private bool JugadorLejos()
    {
        return tieneEventoPendiente && eventoPendiente == EstadoPerro.StandUp;
    }

    private bool DebeCorrerAPelea()
    {
        return tieneEventoPendiente && eventoPendiente == EstadoPerro.Run;
    }

    private bool DebeSaltar()
    {
        return tieneEventoPendiente && eventoPendiente == EstadoPerro.Jump;
    }

    private bool DebeAullar()
    {
        return tieneEventoPendiente && eventoPendiente == EstadoPerro.Howl;
    }

    private bool SaltoAWalk()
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

        NavMeshPath rutaPrueba = new NavMeshPath();
        for (int i = 0; i < 12; i++)
        {
            Vector3 offset = UnityEngine.Random.insideUnitSphere * radioBusquedaDestino;
            offset.y = 0f;
            Vector3 candidato = transform.position + offset;

            NavMeshHit hit;
            if (NavMesh.SamplePosition(candidato, out hit, 3.0f, NavMesh.AllAreas))
            {
                float dist = Vector3.Distance(transform.position, hit.position);
                if (dist > distanciaLlegada * 2.5f && agent.CalculatePath(hit.position, rutaPrueba))
                {
                    if (rutaPrueba.status == NavMeshPathStatus.PathComplete)
                    {
                        agent.SetDestination(hit.position);
                        return;
                    }
                }
            }
        }
    }
}