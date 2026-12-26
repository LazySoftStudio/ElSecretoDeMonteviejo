using UnityEngine;
using UnityEngine.AI;
using BehaviourAPI.Core;

// Acciones y percepciones del niño. Las decisiones están en FSMNino,
// que es el mismo comportamiento para todos los niños:
//   FSM Nivel 2: Jugando / Ayudando / Conversando
//   FSM Nivel 3: Jugando / ComprobandoEnergia / Recuperandose / Llorando
//   BT  Nivel 4: decidir a qué jugar y jugar
[RequireComponent(typeof(NavMeshAgent))]
public class Nino : MonoBehaviour
{
    public enum Estado { Jugando, ComprobandoEnergia, Recuperandose, Llorando, Ayudando, Conversando }
    public enum Juego { Tobogan, Columpio, Caballito, Balancin, Reunirse, Correr } // los 4 primeros, en el orden de TipoActividad

    [Header("Estado (solo lectura)")]
    public Estado estado = Estado.Jugando;
    public Estado anterior = Estado.Jugando;
    public Juego juego = Juego.Correr;
    public ActividadInfantil actividad;
    public string reserva = ""; // nombre del juego del parque que tiene reservado
    public float tiempoTurno = 0f;
    public bool montado = false; // subido al juego (o subiendo)
    public bool isCrying = false;
    public Nino targetChild;
    public Nino amigo; // con quién se ha reunido
    public string sesion;

    [Header("Perfil de diálogo (ver NinoInteract)")]
    public string perfil;

    [Header("Energía")]
    [Tooltip("Energía al azar al empezar. Desmarcar para usar la del Inspector")]
    [SerializeField] private bool empezarAlAzar = true;
    [Range(0, 100)] public float energy = 80f;
    [Range(0, 100)] public float minEnergy = 60f;
    [Tooltip("Por segundo. Hablar parado recupera")]
    [SerializeField] private float gastoCorrer = 1.2f;
    [SerializeField] private float gastoJugar = 0.3f;
    [SerializeField] private float recuperaHablar = 1.5f;
    [SerializeField] private float energiaPorAyuda = 50f;

    [Header("Juego")]
    [SerializeField] private float velocidadAndar = 2f;
    [SerializeField] private float velocidadCorrer = 4.5f;
    [SerializeField] private float duracionMinTurno = 8f;
    [SerializeField] private float duracionMaxTurno = 16f;
    [SerializeField] private float radioCorrer = 10f;
    [SerializeField] private float radioAmigos = 25f;
    [Tooltip("Probabilidad de caerse por segundo. Sube al correr y con poca energía, y baja al estar parado")]
    [SerializeField] private float probCaida = 0.015f;

    [Header("Montarse en los juegos")]
    [SerializeField] private float velocidadSubir = 1.5f;
    [SerializeField] private float velocidadBajar = 3f;
    [SerializeField] private float esperaArriba = 0.8f;

    [Header("Ayuda")]
    public float detectionRadius = 15f;
    [SerializeField] private float distanciaAyuda = 1.5f;

    [Header("Tiempos de espera")]
    [SerializeField] private float tiempoAyudar = 2.2f;
    [SerializeField] private float tiempoEntreGestos = 3f;

    [Header("Animación (nombres de los estados del Animator)")]
    [Tooltip("Vacío: se busca en el modelo, que es hijo de este objeto")]
    public Animator animator;
    [SerializeField] private string animAndar = "Walk";
    [SerializeField] private string animCorrer = "Run_Female";
    [SerializeField] private string animCaerse = "Sitting_Enter";
    [SerializeField] private string animLevantarse = "Sitting_Exit";
    [SerializeField] private string animMontado = "Sitting_Enter";
    [SerializeField] private string animLlorar = "Sitting_Enter"; // de momento, sentado en el suelo como al caerse
    [SerializeField] private string animAyudar = "Help_One_Arm";
    [SerializeField] private string animHablar = "Head_Nod";
    [SerializeField] private string[] animsJugar = { "Jumping_Jacks", "Cheer_One_arm", "Clapping", "Dance_Arm_Pump" };

    private const float distanciaAmigo = 1.8f;
    private const float esperaMaxAnimacion = 5f; // por si el Animator está parado (fuera de cámara)
    private const float esperaSinAnimacion = 1.5f; // si el modelo no tiene esa animación
    private const float tiempoEntreBusquedas = 0.25f; // no hace falta mirar en cada frame si alguien llora

