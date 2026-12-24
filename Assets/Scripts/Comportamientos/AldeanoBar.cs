using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class AldeanoBar : MonoBehaviour, ITrabajo
{
    public List<NavMeshAgent> otrosAgentes;
    public float rangoDeteccion = 10f;
    [SerializeField] private float cd = 10;//tiempo para volver a bailar
    private NavMeshAgent agente;
    private Transform ultimoDestino;
    public Sprite trabajo;
    [SerializeField] private float duracionBaile = 1.5f;
    private float tiempoBaile;

    [SerializeField] private AldeanoGenerico aldeanoGen;


    void Start()
    {
        agente = GetComponent<NavMeshAgent>();
    }
    void FixedUpdate()
    {
        // Está bailando: esperar y, al terminar, volver a pasear
        if (tiempoBaile > 0)
        {
            tiempoBaile -= Time.deltaTime;

            if (tiempoBaile <= 0 && aldeanoGen.accionActual == AldeanoGenerico.AccionActual.Trabajar)
            {
                IrANuevoPuntoRandom();
            }
            return;
        }

        if (cd > 0) cd -= Time.deltaTime;

        if (aldeanoGen.accionActual != AldeanoGenerico.AccionActual.Trabajar) return;

        if (cd <= 0 && CalculateDistances()) return;

        if (HaLlegadoAlDestino())
        {
            IrANuevoPuntoRandom();
        }
    }

    private bool CalculateDistances()
    {
        float rangoCuadrado = rangoDeteccion * rangoDeteccion;

        foreach (NavMeshAgent otro in otrosAgentes)
        {
            if (otro == null || otro.gameObject == gameObject) continue;

            if ((otro.transform.position - transform.position).sqrMagnitude <= rangoCuadrado)
            {
                cd = 10;
                tiempoBaile = duracionBaile;
                agente.ResetPath(); // para que no baile mientras camina
                if (Random.Range(0,2) > 0)
                {
                    aldeanoGen.animator.SetTrigger("Bailar");
                }
                else
                {
                    aldeanoGen.animator.SetTrigger("Bailar2");
                }
                return true; // con uno basta
            }
        }
        return false;
    }

    public void Trabajar()
    {
        Pasear();
    }


    // coasas de andar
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


    bool HaLlegadoAlDestino()
    {
        if (agente.pathPending)
            return false;

        if (agente.remainingDistance <= agente.stoppingDistance + 0.2f)
        {
            return true;
        }
        return false;
    }
    public void Pasear()
    {
        if (aldeanoGen.pausar || aldeanoGen.pausa.gameObject.activeInHierarchy) return;
        aldeanoGen.objetoCabeza.sprite = trabajo;
        aldeanoGen.accionActual = AldeanoGenerico.AccionActual.Trabajar;
        Debug.Log(this.name + ": Me voy a pasear");
        IrANuevoPuntoRandom();
    }
}
