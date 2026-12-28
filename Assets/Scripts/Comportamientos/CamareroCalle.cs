using UnityEngine;

public class CamareroCalle : MonoBehaviour
{
    [SerializeField] private GameObject camarero;
    [SerializeField] private CicloDiaNoche ciclo;
    [SerializeField] private float horaApertura = 9f;
    [SerializeField] private float horaCierre = 2f;
    [SerializeField] private float distanciaVisible = 25f;
    private Transform antonio;
    private bool primeraVez = true;

    void Start()
    {
        antonio = GameObject.FindWithTag("Player").transform;
    }

    void Update()
    {
        bool enLaCalle = ciclo.Hora >= horaCierre && ciclo.Hora < horaApertura;
        if (camarero.activeSelf == enLaCalle && !primeraVez) return;

        bool cerca = Vector3.Distance(antonio.position, camarero.transform.position) < distanciaVisible;
        if (cerca && !primeraVez) return;

        camarero.SetActive(enLaCalle);
        primeraVez = false;
    }
}
