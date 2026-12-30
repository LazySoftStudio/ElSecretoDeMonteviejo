using System.Collections.Generic;
using BehaviourAPI.Core;
using UnityEngine;
using UnityEngine.AI;

public enum Bando { Alcalde, Opuesto }

public class TrabajoBandos : MonoBehaviour, ITrabajo
{
    [Header("Referencias")]
    [SerializeField] private AldeanoGenerico aldeanoGen;
    [SerializeField] private Animator animator;
    public Sprite trabajo;

    [Header("Bando y carácter")]
    public Bando bando;
    [Tooltip("Si está marcado, al empezar se ponen la agresividad y sociabilidad típicas del bando")]
    [SerializeField] private bool caracterSegunBando = true;
    [Range(0f, 1f)] public float agresividad = 0.5f;
    [Range(0f, 1f)] public float sociabilidad = 0.5f;

    [Header("Detección")]
    [SerializeField] private float rangoDeteccion = 8f;
    [SerializeField] private float distanciaJuntarse = 2.5f;
    [SerializeField] private float radioEncuentro = 0.8f;
    [SerializeField] private float tiempoMaxAcercarse = 8f;
    [SerializeField] private float esperaEntreEncuentros = 20f;
    [SerializeField] private float esperaEntreSaludos = 15f;

    [Header("Actividad social")]
    public float duracionSocial = 6f;
    public float extraPorCompanero = 3f;

    [Header("Discusión")]
    public float duracionDiscusion = 10f;
    public float intervaloEnfado = 1.5f;
    public float enfadoInicial = 40f;
    public float cambioEnfado = 10f;
    [Tooltip("Si se supera, empieza la pelea inmediatamente")]
    public float limiteEnfado = 100f;
    [Tooltip("Si al acabar el tiempo el enfado sigue por encima, hay pelea")]
    public float umbralCalma = 60f;
    public float calmaPorRecienLlegado = 20f;

    [Header("Pelea")]
    public float resistenciaMaxima = 100f;
    public float danoPorSegundo = 12f;
    public float recuperacionPorSegundo = 3f;
    [Range(0f, 1f)] public float umbralHuida = 0.3f;
    [Range(0f, 1f)] public float probHuidaPorSegundo = 0.15f;
    [SerializeField] private float distanciaHuida = 10f;
    [SerializeField] private float multiplicadorHuida = 1.5f;

    [Header("Borrachera")]
    [Range(0f, 1f)][SerializeField] private float probBorracho = 0.3f;
    [SerializeField] private float duracionBorrachera = 30f;
    [SerializeField] private float multiplicadorVelocidadBorracho = 0.6f;
    [SerializeField] private float agresividadExtraBorracho = 0.25f;

    [Header("Triggers del Animator (vacío = no se lanza)")]
    [SerializeField] private string triggerSaludar = "Saludar";
    [SerializeField] private string triggerFumar = "Fumar";
    [SerializeField] private string triggerBailar = "Bailar";
    [SerializeField] private string triggerDiscutir = "Discutir";
    [SerializeField] private string triggerPelear = "Pelear";
    [SerializeField] private string triggerBorracho = "Borracho";
    [Tooltip("Saca al Animator de las animaciones en bucle")]
    [SerializeField] private string triggerFinAccion = "FinAccion";

    public Encuentro Encuentro { get; set; }
    public bool Presente { get; set; }   // ya ha llegado a su sitio en el encuentro
    public Vector3 PuntoEncuentro { get; set; }
    public float Enfado { get; set; }
    public float Resistencia { get; set; }
    public bool Borracho { get; private set; }

    public float AgresividadActual =>
        Mathf.Clamp01(agresividad + (Borracho ? agresividadExtraBorracho : 0f));

    public float RadioEncuentro => radioEncuentro;

    public bool EstaTrabajando =>
        aldeanoGen.accionActual == AldeanoGenerico.AccionActual.Trabajar;

    private static readonly List<TrabajoBandos> todos = new List<TrabajoBandos>();
    private readonly Dictionary<TrabajoBandos, float> esperaEncuentro = new Dictionary<TrabajoBandos, float>();
    private readonly Dictionary<TrabajoBandos, float> esperaSaludo = new Dictionary<TrabajoBandos, float>();

    private NavMeshAgent agente;
    private Transform ultimoDestino; // para que al llegar no escoja el mismo punto
    private Vector3 peligro;
    private bool huyendo;
    private float inicioAccion;
    private float proximaDeteccion;
    private float finBorrachera;
    private float finUltimaPelea;
    private float velocidadAntesDeHuir;

    private void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        Resistencia = resistenciaMaxima;

