using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(-50)]
public class Bar : MonoBehaviour
{
    [Serializable]
    public class Mesa
    {
        public Transform sitio;
        public Transform asiento;
        public Transform silla;
        public Transform tablero;
        public GameObject comida;
        public GameObject vajilla;
        [HideInInspector] public bool sucia;
    }

    private enum EstadoPedido { Llegando, Sentandose, Esperando, Comiendo, Levantandose }

    private class Pedido
    {
        public AldeanoGenerico cliente;
        public NavMeshAgent agente;
        public Mesa mesa;
        public EstadoPedido estado;
        public float espera;
        public int prioridad;
        public Vector3 entrada;
    }

    [Header("Horario")]
    [SerializeField] private CicloDiaNoche ciclo;
    [SerializeField] private float horaApertura = 9f;
    [SerializeField] private float horaCierre = 2f;

    [Header("Sitios")]
    public Transform barra;
    public Transform puerta;
    [SerializeField] private Mesa[] mesas;
    [SerializeField] private Transform[] sillas;
    [SerializeField] private Transform[] puntosPaseo;

    [Header("Clientes")]
    [SerializeField] private AldeanoGenerico[] clientes;
    [SerializeField] private float paciencia = 90f;
    [SerializeField] private float ganasSiOcupado = 0.3f;
    [SerializeField] private float tiempoComiendo = 8.25f;
    [SerializeField] private float tiempoSentarse = 1.7f;
    [SerializeField] private float tiempoLevantarse = 1.3f;
    [SerializeField] private float velocidadSilla = 1.3f;
    [SerializeField] private float sacarSilla = 0.45f;
    [HideInInspector] public bool hayCamarero = false;

    public event Action NuevoCliente;
    public event Action ClienteSeHaIdo;

    private List<Pedido> pedidos = new List<Pedido>();
    private AldeanoGenerico enDescanso;
    private AldeanoGenerico enBanio;
    private NavMeshAgent[] agentes;
    private float[] atascos;
    private Transform ultimoPaseo;

    void Start()
    {
        agentes = Array.ConvertAll(clientes, c => c.GetComponent<NavMeshAgent>());
        atascos = new float[clientes.Length];
    }

    void Update()
    {
        for (int i = 0; i < clientes.Length; i++) ComprobarAtasco(i);

        foreach (AldeanoGenerico cliente in clientes)
        {
            GuardarTurno(cliente);
            if (cliente.pausar || cliente.accionActual != AldeanoGenerico.AccionActual.Comer) continue;
            if (Buscar(cliente) == null) Reservar(cliente);
        }

        foreach (Pedido pedido in pedidos.ToArray())
        {
            switch (pedido.estado)
            {
                case EstadoPedido.Llegando:
                    if (pedido.cliente.accionActual != AldeanoGenerico.AccionActual.Comer) Soltar(pedido);
                    else if (!pedido.cliente.pausar) Acompaniar(pedido);
                    break;

                case EstadoPedido.Esperando:
                    pedido.espera += Time.deltaTime;
                    if (!hayCamarero) Servir(pedido);
                    else if (pedido.espera > paciencia && !HayDialogo()) Marcharse(pedido);
                    else Retener(pedido);
                    break;

                case EstadoPedido.Comiendo:
                    pedido.espera += Time.deltaTime;
                    Retener(pedido);
                    if (pedido.espera > tiempoComiendo && !HayDialogo()) TerminarDeComer(pedido);
                    break;

                default:
                    Retener(pedido);
                    break;
            }
        }
    }

    public bool BarAbierto()
    {
        if (horaApertura < horaCierre) return ciclo.Hora >= horaApertura && ciclo.Hora < horaCierre;
        return ciclo.Hora >= horaApertura || ciclo.Hora < horaCierre;
    }

    public bool HayClienteEsperando()
    {
        return PrimerCliente() != null;
    }

