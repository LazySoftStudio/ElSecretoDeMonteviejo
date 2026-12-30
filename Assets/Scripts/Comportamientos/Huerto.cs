using UnityEngine;

public class Huerto : MonoBehaviour
{
    [SerializeField] Transform[] parcelas;
    [SerializeField] Cultivo prefabCultivo;

    [SerializeField] float posicion = 1;

    Cultivo[] cultivos;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Awake()
    {
        cultivos = new Cultivo[parcelas.Length];
    }

    //-----------CONSULTAS-----------------

    public int ParcelaLibre() //número de la primera parcela vacía, -1 si no hay
    {
        for(int i = 0; i < cultivos.Length; i++)
        {
            if (cultivos[i] == null) return i;
        }

        return -1;
    }

    public Vector3 PosicionParcela(int i) //posición de la parcela deseada
    {
        return parcelas[i].position;
    }

    public Cultivo PrimeroSinRegar()
    {
        foreach (Cultivo c in cultivos)
        {
            if (c != null && c.NecesitaAgua) return c;
        }

        return null;
    }

    public Cultivo PrimeroMaduro()
    {
        foreach(Cultivo c in cultivos)
        {
            if (c != null && c.Maduro) return c;
        }
        return null;
    }

    //---------------MODIFICACIONES------------------

    public void Plantar(int i)
    {
        cultivos[i] = Instantiate(prefabCultivo, parcelas[i].position + Vector3.up * posicion, prefabCultivo.transform.rotation);
    }

    public void Recolectar(Cultivo cultivo)
    {
        for (int i = 0;  i < cultivos.Length; i++)
        {
            if (cultivos[i] == cultivo) cultivos[i] = null;
        }
        Destroy(cultivo.gameObject);
    }

    public void NuevoDia()
    {
        foreach (Cultivo c in cultivos)
        {
            if (c != null) c.NuevoDia();
        }
    }


}
