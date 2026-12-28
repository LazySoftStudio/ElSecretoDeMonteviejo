using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

// Lo que los niños necesitan saber del mundo: los juegos del parque, los demás niños y por dónde no pueden pasar.
// Hace falta uno en la escena, con los juegos en la lista. Los sitios para comer, descansar e ir al baño son los de Mundo
public class Parque : MonoBehaviour
{
    [SerializeField] private ActividadInfantil[] actividades;
    [Tooltip("Zonas en las que no entran, como el bosque. Se ven en rojo al seleccionar este objeto")]
    [SerializeField] private Bounds[] zonasProhibidas;

    public Mundo Mundo { get; private set; }

    private readonly List<Nino> ninos = new List<Nino>();
    private AldeanoGenerico[] aldeanos;

    void Awake()
    {
        Mundo = FindFirstObjectByType<Mundo>();
        aldeanos = FindObjectsByType<AldeanoGenerico>(FindObjectsSortMode.None);
    }

    void OnDrawGizmosSelected()
    {
        if (zonasProhibidas == null) return;
        Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
        foreach (Bounds zona in zonasProhibidas) Gizmos.DrawCube(zona.center, zona.size);
    }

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

    // Hay un niño solo en un juego de dos y todavía no va nadie con él
    public bool HayQuienEspereCompanero(Vector3 pos, float radio)
    {
        foreach (ActividadInfantil a in actividades)
            if (a.EsperaCompanero() && a.EstaLibre() && (a.GetPunto() - pos).sqrMagnitude <= radio * radio) return true;
        return false;
    }

    // Banco o baño que ya está usando otro niño o un aldeano
    public bool SitioOcupado(Transform sitio, Nino quien)
    {
        foreach (Nino n in ninos)
            if (n != quien && n.sitio == sitio) return true;
        foreach (AldeanoGenerico a in aldeanos)
        {
            if (a == null || (a.accionActual != AldeanoGenerico.AccionActual.Descansar && a.accionActual != AldeanoGenerico.AccionActual.Banio)) continue;
            Vector3 distancia = a.transform.position - sitio.position;
            distancia.y = 0f; // los aldeanos bajan al subsuelo mientras están en el baño
            if (distancia.sqrMagnitude < 1.5f * 1.5f) return true;
        }
        return false;
    }

    // Ningún tramo del camino pasa por una zona prohibida. Si ya estuviera dentro de una, se le deja salir
    public bool CaminoPermitido(Vector3[] esquinas)
    {
        foreach (Bounds zona in zonasProhibidas)
        {
            if (zona.Contains(esquinas[0])) continue;
            for (int i = 1; i < esquinas.Length; i++)
            {
                Vector3 tramo = esquinas[i] - esquinas[i - 1];
                if (zona.IntersectRay(new Ray(esquinas[i - 1], tramo), out float dist) && dist <= tramo.magnitude) return false;
            }
        }
        return true;
    }

    // Punto al azar para correr por las calles del pueblo
    public Vector3 GetPuntoPueblo(Vector3 pos, float radio)
    {
        if (Mundo == null) return GetPuntoParque(pos, radio);
        Vector2 azar = Random.insideUnitCircle * radio;
        return Mundo.GetLugarRandom().position + new Vector3(azar.x, 0f, azar.y);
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