    public AldeanoGenerico PrimerCliente()
    {
        Pedido pedido = pedidos.Find(p => p.estado == EstadoPedido.Esperando);
        return pedido != null ? pedido.cliente : null;
    }

    public bool SigueEsperando(AldeanoGenerico cliente)
    {
        Pedido pedido = Buscar(cliente);
        return pedido != null && pedido.estado == EstadoPedido.Esperando;
    }

    public Vector3 GetSitio(AldeanoGenerico cliente)
    {
        Pedido pedido = Buscar(cliente);
        return pedido != null ? pedido.mesa.sitio.position : cliente.transform.position;
    }

    public void ComandaTomada(AldeanoGenerico cliente)
    {
        if (SigueEsperando(cliente)) Buscar(cliente).espera = 0f;
    }

    public void PedidoServido(AldeanoGenerico cliente)
    {
        if (SigueEsperando(cliente)) Servir(Buscar(cliente));
    }

    public bool HayMesaSucia()
    {
        return Array.Exists(mesas, m => m.sucia);
    }

    public Mesa GetMesaSucia(Vector3 pos)
    {
        Mesa cercana = null;
        float minDist = Mathf.Infinity;
        foreach (Mesa mesa in mesas)
        {
            float dist = (mesa.tablero.position - pos).sqrMagnitude;
            if (mesa.sucia && dist < minDist)
            {
                minDist = dist;
                cercana = mesa;
            }
        }
        return cercana;
    }

    public void MarcarMesaLimpia(Mesa mesa)
    {
        mesa.sucia = false;
        mesa.vajilla.SetActive(false);
    }

    public bool HaySillaLibre()
    {
        return GetSillaLibre() != null;
    }

    public Transform GetSillaLibre()
    {
        foreach (Transform silla in sillas)
        {
            bool ocupada = Array.Exists(clientes, c => Distancia(c.transform.position, silla.position) < 0.8f);
            if (!ocupada) return silla;
        }
        return null;
    }

    public Vector3 GetPuntoPaseo()
    {
        Transform punto = puntosPaseo[UnityEngine.Random.Range(0, puntosPaseo.Length)];
        int intentos = 0;
        while (punto == ultimoPaseo && intentos < 10)
        {
            punto = puntosPaseo[UnityEngine.Random.Range(0, puntosPaseo.Length)];
            intentos++;
        }
        ultimoPaseo = punto;
        return punto.position;
    }

    public Vector3 PuntoCerca(Vector3 pos)
    {
        Vector3 suelo = new Vector3(pos.x, barra.position.y, pos.z);
        if (NavMesh.SamplePosition(suelo, out NavMeshHit hit, 2.0f, NavMesh.AllAreas)) return hit.position;
        return suelo;
    }

    // solo hay un sitio para descansar y un banio, si van dos a la vez se bloquean
    private void GuardarTurno(AldeanoGenerico cliente)
    {
        if (cliente.accionActual == AldeanoGenerico.AccionActual.Descansar)
        {
            if (Ocupado(enDescanso, cliente))
            {
                cliente.cansancio = ganasSiOcupado;
                cliente.accionActual = AldeanoGenerico.AccionActual.Ninguna;
            }
            else enDescanso = cliente;
        }
        else if (cliente.accionActual == AldeanoGenerico.AccionActual.Banio)
        {
            if (Ocupado(enBanio, cliente))
            {
                cliente.ganasIrBanio = ganasSiOcupado;
                cliente.accionActual = AldeanoGenerico.AccionActual.Ninguna;
            }
            else enBanio = cliente;
        }
    }

    private bool Ocupado(AldeanoGenerico primero, AldeanoGenerico cliente)
    {
        return primero != null && primero != cliente && primero.accionActual == cliente.accionActual;
    }

