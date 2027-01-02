using BehaviourAPI.Core;
using UnityEngine;
using UnityEngine.AI;

public class Agricultor : MonoBehaviour// se han comentado cosas porque dan error y no se puede jugar con errores
{
    [Header("Lugares")]
    [SerializeField] Transform casa;
    [SerializeField] Huerto huerto;
    [SerializeField] Transform pozo;

    [Header("Cubo")]
    [SerializeField] float nivelRegadera = 0f;
    [SerializeField] float capacidadRegadera = 6f;

    [Header("dia-noche")]
    [SerializeField] CicloDiaNoche cicloDiaNoche;

    [Header("Animales")]
    [SerializeField] float radioAnimal = 3f;
    [SerializeField] float tiempoAcariciar = 3f;

    [Header("Plantar")]
    [SerializeField] float tiempoPlantar = 2f;
    [SerializeField] float tiempoRecolectar = 2f;
    [SerializeField] float tiempoCogerAgua = 3f;
    [SerializeField] float tiempoRegar = 1f;
    [SerializeField] float tiempoEspera = 2f;

    NavMeshAgent agent;
    Animator animator;
    Transform animal;
    bool acariciado;
    bool esNoche;
    float tiempo;
    Vector3 destinoActual;
    bool caminando;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        if (animator != null && animator.runtimeAnimatorController == null) animator = null;
    }

    void Update()
    {
        if (animator != null) animator.SetFloat("Velocidad", agent.velocity.magnitude);

        if (esNoche && EsDeDia()) huerto.NuevoDia();
        esNoche = EsDeNoche();
    }

    //------------------PERCEPCIONES------------------//

    //PERCEPCIONES DE TIEMPO
    public bool EsDeDia() => cicloDiaNoche.EsDeDia();
    public bool EsDeNoche() => !EsDeDia();
    public bool HoraDescanso() => cicloDiaNoche.Hora >= 12f && cicloDiaNoche.Hora < 12.5f;
    public bool FinDescanso() => !HoraDescanso();

    //PERCEPCION ANIMALES
    public bool AnimalCerca()
    {
        Transform encontrado = null;
        foreach (Collider c in Physics.OverlapSphere(transform.position, radioAnimal))
        {
            if (c.CompareTag("Perro") || c.CompareTag("Caballo")) encontrado = c.transform;
        }

        if (encontrado == null) acariciado = false;

        animal = encontrado;
        return animal != null && !acariciado;
    }

    //PERCEPCIONES PLANTAS

    public bool HayHueco() => huerto.ParcelaLibre() >= 0;
    public bool HayCultivosRecoger() => huerto.PrimeroMaduro() != null;
    public bool HayCultivosRegar() => huerto.PrimeroSinRegar() != null;

    //PERCEPCIONES REGADERA

    public bool TengoAgua()
    {
        
        Cultivo cultivo = huerto.PrimeroSinRegar();
        return cultivo != null && nivelRegadera >= cultivo.consumo;
        
        
    }

    //PERCEPCIONES DEL ARBOL
    public Status CheckEsDia() => AStatus(EsDeDia());
    public Status CheckNoDescanso() => AStatus(!HoraDescanso());
    public Status CheckSinAnimales() => AStatus(!AnimalCerca());
    public Status CheckHayRegar() => AStatus(HayCultivosRegar());
    public Status CheckTengoAgua() => AStatus(TengoAgua());

    //------------------ACCIONES------------------//

    //ACCIONES DE TRASLADO
    public Status IrCasa()
    {
        IrA(casa.position);
        return Status.Running;
    }




    //ACCIONES DE CUIDADO DE PLANTAS

    public Status Plantar()
    {
        
        int parcela = huerto.ParcelaLibre();
        if (parcela < 0) return Status.Failure;

        if (!IrA(huerto.PosicionParcela(parcela))) return Status.Running; 
        if (!Animacion("PLANTAR", tiempoPlantar)) return Status.Running; 

        huerto.Plantar(parcela);
        
        return Status.Success;
    }

    public Status Recolectar()
    {
        
        Cultivo cultivo = huerto.PrimeroMaduro();
        if (cultivo == null) return Status.Failure;

        if (!IrA(cultivo.transform.position)) return Status.Running; 
        if (!Animacion("RECOLECTAR", tiempoRecolectar)) return Status.Running; 

        huerto.Recolectar(cultivo);
        
        return Status.Success;
    }

    public Status CogerAgua()
    {
        if (!IrA(pozo.position)) return Status.Running;
        if (!Animacion("COGER_AGUA", tiempoCogerAgua)) return Status.Running;

        nivelRegadera = capacidadRegadera;
        return Status.Success;
    }

    public Status Regar()
    {
        
        Cultivo cultivo = huerto.PrimeroSinRegar();
        if (cultivo == null) return Status.Failure;

        if (!IrA(cultivo.transform.position)) return Status.Running; 
        if (!Animacion("REGAR", tiempoRegar)) return Status.Running; 

        cultivo.Regar();
        nivelRegadera -= cultivo.consumo;
        
        return Status.Success;
    }





    //ACCIONES DE DESCANSO

    public Status Descansar()
    {
        Animacion("DESCANSAR", tiempoEspera);
        return Status.Running;
    }

    //ACCIONES DE ANIMALES
    public Status AcariciarAnimal()
    {
        agent.ResetPath();
        bool esCaballo = animal != null && animal.CompareTag("Caballo");
        string nombre = esCaballo ? "ACARICIAR_CABALLO" : "ACARICIAR_PERRO";

        if (!Animacion(nombre, tiempoAcariciar)) return Status.Running;

        acariciado = true;
        return Status.Success;
    }




    public Status Esperar()
    {
        if (!Animacion("DESCANSAR", tiempoEspera)) return Status.Running;
        return Status.Success;
    }

    public void Parar()
    {
        tiempo = 0f;
        caminando = false;
        if (agent.isOnNavMesh) agent.ResetPath();
        if (animator != null) animator.Play("DESCANSAR");
    }



    //------------------ACCIONES ADICIONALES------------------//

    bool Animacion(string nombre, float segundos)
    {
        if (animator != null) animator.Play(nombre);
        tiempo += Time.deltaTime;
        if (tiempo < segundos) return false;

        tiempo = 0f;
        return true;
    }

    bool IrA(Vector3 destino)
    {
        if (!agent.isOnNavMesh)
        {
            Debug.Log("AGRICULTOR: no está sobre el navmesh");
            return false;
        }

        Vector3 distancia = destino - transform.position;
        distancia.y = 0;

        if (distancia.magnitude <= 1.5f)
        {
            caminando = false;
            agent.ResetPath();
            return true;
        }

        if (!caminando || destino != destinoActual)
        {
            agent.isStopped = false;
            caminando = agent.SetDestination(destino);
            destinoActual = destino;
        }

        Debug.Log($"AGRICULTOR: faltan {distancia.magnitude:F1} m, ruta {agent.pathStatus}, velocidad {agent.velocity.magnitude:F1}");
        return false;
    }

    Status AStatus(bool b) => b ? Status.Success : Status.Failure;


}
