using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;
using BehaviourAPI.Core;
using BehaviourAPI.Core.Actions;
using BehaviourAPI.Core.Perceptions;
using BehaviourAPI.UnityToolkit;
using BehaviourAPI.StateMachines;

[RequireComponent(typeof(NavMeshAgent))]
public class FSMCaballo : BehaviourRunner
{
    public enum EstadoCaballo { Idle, Comiendo, Trotando, Corriendo, Relinchando, Coz, Rear, Dormir, Levantarse, Girando, Andando }

    [Header("Velocidades (m/s)")]
    [SerializeField] private float walkSpeed = 1.2f;
    [Range(0f, 1f)][SerializeField] private float probAndar = 0.5f;
    [SerializeField] private float trotSpeed = 2.5f;
    [SerializeField] private float gallopSpeed = 6f;

    [SerializeField] private float turnSpeed = 90f; // grados por segundo

    [Header("Percepcion")]
    [SerializeField] private float presenceRadius = 7f;
    [SerializeField] private float fearRadius = 3.5f;
    [SerializeField] private float kickRadius = 2.5f;
    [SerializeField] private float kickAngle = 90f;
    [SerializeField] private float anguloFrontal = 120f;
    [SerializeField] private LayerMask capaPersonajes;
    [SerializeField] private Transform jugador;

    [Header("Susto segun la velocidad de acercamiento (m/s)")]
    [SerializeField] private float velocidadLenta = 1.5f;  // o menos: siempre bufa
    [SerializeField] private float velocidadRapida = 5f;   // o mas: siempre se encabrita

    [Header("Zona de pasto")]
    [SerializeField] private Transform zonaPasto;
    [SerializeField] private float radioPasto = 12f;
    [Range(0f, 1f)][SerializeField] private float probComer = 0.5f;

    [Header("Comida")]
    [SerializeField] private Transform[] parcelas;
    [SerializeField] private float distanciaComer = 2f;

    [Header("Tiempos")]
    [SerializeField] private Vector2 rangoIdle = new Vector2(2f, 5f);
    [SerializeField] private Vector2 rangoComer = new Vector2(5f, 10f);
    [SerializeField] private float sleepDelay = 10f;
    [Range(0f, 1f)][SerializeField] private float probDormir = 0.2f; // en cada pausa de noche
    [SerializeField] private float relincharDuration = 2f;
    [SerializeField] private float duracionCoz = 1.2f;
    [SerializeField] private float duracionRear = 2f;
    [SerializeField] private float duracionLevantarse = 2f;
    [SerializeField] private float huidaMinima = 3f;
    [SerializeField] private float cooldownRelincho = 10f;
    [SerializeField] private float cooldownCoz = 4f;
    [SerializeField] private float probRelinchoPorSegundo = 0.03f;

    [Header("Referencias")]
    [SerializeField] private CicloDiaNoche ciclo;
    [SerializeField] private Animator animator;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clipRelincho;
    [SerializeField] private AudioClip clipBufido;

    [Header("Debug")]
    [SerializeField] private EstadoCaballo estado;

    private NavMeshAgent agent;
    private Vector3 centroPasto;
    private Transform amenaza;       // personaje dentro de fearRadius (no detras)
    private Transform detras;        // personaje en el angulo de coz
    private Vector3 origenPeligro;
    private bool ruidoFuerte;
    private bool esDeNoche;
    private bool quiereComer;
    private Vector3 destinoTrote;
    private Quaternion rotacionObjetivo;
    private bool quiereAndar;
    private bool vaAComer;
    private bool yaReaccionado;    // ya ha bufado o dado la coz en este acercamiento
    private bool alguienCerca;
    private bool decidido;         // ya se ha sorteado bufido o rear
    private bool usaRear;
    private bool huirTrasRear;
    private readonly Dictionary<Transform, Vector3> posiciones = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, float> velocidades = new Dictionary<Transform, float>();
    private bool vistaCoz;
    private Vector3 centroLocal;     // centro del cuerpo respecto al pivote
    private Transform parcela;
    private float rumboAnterior;
    private float temporizador;
    private bool quiereDormir;
    private float esperaRelincho;
    private float esperaCoz;
    private float recalculoHuida;