    private void ComprobarAtasco(int i)
    {
        NavMeshAgent agente = agentes[i];
        bool andando = agente.enabled && !clientes[i].pausar && agente.hasPath && agente.remainingDistance > agente.stoppingDistance;

        if (andando && agente.velocity.sqrMagnitude < 0.04f) atascos[i] += Time.deltaTime;
        else atascos[i] = Mathf.Max(atascos[i] - Time.deltaTime, 0f);

        if (atascos[i] > 1.5f) agente.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
        else if (atascos[i] == 0f) agente.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
    }

    private void Reservar(AldeanoGenerico cliente)
    {
        Mesa mesa = GetMesaLibre(cliente.transform.position);
        if (mesa == null) return;

        NavMeshAgent agente = cliente.GetComponent<NavMeshAgent>();
        Pedido pedido = new Pedido { cliente = cliente, agente = agente, mesa = mesa, prioridad = agente.avoidancePriority };
        pedidos.Add(pedido);
        IrASuMesa(pedido);
    }

    private void Acompaniar(Pedido pedido)
    {
        IrASuMesa(pedido);
        if (!HaLlegado(pedido.agente)) return;

        pedido.estado = EstadoPedido.Sentandose;
        Retener(pedido);
        StartCoroutine(Sentarse(pedido));
    }

    private void Retener(Pedido pedido)
    {
        pedido.cliente.pausar = true;
        if (pedido.agente.hasPath) pedido.agente.ResetPath();

        // si se le habla sentado no se levanta
        pedido.cliente.animator.ResetTrigger("Interactuar");
        pedido.cliente.animator.ResetTrigger("FinInteractuar");
    }

    private IEnumerator Sentarse(Pedido pedido)
    {
        Transform cliente = pedido.cliente.transform;
        Animator animator = pedido.cliente.animator;
        pedido.entrada = cliente.position;
        pedido.agente.updatePosition = false;
        pedido.agente.updateRotation = false;
        pedido.agente.avoidancePriority = 99; // para que los demas no le esquiven
        animator.SetBool("EnMesa", true);
        if (!animator.GetCurrentAnimatorStateInfo(0).IsName("Walk")) animator.CrossFadeInFixedTime("Walk", 0.1f);

        StartCoroutine(MoverSilla(pedido.mesa, -sacarSilla));
        yield return Andar(cliente, GetLadoSilla(pedido.mesa));
        yield return Andar(cliente, pedido.mesa.asiento.position);
        yield return Girar(cliente, pedido.mesa.asiento.rotation);

        animator.SetBool("Sentado", true);
        yield return new WaitForSeconds(tiempoSentarse);

        // se pone el ultimo de la cola
        pedidos.Remove(pedido);
        pedidos.Add(pedido);
        pedido.estado = EstadoPedido.Esperando;
        if (hayCamarero) NuevoCliente?.Invoke();
    }

    private IEnumerator Levantarse(Pedido pedido, float ganasComer)
    {
        Transform cliente = pedido.cliente.transform;
        Animator animator = pedido.cliente.animator;
        pedido.estado = EstadoPedido.Levantandose;
        animator.SetBool("Comiendo", false);
        animator.SetBool("Sentado", false);
        yield return new WaitForSeconds(tiempoLevantarse);

        yield return Andar(cliente, GetLadoSilla(pedido.mesa));
        StartCoroutine(MoverSilla(pedido.mesa, sacarSilla));
        yield return Andar(cliente, pedido.entrada);
        while (HayDialogo()) yield return null;

        pedido.agente.Warp(cliente.position);
        pedido.agente.updatePosition = true;
        pedido.agente.updateRotation = true;
        animator.SetBool("EnMesa", false);
        if (pedido.mesa.vajilla.activeSelf) pedido.mesa.sucia = true;

        pedido.cliente.ganasComer = ganasComer;
        pedido.cliente.accionActual = AldeanoGenerico.AccionActual.Ninguna;
        pedido.cliente.pausar = false;
        Soltar(pedido);
    }

