using System;
using BehaviourAPI.Core;
using UnityEngine;
using UnityEngine.AI;

public class Camarero : MonoBehaviour, IInteractive
{
    [Header("Datos")]
    [Range(0f, 1f)] public float sociabilidad = 0.9f;
    [SerializeField] private Bar bar;
    [SerializeField] private Bocadillo bocadillo;
    [SerializeField] private Animator animator;

    [Header("Percepciones")]
    public float cansancio = 0f;
    public float sed = 0f;
    [SerializeField] private float incrementoCansancio = 0.01f;
    [SerializeField] private float incrementoSed = 0.006f;
    [SerializeField] private float umbralPaseo = 0.5f;
    [SerializeField] private float umbralSed = 0.7f;

    [Header("Tiempos")]
    [SerializeField] private float tiempoComanda = 3f;
    [SerializeField] private float tiempoPreparacion = 4f;
    [SerializeField] private float tiempoServir = 1.2f;
    [SerializeField] private float tiempoBeber = 4.1f;
    [SerializeField] private float tiempoRecoger = 1.6f;
    [SerializeField] private float tiempoPaseo = 1.5f;
    [SerializeField] private float tiempoSentado = 12f;
    [SerializeField] private float tiempoEsperaBarra = 4f;
    [SerializeField] private float tiempoLevantarse = 1.3f;

    [Header("Dialogos")]
    [SerializeField] private ConversationTemplate dialogo;
    [SerializeField] private ConversationTemplate dialogoCarta;
    [SerializeField] private ConversationTemplate dialogoFoto;

    [Header("Objetos en la mano")]
    [SerializeField] private GameObject bandeja;
    [SerializeField] private GameObject platosSucios;
    [SerializeField] private GameObject vaso;

    [Header("Iconos")]
    [SerializeField] private Sprite iconoComanda;
    [SerializeField] private Sprite iconoPedido;
    [SerializeField] private Sprite iconoBeber;
    [SerializeField] private Sprite iconoRecoger;
    [SerializeField] private Sprite iconoSentarse;

    [Header("Frases")]
    [SerializeField] private string[] frasesAbrir;
    [SerializeField] private string[] frasesCerrar;
    [SerializeField] private string[] frasesNuevoCliente;
    [SerializeField] private string[] frasesComanda;
    [SerializeField] private string[] frasesCharla;
    [SerializeField] private string[] frasesPreparar;
    [SerializeField] private string[] frasesServir;
    [SerializeField] private string[] frasesClienteIdo;
    [SerializeField] private string[] frasesBeber;
    [SerializeField] private string[] frasesRecoger;
    [SerializeField] private string[] frasesSentarse;
    [SerializeField] private string[] frasesEsperar;

    public event Action AntonioInteractua;

    private NavMeshAgent agente;
    private Transform antonio;
    private Renderer[] partes;
    private Collider[] colisiones;

    private AldeanoGenerico clienteActual;
    private Bar.Mesa mesaActual;

