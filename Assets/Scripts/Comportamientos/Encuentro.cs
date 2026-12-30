using System.Collections.Generic;
using UnityEngine;

public enum TipoEncuentro { Social, Discusion, Pelea }

public class Encuentro
{
    public TipoEncuentro Tipo { get; private set; }
    public Vector3 Centro { get; private set; }

    private readonly List<TrabajoBandos> participantes = new List<TrabajoBandos>();
    private float tiempoRestante;
    private float relojEnfado;
    private float relajacion; // sube cuando alguien se une a una discusión
    private int ultimoFrame = -1;

    public static void Crear(TipoEncuentro tipo, TrabajoBandos a, TrabajoBandos b)
    {
        var e = new Encuentro
        {
            Tipo = tipo,
            Centro = (a.transform.position + b.transform.position) * 0.5f
        };
        e.tiempoRestante = tipo == TipoEncuentro.Social ? a.duracionSocial : a.duracionDiscusion;

        Vector3 direccion = (b.transform.position - a.transform.position).normalized;

        e.Anadir(a);
        e.Anadir(b);

        // Frente a frente
        a.PuntoEncuentro = e.Centro - direccion * a.RadioEncuentro;
        b.PuntoEncuentro = e.Centro + direccion * b.RadioEncuentro;
    }

    public void Unir(TrabajoBandos nuevo)
    {
        if (participantes.Contains(nuevo)) return;

        Anadir(nuevo);

        if (Tipo == TipoEncuentro.Discusion)
        {
            relajacion += 0.15f;
            foreach (TrabajoBandos p in participantes)
                p.Enfado = Mathf.Max(0f, p.Enfado - nuevo.calmaPorRecienLlegado);
        }
        else if (Tipo == TipoEncuentro.Social && TodosDelMismoBando())
        {
            tiempoRestante += nuevo.extraPorCompanero;
        }
        // En una pelea basta con estar: hace más daño al bando contrario

        float angulo = participantes.Count * 137.5f; // reparte a la gente en círculo
        Vector3 hueco = Quaternion.Euler(0f, angulo, 0f) * Vector3.forward;
        nuevo.PuntoEncuentro = Centro + hueco * nuevo.RadioEncuentro * 1.5f;
    }

    public void Actualizar()
    {
        if (ultimoFrame == Time.frameCount) return;
        ultimoFrame = Time.frameCount;
        float dt = Time.deltaTime;

        for (int i = participantes.Count - 1; i >= 0; i--)
            if (!participantes[i].EstaTrabajando) Quitar(participantes[i]);

        if (participantes.Count < 2 || (Tipo != TipoEncuentro.Social && TodosDelMismoBando()))
        {
            Terminar();
            return;
        }

        switch (Tipo)
        {
            case TipoEncuentro.Social: ActualizarSocial(dt); break;
            case TipoEncuentro.Discusion: ActualizarDiscusion(dt); break;
            case TipoEncuentro.Pelea: ActualizarPelea(dt); break;
        }
    }

    private void ActualizarSocial(float dt)
    {
        if (Presentes() < 2) return;

        tiempoRestante -= dt;
        if (tiempoRestante <= 0f) Terminar();
    }

    private void ActualizarDiscusion(float dt)
    {
        if (Presentes() < 2) return;

        tiempoRestante -= dt;
        relojEnfado += dt;

        if (relojEnfado >= participantes[0].intervaloEnfado)
        {
            relojEnfado = 0f;

            foreach (TrabajoBandos p in participantes)
            {
                if (!p.Presente) continue;

                float probSubir = Mathf.Clamp01(0.5f + (p.AgresividadActual - p.sociabilidad) * 0.5f - relajacion);
                float cambio = Random.value < probSubir ? p.cambioEnfado : -p.cambioEnfado;
                p.Enfado = Mathf.Max(0f, p.Enfado + cambio);

                if (p.Enfado >= p.limiteEnfado)
                {
                    EmpezarPelea();
                    return;
                }
            }
        }

        if (tiempoRestante > 0f) return;

        foreach (TrabajoBandos p in participantes)
        {
            if (p.Enfado > p.umbralCalma)
            {
                EmpezarPelea();
                return;
            }
        }
        Terminar(); // se han calmado
    }

    private void EmpezarPelea() => Tipo = TipoEncuentro.Pelea;

    private void ActualizarPelea(float dt)
    {
        foreach (TrabajoBandos atacante in participantes)
        {
            if (!atacante.Presente) continue;

            TrabajoBandos objetivo = RivalMasDebil(atacante);
            if (objetivo != null) objetivo.Resistencia -= atacante.danoPorSegundo * Random.Range(0.5f, 1.5f) * dt;
        }

        for (int i = participantes.Count - 1; i >= 0; i--)
        {
            TrabajoBandos p = participantes[i];
            if (p.Resistencia > 0f) continue;

            p.Resistencia = 0f;
            Quitar(p); // derrotado
        }

        if (TodosDelMismoBando()) Terminar();
    }

    private TrabajoBandos RivalMasDebil(TrabajoBandos atacante)
    {
        TrabajoBandos elegido = null;
        foreach (TrabajoBandos p in participantes)
        {
            if (p.bando == atacante.bando || !p.Presente || p.Resistencia <= 0f) continue;
            if (elegido == null || p.Resistencia < elegido.Resistencia) elegido = p;
        }
        return elegido;
    }

    private void Anadir(TrabajoBandos t)
    {
        participantes.Add(t);
        t.Encuentro = this;
        t.Enfado = t.enfadoInicial;
    }

    public void Quitar(TrabajoBandos t)
    {
        if (!participantes.Remove(t)) return;

        t.Encuentro = null;
        t.Presente = false;
        foreach (TrabajoBandos otro in participantes)
        {
            t.Ignorar(otro);
            otro.Ignorar(t);
        }
    }

    private void Terminar()
    {
        while (participantes.Count > 0)
            Quitar(participantes[participantes.Count - 1]);
    }

    private int Presentes()
    {
        int n = 0;
        foreach (TrabajoBandos p in participantes)
            if (p.Presente) n++;
        return n;
    }

    private bool TodosDelMismoBando()
    {
        foreach (TrabajoBandos p in participantes)
            if (p.bando != participantes[0].bando) return false;
        return true;
    }
}