    protected override void Init()
    {
        agent = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (ciclo == null) ciclo = FindFirstObjectByType<CicloDiaNoche>();
        if (jugador == null)
        {
            GameObject obj = GameObject.FindGameObjectWithTag("Player");
            if (obj != null) jugador = obj.transform;
        }
        centroPasto = zonaPasto != null ? zonaPasto.position : transform.position;
        Renderer cuerpo = GetComponentInChildren<Renderer>();
        if (cuerpo != null)
        {
            centroLocal = Quaternion.Inverse(transform.rotation) * (cuerpo.bounds.center - transform.position);
            centroLocal.y = 0f;
        }
        base.Init();
    }

    protected override void OnUpdated()
    {
        if (esperaRelincho > 0f) esperaRelincho -= Time.deltaTime;
        if (esperaCoz > 0f) esperaCoz -= Time.deltaTime;

        ActualizarHora();
        Percibir();

        base.OnUpdated();   // avanza la FSM

        // Giro en marcha para los Blend Trees: -1 izquierda, 1 derecha
        float rumbo = transform.eulerAngles.y;
        float gradosPorSegundo = Mathf.DeltaAngle(rumboAnterior, rumbo) / Mathf.Max(Time.deltaTime, 0.0001f);
        rumboAnterior = rumbo;
        if (animator != null && estado != EstadoCaballo.Girando)
            animator.SetFloat("Giro", Mathf.Clamp(gradosPorSegundo / 90f, -1f, 1f), 0.15f, Time.deltaTime);

        ruidoFuerte = false; // el evento solo dura un frame

        if (animator != null)
            animator.SetFloat("Velocidad", AgenteListo() ? agent.velocity.magnitude : 0f);
    }

    protected override BehaviourGraph CreateGraph()
    {
        FSM Caballo = new FSM();

        State idle = Caballo.CreateState(new FunctionalAction(EntrarIdle, Actualizar));
        State comiendo = Caballo.CreateState(new FunctionalAction(EntrarComer, Actualizar));
        State trotando = Caballo.CreateState(new FunctionalAction(EntrarTrotar, Actualizar));
        State corriendo = Caballo.CreateState(new FunctionalAction(EntrarCorrer, ActualizarCorrer));
        State relinchando = Caballo.CreateState(new FunctionalAction(EntrarRelinchar, Actualizar));
        State coz = Caballo.CreateState(new FunctionalAction(EntrarCoz, Actualizar));
        State rear = Caballo.CreateState(new FunctionalAction(EntrarRear, Actualizar));
        State dormir = Caballo.CreateState(new FunctionalAction(EntrarDormir, Actualizar));
        State levantarse = Caballo.CreateState(new FunctionalAction(EntrarLevantarse, Actualizar));

        State andando = Caballo.CreateState(new FunctionalAction(EntrarAndar, Actualizar));
        State girando = Caballo.CreateState(new FunctionalAction(EntrarGirar, ActualizarGirar));

        // El orden de creacion marca la prioridad
        foreach (State s in new[] { idle, comiendo, trotando, relinchando, girando, andando })
        {
            Caballo.CreateTransition(s, rear, new ConditionPerception(() => ruidoFuerte || (AcercamientoFrontal() && usaRear)));
            Caballo.CreateTransition(s, coz, new ConditionPerception(AmenazaPosterior));
            if (s != relinchando) Caballo.CreateTransition(s, relinchando, new ConditionPerception(() => AcercamientoFrontal() && !usaRear));
        }

        Caballo.CreateTransition(idle, relinchando, new ConditionPerception(DebeRelinchar));
        Caballo.CreateTransition(idle, dormir, new ConditionPerception(() => esDeNoche && quiereDormir && Fin()));
        Caballo.CreateTransition(idle, girando, new ConditionPerception(Fin));

        Caballo.CreateTransition(girando, comiendo, new ConditionPerception(() => HaGirado() && quiereComer));
        Caballo.CreateTransition(girando, andando, new ConditionPerception(() => HaGirado() && !quiereComer && quiereAndar));
        Caballo.CreateTransition(girando, trotando, new ConditionPerception(() => HaGirado() && !quiereComer && !quiereAndar));
        Caballo.CreateTransition(andando, idle, new ConditionPerception(HaLlegado));
        Caballo.CreateTransition(comiendo, idle, new ConditionPerception(Fin));
        Caballo.CreateTransition(trotando, idle, new ConditionPerception(HaLlegado));
        Caballo.CreateTransition(relinchando, idle, new ConditionPerception(Fin));
        Caballo.CreateTransition(coz, corriendo, new ConditionPerception(TerminoCoz));

        Caballo.CreateTransition(corriendo, trotando, new ConditionPerception(AmenazaDesaparece));

        Caballo.CreateTransition(rear, corriendo, new ConditionPerception(() => Fin() && huirTrasRear && PeligroCerca()));
        Caballo.CreateTransition(rear, idle, new ConditionPerception(Fin));

        Caballo.CreateTransition(dormir, levantarse, new ConditionPerception(DebeDespertar));
        Caballo.CreateTransition(levantarse, idle, new ConditionPerception(Fin));

        return Caballo;
    }