    private Parque parque;
    private NavMeshAgent agente;
    private FSMNino comportamiento;
    private Transform jugador;
    private Nino ayudante; // el niño que viene a ayudarme
    private Juego deseo; // lo que ha decidido hacer
    private bool jugando;
    private bool haLlegado;
    private int plaza; // la que tiene reservada en la actividad
    private Transform asiento;
    private bool sentado;
    private int tramo; // por qué punto de la bajada del tobogán va
    private Vector3 posModelo, desfase; // al bajarse, el modelo se desliza hasta el suelo en vez de aparecer allí
    private float temporizador, siguienteGesto, siguienteRuta, siguienteBusqueda;

    // Los estados del Animator, ya convertidos a hash para no comparar textos en cada frame
    private int andar, correr, caerse, levantarse, montarse, llorar, ayudar, hablar, animActual;
    private int[] gestosJugar;

    // Eventos pendientes de avisar al grafo
    private bool seHaCaido, turnoTerminado, recuperado, ayudaRecibida, ayudaTerminada, peticionDialogo, dialogoTerminado;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        comportamiento = GetComponent<FSMNino>();
        parque = FindFirstObjectByType<Parque>();
        if (empezarAlAzar) energy = Random.Range(60f, 100f);
        PrepararAnimaciones();
        if (animator != null) posModelo = animator.transform.localPosition;

