using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

// Lo que los niños necesitan saber del mundo: los juegos del parque y los demás niños.
// Hace falta uno en la escena, con los juegos en la lista
public class Parque : MonoBehaviour
{
    [SerializeField] private ActividadInfantil[] actividades;
    private readonly List<Nino> ninos = new List<Nino>();

    public void RegistrarNino(Nino nino)
    {
        if (!ninos.Contains(nino)) ninos.Add(nino);
    }

    public void QuitarNino(Nino nino)
    {
        ninos.Remove(nino);
    }

    // Actividad libre de ese tipo que esté más cerca (null si no queda ninguna)
    public ActividadInfantil BuscarActividadLibre(TipoActividad tipo, Vector3 pos)
    {
        ActividadInfantil cercana = null;
        foreach (ActividadInfantil a in actividades)
        {
            if (a.tipo != tipo || !a.EstaLibre()) continue;
            if (cercana == null || (a.GetPunto() - pos).sqrMagnitude < (cercana.GetPunto() - pos).sqrMagnitude) cercana = a;
        }
        return cercana;
    }

    // Niño más cercano que esté jugando, para juntarse con él
    public Nino BuscarAmigo(Nino quien, float radio)
    {
        return MasCercano(quien, radio, n => n.PuedeJuntarse());
    }

    // Niño llorando más cercano dentro del radio al que todavía no esté ayudando nadie
    public Nino ConsultarLlorando(Nino quien, float radio)
    {
        return MasCercano(quien, radio, n => n.NecesitaAyuda());
    }

    // Compara distancias al cuadrado para ahorrarse las raíces
    private Nino MasCercano(Nino quien, float radio, Func<Nino, bool> cumple)
    {
        Nino cercano = null;
        float minDist = radio * radio;
        Vector3 pos = quien.transform.position;
        foreach (Nino n in ninos)
        {
            if (n == quien || !cumple(n)) continue;
            float dist = (n.transform.position - pos).sqrMagnitude;
            if (dist > minDist) continue;
            minDist = dist;
            cercano = n;
        }
        return cercano;
    }

    public bool HayQuienAyude(Nino quien)
    {
        foreach (Nino n in ninos)
        {
            if (n == quien || !n.PuedeAyudar()) continue;
            if ((n.transform.position - quien.transform.position).sqrMagnitude <= n.detectionRadius * n.detectionRadius) return true;
        }
        return false;
    }

    // Punto al azar para correr alrededor del juego del parque más cercano
    public Vector3 GetPuntoParque(Vector3 pos, float radio)
    {
        Vector3 centro = pos;
        float minDist = Mathf.Infinity;
        foreach (ActividadInfantil a in actividades)
        {
            float dist = (a.GetPunto() - pos).sqrMagnitude;
            if (dist >= minDist) continue;
            minDist = dist;
            centro = a.GetPunto();
        }
        for (int i = 0; i < 10; i++)
        {
            Vector2 azar = Random.insideUnitCircle * radio;
            if (NavMesh.SamplePosition(centro + new Vector3(azar.x, 0f, azar.y), out NavMeshHit hit, 2f, NavMesh.AllAreas)) return hit.position;
        }
        return centro;
    }
}