    // --- Eventos Push (llamar desde el mundo) ---
    public void RecibirRuidoFuerte(Vector3 posicion)
    {
        ruidoFuerte = true;
        huirTrasRear = true;
        origenPeligro = posicion;
    }

    public void HoraDormir() { esDeNoche = true; }
    public void Amanecer() { esDeNoche = false; }

    // --- Percepciones ---
    private void ActualizarHora()
    {
        if (ciclo == null) return;
        bool noche = ciclo.Hora >= ciclo.FinAtardecer || ciclo.Hora < ciclo.InicioAmanecer;
        if (noche && !esDeNoche) HoraDormir();
        else if (!noche && esDeNoche) Amanecer();
    }

    private void Percibir()
    {
        amenaza = null;
        detras = null;
        alguienCerca = false;

        foreach (Collider c in Physics.OverlapSphere(transform.position, presenceRadius, capaPersonajes))
        {
            // El jugador se evalua aparte, para no contarlo dos veces
            if (jugador == null || !c.transform.IsChildOf(jugador)) Evaluar(c.transform);
        }

        if (jugador != null) Evaluar(jugador);
        if (detras != null) amenaza = null; // nunca las dos reacciones a la vez
        if (!alguienCerca)                           // todos se han alejado
        {
            yaReaccionado = false;
            decidido = false;
        }

        // Se sortea una sola vez: a mas velocidad, mas probable el rear
        if (amenaza != null && !yaReaccionado && !decidido)
        {
            velocidades.TryGetValue(amenaza, out float velocidad);
            usaRear = Random.value < Mathf.InverseLerp(velocidadLenta, velocidadRapida, velocidad);
            decidido = true;
        }
    }

    private void Evaluar(Transform t)
    {
        if (t == transform || t.IsChildOf(transform)) return;

        Vector3 dir = t.position - (transform.position + transform.rotation * centroLocal);
        dir.y = 0f;
        float distancia = dir.magnitude;
        if (distancia > presenceRadius) return;
        if (distancia <= fearRadius + 1f) alguienCerca = true;
        MedirVelocidad(t, -dir.normalized);

        bool estaDetras = Vector3.Angle(-transform.forward, dir) <= kickAngle * 0.5f;

        if (estaDetras && distancia <= kickRadius)
        {
            detras = t;
        }
        else if (distancia <= fearRadius && Vector3.Angle(transform.forward, dir) <= anguloFrontal * 0.5f)
        {
            amenaza = t;
            origenPeligro = t.position;
        }
    }

    // Velocidad (suavizada) a la que la persona viene hacia el caballo
    private void MedirVelocidad(Transform t, Vector3 haciaCaballo)
    {
        if (posiciones.TryGetValue(t, out Vector3 anterior) && Time.deltaTime > 0f)
        {
            float actual = Vector3.Dot(t.position - anterior, haciaCaballo) / Time.deltaTime;
            velocidades.TryGetValue(t, out float previa);
            velocidades[t] = Mathf.Lerp(previa, actual, 10f * Time.deltaTime);
        }
        posiciones[t] = t.position;
    }

    // Lineas en la escena: verde = bufido, rojo = coz
    private void OnDrawGizmosSelected()
    {
        Vector3 centro = transform.position + transform.rotation * centroLocal + Vector3.up;
        foreach (float lado in new[] { -0.5f, 0.5f })
        {
            Gizmos.color = Color.green;
            Gizmos.DrawRay(centro, Quaternion.Euler(0f, anguloFrontal * lado, 0f) * transform.forward * fearRadius);
            Gizmos.color = Color.red;
            Gizmos.DrawRay(centro, Quaternion.Euler(0f, kickAngle * lado, 0f) * -transform.forward * kickRadius);
        }
    }

    private bool TerminoCoz()
    {
        if (animator == null || Fin()) return true;

        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        if (!info.IsName("Coz")) return vistaCoz; // aun no ha entrado, o ya ha salido

        vistaCoz = true;
        return info.normalizedTime >= 0.95f;
    }