        if (caracterSegunBando) AplicarCaracterDelBando();
    }

    private void OnEnable() => todos.Add(this);

    private void OnDisable()
    {
        todos.Remove(this);
        Encuentro?.Quitar(this);
    }

    [ContextMenu("Aplicar carácter del bando")]
    private void AplicarCaracterDelBando()
    {
        agresividad = bando == Bando.Alcalde ? 0.8f : 0.35f;
        sociabilidad = bando == Bando.Alcalde ? 0.3f : 0.8f;
    }


    public void Trabajar()
    {
        if (aldeanoGen.pausar || aldeanoGen.pausa.gameObject.activeInHierarchy) return;

        Encuentro?.Quitar(this);
        aldeanoGen.objetoCabeza.sprite = trabajo;
        aldeanoGen.accionActual = AldeanoGenerico.AccionActual.Trabajar;
        Pasear();
    }

    // pasear

    public void Pasear()
    {
        if (aldeanoGen.pausar || aldeanoGen.pausa.gameObject.activeInHierarchy) return;
        aldeanoGen.objetoCabeza.sprite = trabajo;
        aldeanoGen.accionActual = AldeanoGenerico.AccionActual.Trabajar;
        Debug.Log(this.name + ": Me voy a pasear");
        IrANuevoPuntoRandom();
    }

    public Status ActualizarPaseo()
    {
        ActualizarBorrachera();
        if (HaLlegadoAlDestino()) IrANuevoPuntoRandom();
        DetectarAldeanos(); // saluda de lejos o crea / se une a un encuentro
        return Status.Running;
    }

    // acercarse

    public void IniciarAcercarse()
    {
        inicioAccion = Time.time;
        agente.isStopped = false;

        Vector3 punto = PuntoEncuentro;
        if (NavMesh.SamplePosition(punto, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            punto = hit.position;

        agente.SetDestination(punto);
    }

    public Status ActualizarAcercarse()
    {
        if (Encuentro == null) return Status.Failure;

        if (HaLlegadoAlDestino())
        {
            Presente = true;
            return Status.Success;
        }

        if (Time.time - inicioAccion > tiempoMaxAcercarse)
        {
            Encuentro.Quitar(this);
            return Status.Failure;
        }
        return Status.Running;
    }

    // cosas socializar

    public void IniciarSocial()
    {
        Detenerse();
        Lanzar(bando == Bando.Alcalde ? triggerFumar : triggerBailar);
    }

    public Status ActualizarSocial() => ActualizarEncuentro();

    // cosas discutir

    public void IniciarDiscusion()
    {
        Detenerse();
        Lanzar(triggerDiscutir);
    }

    public Status ActualizarDiscusion() => ActualizarEncuentro();

    // cosas pelear

    public void IniciarPelea()
    {
        // Recupera resistencia según el tiempo que lleva sin pelear
        Resistencia = Mathf.Min(resistenciaMaxima,
            Resistencia + (Time.time - finUltimaPelea) * recuperacionPorSegundo);

        Detenerse();
        Lanzar(triggerPelear);
    }

    public Status ActualizarPelea() => ActualizarEncuentro();

    public void TerminarPelea()
    {
        finUltimaPelea = Time.time;
        TerminarAnimacion();
    }

    // final común de Socializar y Discutir
    public void TerminarAnimacion()
    {
        agente.isStopped = false;
        Lanzar(triggerFinAccion);
    }

    private Status ActualizarEncuentro()
    {
        if (Encuentro == null) return Status.Success;

        Mirar(Encuentro.Centro);
        Encuentro.Actualizar();
        return Status.Running;
    }

    // huir

    public void IniciarHuida()
    {
        if (Encuentro != null)
        {
            peligro = Encuentro.Centro;
            Encuentro.Quitar(this);
        }

        huyendo = true;
        inicioAccion = Time.time;
        velocidadAntesDeHuir = agente.speed;
        agente.speed *= multiplicadorHuida;
        agente.isStopped = false;

        Vector3 direccion = (transform.position - peligro).normalized;
        Vector3 punto = transform.position + direccion * distanciaHuida;

        if (NavMesh.SamplePosition(punto, out NavMeshHit hit, distanciaHuida, NavMesh.AllAreas))
            agente.SetDestination(hit.position);
    }

    public Status ActualizarHuida() =>
        HaTerminadoDeHuir() ? Status.Success : Status.Running;

    public void TerminarHuida()
    {
        huyendo = false;
        agente.speed = velocidadAntesDeHuir;
    }

    // percepciones

    public bool HayEncuentro() => Encuentro != null;

    public bool EncuentroTerminado() => Encuentro == null;

    public bool LlegaASocial() => HaLlegadoA(TipoEncuentro.Social);

    public bool LlegaADiscusion() => HaLlegadoA(TipoEncuentro.Discusion);

    public bool LlegaAPelea() => HaLlegadoA(TipoEncuentro.Pelea);

    public bool EmpiezaPelea() => Encuentro != null && Encuentro.Tipo == TipoEncuentro.Pelea;

    public bool QuiereHuir() =>
        Encuentro != null &&
        Resistencia <= resistenciaMaxima * umbralHuida &&
        Random.value < probHuidaPorSegundo * Time.deltaTime;

    public bool HaTerminadoDeHuir() =>
        HaLlegadoAlDestino() || Time.time - inicioAccion > 6f;

    public bool DejaDeTrabajar() => !EstaTrabajando;

    private bool HaLlegadoA(TipoEncuentro tipo) =>
        Presente && Encuentro != null && Encuentro.Tipo == tipo;

    // cosas deteccion de otros aldeanos
    private void DetectarAldeanos()
    {
        if (Encuentro != null || Time.time < proximaDeteccion) return;
        proximaDeteccion = Time.time + 0.25f;

        TrabajoBandos otro = BuscarMasCercano();
        if (otro == null) return;

        // Ya está haciendo algo: me uno saltándome los pasos previos
        if (otro.Encuentro != null)
        {
            otro.Encuentro.Unir(this);
        }
        else if (otro.bando != bando)
        {
            Encuentro.Crear(TipoEncuentro.Discusion, this, otro);
        }
        else if (Vector3.Distance(transform.position, otro.transform.position) <= distanciaJuntarse)
        {
            Encuentro.Crear(TipoEncuentro.Social, this, otro);
        }
        else if (PuedeSaludar(otro))
        {
            Saludar(otro);
            otro.Saludar(this);
        }
    }

    private TrabajoBandos BuscarMasCercano()
    {
        TrabajoBandos mejor = null;
        float mejorDistancia = rangoDeteccion * rangoDeteccion;

        foreach (TrabajoBandos otro in todos)
        {
            if (otro == this || !otro.EstaTrabajando || otro.huyendo) continue;
            if (esperaEncuentro.TryGetValue(otro, out float hasta) && Time.time < hasta) continue;

            float distancia = (otro.transform.position - transform.position).sqrMagnitude;
            if (distancia < mejorDistancia)
            {
                mejorDistancia = distancia;
                mejor = otro;
            }
        }
        return mejor;
    }

    private bool PuedeSaludar(TrabajoBandos otro) =>
        !esperaSaludo.TryGetValue(otro, out float hasta) || Time.time >= hasta;

    private void Saludar(TrabajoBandos otro)
    {
        esperaSaludo[otro] = Time.time + esperaEntreSaludos;
        Lanzar(triggerSaludar); // sigue andando
    }

    public void Ignorar(TrabajoBandos otro)
    {
        esperaEncuentro[otro] = Time.time + esperaEntreEncuentros;
    }

    // cosas de borracho
    public void SalirDeTaberna(bool esDeNoche)
    {
        if (!esDeNoche || Borracho || Random.value > probBorracho) return;

        Borracho = true;
        finBorrachera = Time.time + duracionBorrachera;
        agente.speed *= multiplicadorVelocidadBorracho;
        Lanzar(triggerBorracho);
    }

    private void ActualizarBorrachera()
    {
        if (!Borracho || Time.time < finBorrachera) return;

        Borracho = false;
        agente.speed /= multiplicadorVelocidadBorracho;
    }

    private void Lanzar(string trigger)
    {
        if (animator == null || string.IsNullOrEmpty(trigger)) return;

        // Evita que un trigger antiguo sin consumir se dispare más tarde
        if (trigger != triggerFinAccion && !string.IsNullOrEmpty(triggerFinAccion))
            animator.ResetTrigger(triggerFinAccion);

        animator.SetTrigger(trigger);
    }

    private void Detenerse()
    {
        agente.isStopped = true;
        agente.ResetPath();
    }

    private void Mirar(Vector3 punto)
    {
        Vector3 direccion = punto - transform.position;
        direccion.y = 0f;
        if (direccion.sqrMagnitude < 0.01f) return;

        transform.rotation = Quaternion.Slerp(transform.rotation,
            Quaternion.LookRotation(direccion), 8f * Time.deltaTime);
    }

    private void IrANuevoPuntoRandom()
    {
        Transform nuevoDestino = aldeanoGen.mundo.GetLugarRandom();

        // Evitamos elegir el mismo punto en el que ya está
        int intentos = 0;
        while (nuevoDestino == ultimoDestino && intentos < 10)
        {
            nuevoDestino = aldeanoGen.mundo.GetLugarRandom();
            intentos++;
        }

        ultimoDestino = nuevoDestino;
        agente.SetDestination(nuevoDestino.position);
    }

    private bool HaLlegadoAlDestino()
    {
        if (agente.pathPending) return false;
        return agente.remainingDistance <= agente.stoppingDistance + 0.2f;
    }
}