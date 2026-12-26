using UnityEngine;

public enum TipoActividad { Tobogan, Columpio, Caballito, Balancin }

// Elemento del parque en el que pueden jugar los niños (se pone en la lista de Parque).
// Si tiene plazas, el niño se monta. Si no, juega de pie en puntoJuego
public class ActividadInfantil : MonoBehaviour
{
    [System.Serializable]
    public class Plaza
    {
        public Transform suelo; // desde dónde se sube y dónde se baja
        public Transform asiento; // dónde se coloca el niño, mirando hacia delante (hijo del juego, para moverse con él)
    }

    public TipoActividad tipo;
    public int capacidad = 1; // cuantos niños caben a la vez
    public float riesgoCaida = 1f; // 0 = aquí nadie se cae
    public Transform puntoJuego; // donde se coloca el niño para jugar

    [Header("Montarse (opcional)")]
    public Plaza[] plazas;
    [Tooltip("Solo en el tobogán: puntos por los que se baja. El último es donde se pone de pie")]
    public Transform[] bajada;

    [Header("Balanceo (0 grados = no se mueve)")]
    [SerializeField] private float angulo = 0f;
    [SerializeField] private float velocidad = 2.5f;
    [SerializeField] private Vector3 eje = Vector3.right; // en local
    [Tooltip("Punto que se queda quieto. Vacío: el centro del objeto")]
    [SerializeField] private Transform pivote;
    [SerializeField] private int ninosParaMoverse = 1;

    private bool[] ocupadas;
    private int montados = 0;
    private float amplitud, fase;
    private Vector3 posInicial, puntoFijo;
    private Quaternion rotInicial;

    public bool EsTobogan => bajada != null && bajada.Length > 0;

    void Awake()
    {
        ocupadas = new bool[capacidad];
        posInicial = transform.position;
        rotInicial = transform.rotation;
        puntoFijo = pivote != null ? pivote.position : posInicial;
    }

    // Empieza y termina poco a poco
    void Update()
    {
        if (angulo == 0f || (montados < ninosParaMoverse && amplitud == 0f)) return;

        amplitud = Mathf.MoveTowards(amplitud, montados >= ninosParaMoverse ? 1f : 0f, Time.deltaTime);
        fase = amplitud > 0f ? fase + velocidad * Time.deltaTime : 0f;

        Quaternion giro = Quaternion.AngleAxis(Mathf.Sin(fase) * angulo * amplitud, rotInicial * eje);
        transform.SetPositionAndRotation(puntoFijo + giro * (posInicial - puntoFijo), giro * rotInicial);
    }

    #region PLAZAS

    public bool EstaLibre()
    {
        return isActiveAndEnabled && PlazaLibre() >= 0;
    }

    // Hay alguien montado que necesita a otro para que esto se mueva
    public bool EsperaCompanero()
    {
        return montados > 0 && montados < ninosParaMoverse;
    }

    // Devuelve la plaza reservada, o -1 si no queda ninguna
    public int Reservar()
    {
        int plaza = isActiveAndEnabled ? PlazaLibre() : -1;
        if (plaza >= 0) ocupadas[plaza] = true;
        return plaza;
    }

    public void Liberar(int plaza)
    {
        ocupadas[plaza] = false;
    }

    private int PlazaLibre()
    {
        return System.Array.IndexOf(ocupadas, false);
    }

    #endregion

    #region MONTARSE

    // Devuelve el asiento, o null si aquí se juega de pie
    public Transform Montar(int plaza)
    {
        if (plaza >= plazas.Length) return null;
        montados++;
        return plazas[plaza].asiento;
    }

    public void Bajar()
    {
        montados--;
    }

    #endregion

    public Vector3 GetPunto()
    {
        return puntoJuego != null ? puntoJuego.position : transform.position;
    }

    public Vector3 GetPunto(int plaza)
    {
        return plazas != null && plaza < plazas.Length ? plazas[plaza].suelo.position : GetPunto();
    }
}
