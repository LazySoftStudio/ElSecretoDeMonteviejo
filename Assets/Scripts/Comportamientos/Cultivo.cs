using UnityEngine;

public class Cultivo : MonoBehaviour
{
    [Header("Datos")]
    [SerializeField] string tipo = "patata";
    [SerializeField] float crecimientoPorRiego = 50f;
    public float consumo = 2f;

    [Header("Modelos: semilla, brote, madura")]
    [SerializeField] GameObject[] fases;

    [Header("Estado")]
    [SerializeField] float crecimiento = 0f;
    [SerializeField] bool regado = false;

    void Start()
    {
        ActualizarModelo();
    }

    //---------------CONSULTA---------------

    public bool Maduro => crecimiento >= 100f;
    public bool NecesitaAgua => !regado && !Maduro;

    //------------------CAMBIAR-------------------

    public void Regar()
    {
        regado = true;
        crecimiento = Mathf.Min(crecimiento + crecimientoPorRiego, 100f);
        ActualizarModelo();
    }

    public void NuevoDia()
    {
        regado = false;
    }

    public void ActualizarModelo()
    {
        if (fases == null || fases.Length == 0) return;

        int faseActual = Mathf.FloorToInt(crecimiento / 100 * (fases.Length - 1));
        for (int i = 0; i < fases.Length; i++)
        {
            fases[i].SetActive(i == faseActual);
        }
    }
}