    private Vector3 puntoMirar;
    private string animacionActual = "";
    private float espera;
    private float tiempoCharla;
    private float levantandose;
    private float atascado;
    private bool haLlegado;
    private bool enSitio;
    private bool parado;
    private bool enCasa;
    private bool primeraVez = true;
    private bool dialogoAbierto;
    private float esperaDialogo;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        partes = GetComponentsInChildren<SkinnedMeshRenderer>();
        colisiones = GetComponentsInChildren<Collider>();
        antonio = GameObject.FindWithTag("Player").transform;
        SoltarTodo();
    }

    void OnEnable()
    {
        bar.NuevoCliente += OnNuevoCliente;
        bar.ClienteSeHaIdo += OnClienteSeHaIdo;
    }

    void OnDisable()
    {
        bar.NuevoCliente -= OnNuevoCliente;
        bar.ClienteSeHaIdo -= OnClienteSeHaIdo;
    }

    void Update()
    {
        if (enCasa) return;

        if (levantandose > 0) levantandose -= Time.deltaTime;
        agente.isStopped = parado || levantandose > 0;
        animator.SetFloat("Velocidad", agente.velocity.magnitude, 0.1f, Time.deltaTime);

        if (parado) return;
        sed = Mathf.Min(sed + incrementoSed * Time.deltaTime, 1f);
        if (agente.velocity.sqrMagnitude > 0.1f)
        {
            cansancio = Mathf.Min(cansancio + incrementoCansancio * Time.deltaTime, 1f);
        }
    }

    // percepciones
    public bool TengoSed()
    {
        return sed > umbralSed;
    }

    public bool TengoEnergia()
    {
        return cansancio < umbralPaseo;
    }

    // en casa
    public void IrseACasa()
    {
        if (primeraVez)
        {
            Esconderse();
            return;
        }
        SoltarTodo();
        bar.hayCamarero = false;
        foreach (Collider colision in colisiones) colision.enabled = false;
        bocadillo.Decir(frasesCerrar);
        Empezar(bar.puerta.position, 0.3f, bar.puerta.position, 0f, "", null);
    }

    public Status EstarEnCasa()
    {
        if (!enCasa && HaTerminado()) Esconderse();
        return Status.Running;
    }

    public void IrAlBar()
    {
        enCasa = false;
        Mostrarse(true);
        if (!primeraVez) transform.position = bar.puerta.position;
        agente.enabled = true;
        bar.hayCamarero = true;
        if (!primeraVez) bocadillo.Decir(frasesAbrir);
        primeraVez = false;
    }

    private void Esconderse()
    {
        enCasa = true;
        bar.hayCamarero = false;
        agente.enabled = false;
        Mostrarse(false);
    }

    private void Mostrarse(bool mostrar)
    {
        foreach (Renderer parte in partes) parte.enabled = mostrar;
        foreach (Collider colision in colisiones) colision.enabled = mostrar;
        bocadillo.Mostrar(mostrar);
    }

    // atender cliente
    public void AcercarseACliente()
    {
        clienteActual = bar.PrimerCliente();
        Empezar(bar.GetSitio(clienteActual), 0.2f, clienteActual.transform.position, 0f, "", iconoComanda);
    }

    public void TomarComanda()
    {
        float tiempo = tiempoComanda * (1f + sociabilidad);
        EmpezarAqui(clienteActual.transform.position, tiempo, "Apuntar", iconoComanda);
        tiempoCharla = UnityEngine.Random.value < sociabilidad ? tiempo * 0.4f : 0f;
        bocadillo.Decir(frasesComanda);
        bar.ComandaTomada(clienteActual);
    }

    public Status SeguirConCliente()
    {
        if (!bar.SigueEsperando(clienteActual))
        {
            SoltarTodo();
            return Status.Failure;
        }
        bool terminado = HaTerminado();
        if (tiempoCharla > 0 && espera < tiempoCharla)
        {
            tiempoCharla = 0f;
            bocadillo.Decir(frasesCharla);
        }
        return terminado ? Status.Success : Status.Running;
    }

    public void PrepararPedido()
    {
        bocadillo.Decir(frasesPreparar);
        Empezar(bar.barra.position, 0.1f, bar.barra.position + bar.barra.forward, tiempoPreparacion, "Preparar", iconoPedido);
    }

    public void ServirPedido()
    {
        Empezar(bar.GetSitio(clienteActual), 0.2f, clienteActual.transform.position, tiempoServir, "Inclinarse", iconoPedido);
        Coger(bandeja);
    }

    public Status SeguirSirviendo()
    {
        Status estado = SeguirConCliente();
        if (estado == Status.Success)
        {
            SoltarTodo();
            bocadillo.Decir(frasesServir);
            bar.PedidoServido(clienteActual);
        }
        return estado;
    }

    // beber agua
    public void BeberAgua()
    {
        bocadillo.Decir(frasesBeber);
        Empezar(bar.barra.position, 0.1f, bar.barra.position + bar.barra.forward, tiempoBeber, "Beber", iconoBeber);
    }

    public Status SeguirBebiendo()
    {
        bool terminado = HaTerminado();
        vaso.SetActive(enSitio && !terminado);
        if (!terminado) return Status.Running;
        sed = 0f;
        return Status.Success;
    }

    // recoger mesas
    public void RecogerMesa()
    {
        mesaActual = bar.GetMesaSucia(transform.position);
        Vector3 pos = mesaActual.tablero.position;
        bocadillo.Decir(frasesRecoger);
        Empezar(bar.PuntoCerca(pos), 0.2f, pos, tiempoRecoger, "Inclinarse", iconoRecoger);
    }

    public Status SeguirRecogiendo()
    {
        if (!HaTerminado()) return Status.Running;
        bar.MarcarMesaLimpia(mesaActual);
        Coger(platosSucios);
        return Status.Success;
    }

    public void LlevarVajilla()
    {
        Empezar(bar.barra.position, 0.1f, bar.barra.position + bar.barra.forward, tiempoServir, "Inclinarse", iconoRecoger);
    }

    public Status SeguirLlevando()
    {
        if (!HaTerminado()) return Status.Running;
        SoltarTodo();
        return Status.Success;
    }

    // cuando no hay nada que hacer
    public void PasearPorElBar()
    {
        Vector3 punto = bar.GetPuntoPaseo();
        Empezar(punto, 0.3f, punto + transform.forward, tiempoPaseo, "", null);
    }

    public void Sentarse()
    {
        Transform silla = bar.GetSillaLibre();
        bocadillo.Decir(frasesSentarse);
        Empezar(silla.position + silla.forward * 0.3f, 0.05f, silla.position + silla.forward * 3f, tiempoSentado, "Sentado", iconoSentarse);
    }

    public Status SeguirSentado()
    {
        if (enSitio) cansancio = Mathf.Max(cansancio - Time.deltaTime / tiempoSentado, 0f);
        return SeguirOcioso();
    }

    public void EsperarEnLaBarra()
    {
        if (UnityEngine.Random.value < 0.3f) bocadillo.Decir(frasesEsperar);
        Empezar(bar.barra.position, 0.1f, bar.barra.position + bar.barra.forward, tiempoEsperaBarra, "", null);
    }

    public Status SeguirEsperando()
    {
        if (enSitio) cansancio = Mathf.Max(cansancio - incrementoCansancio * Time.deltaTime, 0f);
        return SeguirOcioso();
    }

    public Status SeguirOcioso()
    {
        if (bar.HayClienteEsperando()) return Status.Success;
        return HaTerminado() ? Status.Success : Status.Running;
    }

    // hablar con Antonio
    public void Conversar()
    {
        dialogoAbierto = false;
        esperaDialogo = 1f;
        bocadillo.Callar();
        bocadillo.PonerIcono(null);
        if (!Sentado() && !LlevaAlgo()) animator.SetBool("Hablar", true);
    }

    public Status SeguirConversando()
    {
        if (!Sentado()) Mirar(antonio.position);
        return Status.Running;
    }

    public void TerminarConversacion()
    {
        animator.SetBool("Hablar", false);
    }

    public bool FinDialogo()
    {
        if (DialogueManager.Instance == null) return true;
        if (DialogueManager.Instance.ct != null)
        {
            dialogoAbierto = true;
            return false;
        }
        esperaDialogo -= Time.deltaTime;
        return dialogoAbierto || esperaDialogo <= 0;
    }

    public ConversationTemplate GetDialogue()
    {
        if (Inventory.Singleton == null || SavePartida.Singleton == null) return dialogo;
        if (SavePartida.Singleton.AnimacionBosqueVista() && !Inventory.Singleton.HasItem("CartaCerrada")) return dialogoCarta;
        if (Inventory.Singleton.HasItem("Paquete El Botijo") && !Inventory.Singleton.HasItem("Foto de Juan Fran")) return dialogoFoto;
        return dialogo;
    }

    public void Interact()
    {
        AntonioInteractua?.Invoke();
    }

    public void OnHover()
    {

    }

    public void OnExit()
    {

    }

    // cosas comunes de las tareas
    public void Parar()
    {
        if (animacionActual == "") return;
        animator.SetBool(animacionActual, false);
        vaso.SetActive(false);
        if (Sentado()) levantandose = tiempoLevantarse;
        animacionActual = "";
    }

    public void Pausar()
    {
        parado = true;
        vaso.SetActive(false);
        if (enSitio && animacionActual != "" && !Sentado()) animator.SetBool(animacionActual, false);
    }

    public void Reanudar()
    {
        parado = false;
        if (enSitio && animacionActual != "") animator.SetBool(animacionActual, true);
    }

    private void Empezar(Vector3 destino, float distancia, Vector3 mirar, float duracion, string animacion, Sprite icono)
    {
        haLlegado = false;
        enSitio = false;
        puntoMirar = mirar;
        espera = duracion;
        animacionActual = animacion;
        atascado = 0f;
        bocadillo.PonerIcono(icono);
        agente.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        agente.stoppingDistance = distancia;
        agente.SetDestination(destino);
    }

    private void EmpezarAqui(Vector3 mirar, float duracion, string animacion, Sprite icono)
    {
        Empezar(transform.position, 0.5f, mirar, duracion, animacion, icono);
        haLlegado = true;
        agente.ResetPath();
    }

    private bool HaTerminado()
    {
        if (levantandose > 0) return false;
        if (!haLlegado)
        {
            if (!HaLlegadoAlDestino())
            {
                ComprobarAtasco();
                return false;
            }
            haLlegado = true;
            agente.ResetPath();
        }
        if (!enSitio)
        {
            if (!Mirar(puntoMirar)) return false;
            enSitio = true;
            if (animacionActual != "") animator.SetBool(animacionActual, true);
        }
        espera -= Time.deltaTime;
        return espera <= 0;
    }

    private bool HaLlegadoAlDestino()
    {
        if (agente.pathPending) return false;
        return agente.remainingDistance <= agente.stoppingDistance + 0.05f;
    }

    private void ComprobarAtasco()
    {
        if (agente.pathPending || agente.velocity.sqrMagnitude > 0.05f)
        {
            atascado = 0f;
            return;
        }
        atascado += Time.deltaTime;
        if (atascado > 2f) agente.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
    }

    private bool Mirar(Vector3 punto)
    {
        Vector3 direccion = punto - transform.position;
        direccion.y = 0f;
        if (direccion.sqrMagnitude < 0.01f) return true;
        Quaternion objetivo = Quaternion.LookRotation(direccion);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, objetivo, 240f * Time.deltaTime);
        return Quaternion.Angle(transform.rotation, objetivo) < 3f;
    }

    private bool Sentado()
    {
        return enSitio && animacionActual == "Sentado";
    }

    private bool LlevaAlgo()
    {
        return bandeja.activeSelf || platosSucios.activeSelf;
    }

    private void Coger(GameObject objeto)
    {
        objeto.SetActive(true);
        animator.SetBool("Bandeja", true);
    }

    private void SoltarTodo()
    {
        bandeja.SetActive(false);
        platosSucios.SetActive(false);
        vaso.SetActive(false);
        animator.SetBool("Bandeja", false);
    }

    private void OnNuevoCliente()
    {
        if (!parado) bocadillo.Decir(frasesNuevoCliente);
    }

    private void OnClienteSeHaIdo()
    {
        if (!parado) bocadillo.Decir(frasesClienteIdo);
    }
}