    private bool AcercamientoFrontal() => amenaza != null && !yaReaccionado;
    private bool AmenazaPosterior() => detras != null && !yaReaccionado && esperaCoz <= 0f;
    private bool PeligroCerca() => Vector3.Distance(transform.position, origenPeligro) < presenceRadius * 2f;
    private bool Fin() => temporizador <= 0f;

    private bool DebeRelinchar()
    {
        if (esperaRelincho > 0f) return false;
        return Random.value < probRelinchoPorSegundo * Time.deltaTime;
    }

    private bool DebeDespertar() => !esDeNoche || ruidoFuerte || amenaza != null || detras != null;

    private bool HaLlegado()
    {
        if (!AgenteListo()) return true;
        if (agent.pathPending) return false;
        return agent.remainingDistance <= agent.stoppingDistance + 0.3f || Fin();
    }

    private bool AmenazaDesaparece() => Fin() && detras == null;

    // --- Acciones ---
    private Status Actualizar()
    {
        temporizador -= Time.deltaTime;
        return Status.Running;
    }

    private void EntrarIdle()
    {
        Preparar(EstadoCaballo.Idle, 0f);
        temporizador = Random.Range(rangoIdle.x, rangoIdle.y);

        // De noche, a veces se queda quieto sleepDelay segundos y se tumba
        quiereDormir = esDeNoche && !alguienCerca && Random.value < probDormir;
        if (quiereDormir) temporizador = sleepDelay;

        if (quiereComer)                       // acaba de comer (o le han interrumpido)
        {
            quiereComer = false;
            vaAComer = false;
        }
        else if (vaAComer && JuntoAParcela())  // ha llegado: ahora girara y comera
        {
            quiereComer = true;
        }
        else
        {
            vaAComer = parcelas != null && parcelas.Length > 0 && Random.value < probComer;
            if (vaAComer) parcela = parcelas[Random.Range(0, parcelas.Length)];
        }
    }

    // Vale cualquier parcela cercana, no solo la elegida
    private bool JuntoAParcela()
    {
        float mejor = float.MaxValue;
        foreach (Transform t in parcelas)
        {
            if (t == null) continue;
            Vector3 dir = t.position - transform.position;
            dir.y = 0f;
            if (dir.magnitude < mejor)
            {
                mejor = dir.magnitude;
                parcela = t;
            }
        }
        Debug.Log("Caballo: parcela mas cercana a " + mejor.ToString("F1") + " m (maximo " + (distanciaComer + 2f) + ")");
        return mejor <= distanciaComer + 2f;
    }

    private void EntrarComer()
    {
        Preparar(EstadoCaballo.Comiendo, 0f);
        temporizador = Random.Range(rangoComer.x, rangoComer.y);
        SetBool("Comiendo", true);
    }

    private void EntrarTrotar()
    {
        Preparar(EstadoCaballo.Trotando, trotSpeed);
        temporizador = 15f; // tope por si se atasca
        SetBool("Trotando", true);
        IrA(destinoTrote);
    }

    private void EntrarAndar()
    {
        Preparar(EstadoCaballo.Andando, walkSpeed);
        temporizador = 20f; // tope por si se atasca
        SetBool("Andando", true);
        IrA(destinoTrote);
    }

    private void EntrarGirar()
    {
        Preparar(EstadoCaballo.Girando, 0f);
        if (AgenteListo()) agent.updateRotation = false;

        Vector2 punto = Random.insideUnitCircle * radioPasto;
        destinoTrote = centroPasto + new Vector3(punto.x, 0f, punto.y);

        if (vaAComer && parcela != null)
        {
            // Se para a cierta distancia, en el lado por el que viene
            Vector3 lado = transform.position - parcela.position;
            lado.y = 0f;
            destinoTrote = parcela.position + lado.normalized * distanciaComer;
        }

        Vector3 mirarA = quiereComer && parcela != null ? parcela.position : destinoTrote;
        Vector3 dir = mirarA - transform.position;
        dir.y = 0f;
        rotacionObjetivo = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir) : transform.rotation;