    private Vector3 GetLadoSilla(Mesa mesa)
    {
        Vector3 lado = Vector3.Project(mesa.sitio.position - mesa.asiento.position, mesa.asiento.right);
        return mesa.asiento.position + lado.normalized * 0.55f;
    }

    private IEnumerator Andar(Transform cliente, Vector3 destino)
    {
        destino.y = cliente.position.y;
        while (Distancia(cliente.position, destino) > 0.02f)
        {
            Quaternion objetivo = Quaternion.LookRotation(destino - cliente.position);
            cliente.rotation = Quaternion.RotateTowards(cliente.rotation, objetivo, 400f * Time.deltaTime);
            cliente.position = Vector3.MoveTowards(cliente.position, destino, velocidadSilla * Time.deltaTime);
            yield return null;
        }
    }

    private IEnumerator Girar(Transform cliente, Quaternion objetivo)
    {
        while (Quaternion.Angle(cliente.rotation, objetivo) > 1f)
        {
            cliente.rotation = Quaternion.RotateTowards(cliente.rotation, objetivo, 300f * Time.deltaTime);
            yield return null;
        }
    }

    private IEnumerator MoverSilla(Mesa mesa, float distancia)
    {
        Vector3 inicio = mesa.silla.position;
        Vector3 destino = inicio + mesa.asiento.forward * distancia;
        float tiempo = 0f;
        while (tiempo < 0.6f)
        {
            tiempo += Time.deltaTime;
            mesa.silla.position = Vector3.Lerp(inicio, destino, tiempo / 0.6f);
            yield return null;
        }
    }

    private void IrASuMesa(Pedido pedido)
    {
        if (!pedido.agente.enabled || pedido.agente.pathPending) return;
        if (Distancia(pedido.agente.destination, pedido.mesa.sitio.position) > 1f) pedido.agente.SetDestination(pedido.mesa.sitio.position);
    }

    private void Servir(Pedido pedido)
    {
        pedido.estado = EstadoPedido.Comiendo;
        pedido.espera = 0f;
        pedido.mesa.sucia = false;
        pedido.mesa.vajilla.SetActive(false);
        pedido.mesa.comida.SetActive(true);
        pedido.cliente.animator.SetBool("Comiendo", true);
    }

    private void TerminarDeComer(Pedido pedido)
    {
        pedido.mesa.comida.SetActive(false);
        pedido.mesa.vajilla.SetActive(true);
        StartCoroutine(Levantarse(pedido, 0f));
    }

    private void Marcharse(Pedido pedido)
    {
        StartCoroutine(Levantarse(pedido, 0.3f));
        ClienteSeHaIdo?.Invoke();
    }

    private void Soltar(Pedido pedido)
    {
        pedido.agente.avoidancePriority = pedido.prioridad;
        pedidos.Remove(pedido);
    }

    private Pedido Buscar(AldeanoGenerico cliente)
    {
        return pedidos.Find(p => p.cliente == cliente);
    }

    private Mesa GetMesaLibre(Vector3 pos)
    {
        Mesa mejor = null;
        float minDist = Mathf.Infinity;
        foreach (Mesa mesa in mesas)
        {
            if (pedidos.Exists(p => p.mesa == mesa)) continue;

            float dist = Distancia(mesa.sitio.position, pos);
            if (mesa.sucia) dist += 100f; // mejor una limpia
            if (dist < minDist)
            {
                minDist = dist;
                mejor = mesa;
            }
        }
        return mejor;
    }

    private bool HayDialogo()
    {
        return DialogueManager.Instance != null && DialogueManager.Instance.ct != null;
    }

    private float Distancia(Vector3 a, Vector3 b)
    {
        a.y = b.y;
        return Vector3.Distance(a, b);
    }

    private bool HaLlegado(NavMeshAgent agente)
    {
        if (!agente.enabled || agente.pathPending || agente.remainingDistance > agente.stoppingDistance) return false;
        return !agente.hasPath || agente.velocity.sqrMagnitude == 0f;
    }
}