        if (parque == null)
        {
            Debug.LogError("Falta un objeto con el script Parque en la escena: " + name + " no puede jugar", this);
            comportamiento.enabled = false;
            enabled = false;
        }
    }

    void Start()
    {
        GameObject antonio = GameObject.FindWithTag("Player");
        if (antonio != null) jugador = antonio.transform;
        AvisarAnimacionesQueFaltan();
    }

    void OnEnable()
    {
        parque.RegistrarNino(this);
    }

    void OnDisable()
    {
        LiberarActividad();
        if (parque != null) parque.QuitarNino(this);
    }

    void Update()
    {
        temporizador -= Time.deltaTime;
        siguienteGesto -= Time.deltaTime;

        switch (estado)
        {
            case Estado.Jugando:
                ActualizarJuego();
                break;
            case Estado.Recuperandose:
                if (AnimacionTerminada(levantarse)) recuperado = true;
                break;
            case Estado.Ayudando:
                ActualizarAyuda();
                break;
            case Estado.Conversando:
                if (!isCrying && jugador != null) MirarA(jugador.position);
                if (DialogueManager.Instance == null || DialogueManager.Instance.ct == null) dialogoTerminado = true;
                break;
        }
    }

    // Los avisos se mandan aquí, y de uno en uno, para que nunca lleguen mientras el grafo se está actualizando
    void LateUpdate()
    {
        switch (estado)
        {
            case Estado.Jugando:
                if (!Avisar(ref peticionDialogo, comportamiento.PeticionDialogo) && !Avisar(ref seHaCaido, comportamiento.SeHaCaido))
                    Avisar(ref turnoTerminado, comportamiento.TurnoTerminado);
                break;
            case Estado.Recuperandose:
                Avisar(ref recuperado, comportamiento.SeHaRecuperado);
                break;
            case Estado.Llorando:
                if (!Avisar(ref peticionDialogo, comportamiento.PeticionDialogo)) Avisar(ref ayudaRecibida, comportamiento.HaRecibidoAyuda);
                break;
            case Estado.Ayudando:
                Avisar(ref ayudaTerminada, comportamiento.AyudaCompletada);
                break;
            case Estado.Conversando:
                Avisar(ref dialogoTerminado, comportamiento.DialogoTerminado);
                break;
        }
        SuavizarBajada(); // después de los avisos, que son los que le hacen bajarse
    }

    private bool Avisar(ref bool evento, PushPerception percepcion)
    {
        if (!evento) return false;
        evento = false;
        percepcion.Fire();
        return true;
    }

    #region PERCEPCIONES PULL

    // Las del árbol devuelven Status porque son hojas, igual que en el diagrama
    public Status NoSeHaCaido() { return seHaCaido ? Status.Failure : Status.Success; }
    public Status ToboganLibre() { return Libre(Juego.Tobogan); }
    public Status ColumpioLibre() { return Libre(Juego.Columpio); }
    public Status CaballitoLibre() { return Libre(Juego.Caballito); }
    public Status BalancinLibre() { return Libre(Juego.Balancin); }

    private Status Libre(Juego cual)
    {
        return deseo == cual && parque.BuscarActividadLibre((TipoActividad)cual, transform.position) != null ? Status.Success : Status.Failure;
    }

    public Status AmigoCerca()
    {
        return deseo == Juego.Reunirse && parque.BuscarAmigo(this, radioAmigos) != null ? Status.Success : Status.Failure;
    }

    // Se decide cuando ha terminado de caerse
    public bool TieneEnergiaSuficiente() { return AnimacionTerminada(caerse) && energy >= minEnergy; }
    public bool NoTieneEnergiaSuficiente() { return AnimacionTerminada(caerse) && energy < minEnergy; }

    public bool NinoLlorandoCerca()
    {
        if (estado != Estado.Jugando || seHaCaido || peticionDialogo || Time.time < siguienteBusqueda) return false;
        siguienteBusqueda = Time.time + tiempoEntreBusquedas;
        targetChild = parque.ConsultarLlorando(this, detectionRadius);
        return targetChild != null;
    }

    public bool PuedeConversar()
    {
        return estado == Estado.Llorando || (estado == Estado.Jugando && !seHaCaido);
    }

    public bool PuedeJuntarse()
    {
        return estado == Estado.Jugando && jugando && !seHaCaido && !montado;
    }

    // Llora y todavía no viene nadie
    public bool NecesitaAyuda()
    {
        return isCrying && !ayudaRecibida && (ayudante == null || ayudante.targetChild != this);
    }

    public bool PuedeAyudar()
    {
        return estado == Estado.Jugando || estado == Estado.Ayudando;
    }

    #endregion

    #region EVENTOS QUE LLEGAN DE FUERA

    public void PeticionDialogo(string idSesion)
    {
        sesion = idSesion;
        peticionDialogo = true;
    }

    public void AyudaRecibida()
    {
        ayudaRecibida = true;
    }

    #endregion

    #region ACCIONES: JUGAR

    // Puntúa cada opción y se queda con la mejor: que esté cerca, que le pegue a su energía y no repetir
    public Status DecidirJuego()
    {
        float mejor = float.MinValue;
        for (Juego opcion = Juego.Tobogan; opcion <= Juego.Correr; opcion++)
        {
            float puntos = Puntuar(opcion);
            if (puntos <= mejor) continue;
            mejor = puntos;
            deseo = opcion;
        }
        return Status.Success;
    }

    private float Puntuar(Juego opcion)
    {
        float puntos = Random.Range(0f, 0.4f);
        if (opcion == juego) puntos -= 0.5f; // acaba de hacerlo

        if (opcion == Juego.Correr) return puntos + 0.1f + 0.5f * energy / 100f;

        if (opcion == Juego.Reunirse)
        {
            if (parque.BuscarAmigo(this, radioAmigos) == null) return -1f;
            return puntos + 0.45f + 0.4f * (1f - energy / 100f); // cansado, prefiere compañía
        }

        ActividadInfantil sitio = parque.BuscarActividadLibre((TipoActividad)opcion, transform.position);
        if (sitio == null) return -1f;
        float distancia = Vector3.Distance(transform.position, sitio.GetPunto());
        if (sitio.EsperaCompanero()) puntos += 0.3f; // hay otro niño solo en el balancín
        return puntos + 0.7f * (1f - Mathf.Clamp01(distancia / 30f));
    }

    public void JugarTobogan() { JugarEn(Juego.Tobogan); }
    public void JugarColumpio() { JugarEn(Juego.Columpio); }
    public void JugarCaballito() { JugarEn(Juego.Caballito); }
    public void JugarBalancin() { JugarEn(Juego.Balancin); }

    private void JugarEn(Juego cual)
    {
        EmpezarTurno(cual);
        actividad = parque.BuscarActividadLibre((TipoActividad)cual, transform.position);
        jugando = IrALaActividad();
    }

    // Se acerca a otro niño: si está parado hablan o juegan juntos, y si corre lo persigue
    public void Reunirse()
    {
        EmpezarTurno(Juego.Reunirse);
        amigo = parque.BuscarAmigo(this, radioAmigos);
        jugando = amigo != null;
    }

    public void Correr()
    {
        EmpezarTurno(Juego.Correr);
        jugando = true;
        CorrerAOtroPunto();
    }

    private void EmpezarTurno(Juego cual)
    {
        VolverAJugar();
        juego = cual;
        actividad = null;
        amigo = null;
        turnoTerminado = false;
        tiempoTurno = Random.Range(duracionMinTurno, duracionMaxTurno);
    }

    private void VolverAJugar()
    {
        estado = Estado.Jugando;
        haLlegado = false;
        siguienteRuta = 0f;
    }

    private bool IrALaActividad()
    {
        if (actividad == null) return false;
        plaza = actividad.Reservar();
        if (plaza < 0) return false;
        reserva = actividad.name;
        Desplazarse(actividad.GetPunto(plaza), velocidadAndar);
        return true;
    }

    // Update de las acciones de jugar: el final del turno llega por la percepción push TurnoTerminado
    public Status SeguirJugando()
    {
        return jugando ? Status.Running : Status.Failure;
    }

    public void LiberarActividad()
    {
        if (montado) Desmontar(actividad.GetPunto(plaza));
        if (reserva != "" && actividad != null) actividad.Liberar(plaza);
        reserva = "";
        jugando = false;
    }

    // Se va a ayudar o a hablar: suelta el sitio, pero recuerda a qué estaba jugando
    public void PausarActividad()
    {
        LiberarActividad();
        Parar();
    }

    // Vuelve a lo que hacía si sigue disponible. Si no, SeguirJugando falla y el árbol elige otra cosa
    public void ReanudarActividad()
    {
        VolverAJugar();
        switch (juego)
        {
            case Juego.Correr:
                jugando = true;
                CorrerAOtroPunto();
                break;
            case Juego.Reunirse:
                jugando = amigo != null && amigo.PuedeJuntarse();
                break;
            default:
                jugando = IrALaActividad();
                break;
        }
    }

    private void ActualizarJuego()
    {
        if (!jugando) return;

        float gasto = gastoJugar;
        float riesgo = 1f;
        bool empezado = true; // el turno empieza al llegar

        switch (juego)
        {
            case Juego.Correr:
                if (HaLlegadoAlDestino()) CorrerAOtroPunto();
                gasto = gastoCorrer;
                riesgo = 2f;
                break;

            case Juego.Reunirse:
                if (amigo == null || !amigo.PuedeJuntarse())
                {
                    turnoTerminado = true; // se ha ido
                    return;
                }
                if (JuntoAlAmigo())
                {
                    bool hablan = amigo.juego == Juego.Reunirse;
                    if (hablan) Animar(hablar);
                    else GestoDeJuego();
                    gasto = hablan ? -recuperaHablar : gastoJugar;
                    riesgo = hablan ? 0f : 0.5f;
                }
                else if (amigo.juego == Juego.Correr)
                {
                    gasto = gastoCorrer; // jugando a pillar
                    riesgo = 2f;
                }
                else
                {
                    empezado = false;
                }
                break;

            default:
                if (!haLlegado && HaLlegadoAlDestino())
                {
                    haLlegado = true;
                    Parar();
                    Montar();
                }
                empezado = haLlegado;
                if (montado)
                {
                    riesgo = actividad.riesgoCaida;
                    if (actividad.EsTobogan)
                    {
                        // El turno y las caídas se miran al llegar abajo, no a mitad
                        Gastar(gasto);
                        if (TirarsePorElTobogan()) TerminarBajada(riesgo);
                        return;
                    }
                    if (Subirse()) transform.SetPositionAndRotation(asiento.position, asiento.rotation);
                }
                else if (haLlegado)
                {
                    MirarA(actividad.transform.position);
                    GestoDeJuego();
                    riesgo = actividad.riesgoCaida;
                }
                break;
        }

        if (!empezado) return;

        Gastar(gasto);
        if (tiempoTurno <= 0f) turnoTerminado = true;
        seHaCaido = SeCae(riesgo, Time.deltaTime);
    }

    private void Gastar(float gasto)
    {
        energy = Mathf.Clamp(energy - gasto * Time.deltaTime, 0f, 100f);
        tiempoTurno -= Time.deltaTime;
    }

    private bool SeCae(float riesgo, float segundos)
    {
        if (energy < minEnergy) riesgo *= 1.5f;
        if (Random.value >= probCaida * riesgo * segundos) return false;
        // Si se quedaría llorando sin nadie que pueda ayudarle, no se cae
        return energy >= minEnergy || parque.HayQuienAyude(this);
    }

    // Si el juego tiene asiento, se sube. Mientras está montado, no le mueve el NavMeshAgent
    private void Montar()
    {
        asiento = actividad.Montar(plaza);
        if (asiento == null) return;
        montado = true;
        sentado = false;
        tramo = 0;
        agente.enabled = false;
        Animar(andar);
    }

    // Devuelve true cuando ya está sentado
    private bool Subirse()
    {
        if (sentado) return true;
        MirarA(asiento.position);
        transform.position = Vector3.MoveTowards(transform.position, asiento.position, velocidadSubir * Time.deltaTime);
        if (transform.position != asiento.position) return false;
        sentado = true;
        temporizador = esperaArriba;
        Animar(montarse);
        return true;
    }

    // Devuelve true al llegar abajo
    private bool TirarsePorElTobogan()
    {
        if (!Subirse()) return false;
        if (temporizador > 0f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, asiento.rotation, 8f * Time.deltaTime);
            return false;
        }

        Vector3 destino = actividad.bajada[tramo].position;
        transform.position = Vector3.MoveTowards(transform.position, destino, velocidadBajar * Time.deltaTime);
        if (transform.position == destino) tramo++;
        return tramo == actividad.bajada.Length;
    }

    // Si le queda turno, vuelve a la escalera para tirarse otra vez
    private void TerminarBajada(float riesgo)
    {
        Desmontar(transform.position);
        haLlegado = false;
        if (tiempoTurno <= 0f) turnoTerminado = true;
        else if (SeCae(riesgo, tiempoEntreGestos)) seHaCaido = true;
        else Desplazarse(actividad.GetPunto(plaza), velocidadAndar);
    }

    private void Desmontar(Vector3 suelo)
    {
        montado = false;
        actividad.Bajar();
        desfase = transform.position - suelo;
        Vector3 frente = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        transform.SetPositionAndRotation(suelo, Quaternion.LookRotation(frente));
        agente.enabled = true;
    }

    private void SuavizarBajada()
    {
        if (desfase == Vector3.zero || animator == null || animator.transform == transform) return;
        desfase = Vector3.MoveTowards(desfase, Vector3.zero, velocidadBajar * Time.deltaTime);
        animator.transform.position = transform.TransformPoint(posModelo) + desfase;
    }

    private bool JuntoAlAmigo()
    {
        // Con margen, para no arrancar y parar cada vez que el otro se mueve un poco
        if (EstaCerca(amigo.transform.position, haLlegado ? distanciaAmigo * 1.5f : distanciaAmigo))
        {
            if (!haLlegado) Parar();
            haLlegado = true;
            MirarA(amigo.transform.position);
            return true;
        }

        haLlegado = false;
        siguienteRuta -= Time.deltaTime;
        if (siguienteRuta <= 0f)
        {
            siguienteRuta = 0.4f;
            Desplazarse(amigo.transform.position, amigo.juego == Juego.Correr ? velocidadCorrer : velocidadAndar);
        }
        return false;
    }

    private void GestoDeJuego()
    {
        if (siguienteGesto > 0f) return;
        siguienteGesto = tiempoEntreGestos;
        if (gestosJugar.Length == 0) return;
        animActual = 0; // que se repita aunque toque el mismo
        Animar(gestosJugar[Random.Range(0, gestosJugar.Length)]);
    }

    private void CorrerAOtroPunto()
    {
        Desplazarse(parque.GetPuntoParque(transform.position, radioCorrer), velocidadCorrer);
    }

    #endregion

    #region ACCIONES: CAERSE Y LLORAR

    public void ComprobarEnergia()
    {
        estado = Estado.ComprobandoEnergia;
        seHaCaido = false;
        Parar();
        animActual = 0; // que se repita aunque ya estuviera sentado en un juego
        temporizador = Animar(caerse) ? esperaMaxAnimacion : esperaSinAnimacion;
    }

    public void Recuperarse()
    {
        estado = Estado.Recuperandose;
        isCrying = false;
        ayudante = null;
        recuperado = false;
        temporizador = Animar(levantarse) ? esperaMaxAnimacion : esperaSinAnimacion;
    }

    public void Llorar()
    {
        estado = Estado.Llorando;
        isCrying = true;
        Parar();
        Animar(llorar);
    }

    #endregion

    #region ACCIONES: AYUDAR

    public void Ayudar()
    {
        estado = Estado.Ayudando;
        ayudaTerminada = false;
        haLlegado = false;
        targetChild.ayudante = this;
        Desplazarse(targetChild.transform.position, velocidadCorrer);
    }

    private void ActualizarAyuda()
    {
        if (targetChild == null || !targetChild.isCrying)
        {
            ayudaTerminada = true;
            return;
        }

        if (!haLlegado)
        {
            if (!EstaCerca(targetChild.transform.position, distanciaAyuda) && !HaLlegadoAlDestino()) return;
            haLlegado = true;
            Parar();
            Animar(ayudar);
            temporizador = tiempoAyudar;
            return;
        }

        MirarA(targetChild.transform.position);
        if (temporizador <= 0f)
        {
            targetChild.energy = Mathf.Min(100f, targetChild.energy + energiaPorAyuda);
            targetChild.AyudaRecibida();
            ayudaTerminada = true;
        }
    }

    public void TerminarAyuda()
    {
        targetChild = null;
    }

    #endregion

    #region ACCIONES: CONVERSAR

    public void Conversar()
    {
        anterior = isCrying ? Estado.Llorando : Estado.Jugando;
        estado = Estado.Conversando;
        dialogoTerminado = false;
        Parar();
        if (!isCrying) Animar(hablar); // si llora, sigue sentado
    }

    public void TerminarConversacion()
    {
        sesion = "";
    }

    #endregion

    #region MOVIMIENTO

    private void Desplazarse(Vector3 destino, float velocidad)
    {
        if (!agente.isOnNavMesh) return;
        agente.isStopped = false;
        agente.speed = velocidad;
        agente.SetDestination(destino);
        Animar(velocidad >= velocidadCorrer ? correr : andar);
    }

    private void Parar()
    {
        if (!agente.isOnNavMesh) return;
        agente.ResetPath();
        agente.isStopped = true;
        agente.velocity = Vector3.zero;
    }

    private bool HaLlegadoAlDestino()
    {
        if (!agente.isOnNavMesh || agente.pathPending) return false;
        return agente.remainingDistance <= agente.stoppingDistance + 0.2f;
    }

    private bool EstaCerca(Vector3 punto, float distancia)
    {
        return (punto - transform.position).sqrMagnitude <= distancia * distancia;
    }

    private void MirarA(Vector3 punto)
    {
        Vector3 direccion = punto - transform.position;
        direccion.y = 0f;
        if (direccion.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direccion), 5f * Time.deltaTime);
    }

    #endregion

    #region ANIMACIÓN

    // Con otro modelo solo cambian los nombres del Inspector: el comportamiento no depende de las animaciones
    private void PrepararAnimaciones()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false; // del movimiento se encarga el NavMeshAgent

        andar = Animator.StringToHash(animAndar);
        correr = Animator.StringToHash(animCorrer);
        caerse = Animator.StringToHash(animCaerse);
        levantarse = Animator.StringToHash(animLevantarse);
        montarse = Animator.StringToHash(animMontado);
        llorar = Animator.StringToHash(animLlorar);
        ayudar = Animator.StringToHash(animAyudar);
        hablar = Animator.StringToHash(animHablar);
        gestosJugar = System.Array.ConvertAll(animsJugar, Animator.StringToHash);
    }

    private void AvisarAnimacionesQueFaltan()
    {
        string faltan = "";
        foreach (string anim in new[] { animAndar, animCorrer, animCaerse, animLevantarse, animMontado, animLlorar, animAyudar, animHablar })
            if (!TieneAnimacion(Animator.StringToHash(anim))) faltan += " " + anim;
        foreach (string anim in animsJugar)
            if (!TieneAnimacion(Animator.StringToHash(anim))) faltan += " " + anim;
        if (faltan != "") Debug.LogWarning("Al Animator de " + name + " le faltan estos estados:" + faltan, this);
    }

    private bool TieneAnimacion(int anim)
    {
        return animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, anim);
    }

    // Devuelve false si el modelo no tiene esa animación
    private bool Animar(int anim)
    {
        if (animActual == anim) return true;
        if (!TieneAnimacion(anim)) return false;
        animActual = anim;
        animator.CrossFadeInFixedTime(anim, 0.2f, 0, 0f);
        return true;
    }

    private bool AnimacionTerminada(int anim)
    {
        if (temporizador <= 0f) return true;
        if (temporizador > esperaMaxAnimacion - 0.3f || !TieneAnimacion(anim)) return false; // acaba de empezar
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        return !animator.IsInTransition(0) && info.shortNameHash == anim && info.normalizedTime >= 0.75f;
    }

    #endregion
}