        // Angulo negativo: izquierda. Positivo: derecha. Los giros pequenos no se animan
        float angulo = Mathf.DeltaAngle(transform.eulerAngles.y, rotacionObjetivo.eulerAngles.y);
        quiereAndar = vaAComer || Random.value < probAndar;
        if (Mathf.Abs(angulo) > 30f)
        {
            SetBool("Girando", true);
            if (animator != null) animator.SetFloat("GiroSitio", Mathf.Sign(angulo)); // solo -1 o 1
        }
    }

    private Status ActualizarGirar()
    {
        transform.rotation = Quaternion.RotateTowards(transform.rotation, rotacionObjetivo, turnSpeed * Time.deltaTime);
        return Status.Running;
    }

    private bool HaGirado() => Quaternion.Angle(transform.rotation, rotacionObjetivo) <= 2f;

    private void EntrarCorrer()
    {
        Preparar(EstadoCaballo.Corriendo, gallopSpeed);
        temporizador = huidaMinima;
        recalculoHuida = 0f;
        SetBool("Corriendo", true);
    }

    private Status ActualizarCorrer()
    {
        temporizador -= Time.deltaTime;
        recalculoHuida -= Time.deltaTime;
        if (recalculoHuida <= 0f)
        {
            recalculoHuida = 0.5f;
            Huir();
        }
        return Status.Running;
    }

    private void Huir()
    {
        Vector3 lejos = transform.position - origenPeligro;
        lejos.y = 0f;
        if (lejos.sqrMagnitude < 0.01f) lejos = transform.forward;

        // Si esta acorralado, prueba direcciones cada vez mas giradas
        foreach (float angulo in new[] { 0f, 60f, -60f, 120f, -120f })
        {
            Vector3 destino = transform.position + Quaternion.Euler(0f, angulo, 0f) * lejos.normalized * 8f;
            if (IrA(destino)) return;
        }
    }

    private void EntrarRelinchar()
    {
        Preparar(EstadoCaballo.Relinchando, 0f);
        temporizador = relincharDuration;
        if (amenaza != null) yaReaccionado = true;
        esperaRelincho = cooldownRelincho;
        SetTrigger("Relinchar");
        // Bufido si hay alguien delante; relincho si es espontaneo
        Sonar(amenaza != null ? clipBufido : clipRelincho);
    }

    private void EntrarCoz()
    {
        Preparar(EstadoCaballo.Coz, 0f);
        temporizador = Mathf.Max(duracionCoz, 3f); // tope de seguridad
        if (detras != null) origenPeligro = detras.position;
        esperaCoz = cooldownCoz;
        vistaCoz = false;
        yaReaccionado = true;
        if (animator != null) animator.ResetTrigger("Relinchar");
        // Fuerza el estado "Coz" del Animator, sin depender de sus flechas
        if (animator != null) animator.CrossFadeInFixedTime("Coz", 0.1f, 0);
        Sonar(clipRelincho);
    }

    private void EntrarRear()
    {
        Preparar(EstadoCaballo.Rear, 0f);
        temporizador = duracionRear;
        if (AcercamientoFrontal() && usaRear)
        {
            huirTrasRear = false; // por una persona solo se encabrita
            yaReaccionado = true;
        }
        SetTrigger("Rear");
        Sonar(clipRelincho);
    }

    private void EntrarDormir()
    {
        Preparar(EstadoCaballo.Dormir, 0f);
        SetTrigger("Dormir");
    }

    private void EntrarLevantarse()
    {
        Preparar(EstadoCaballo.Levantarse, 0f);
        temporizador = duracionLevantarse;
        SetTrigger("Levantarse");
    }

    // --- Utilidades ---
    private void Sonar(AudioClip clip)
    {
        if (audioSource == null || clip == null) return;
        audioSource.Stop(); // que no se solapen dos sonidos
        audioSource.PlayOneShot(clip);
    }

    private void Preparar(EstadoCaballo nuevo, float velocidad)
    {
        estado = nuevo;
        SetBool("Comiendo", false);
        SetBool("Trotando", false);
        SetBool("Corriendo", false);
        SetBool("Girando", false);
        SetBool("Andando", false);

        if (!AgenteListo()) return;
        agent.updateRotation = true;
        agent.ResetPath();
        agent.isStopped = velocidad <= 0f;
        if (velocidad > 0f) agent.speed = velocidad;
    }

    private bool AgenteListo() => agent != null && agent.enabled && agent.isOnNavMesh;

    private bool IrA(Vector3 destino)
    {
        if (!AgenteListo()) return false;
        if (!NavMesh.SamplePosition(destino, out NavMeshHit hit, 3f, NavMesh.AllAreas)) return false;
        return agent.SetDestination(hit.position);
    }

    private void SetBool(string nombre, bool valor)
    {
        if (animator != null) animator.SetBool(nombre, valor);
    }

    private void SetTrigger(string nombre)
    {
        if (animator != null) animator.SetTrigger(nombre);
    }
}