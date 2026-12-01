using UnityEngine;

public class NoMostrar : MonoBehaviour
{
    public GameObject o1;
    public GameObject o2;
    private void Update()
    {
        //muestra solo si tiene la carta
        o1.SetActive(Inventory.Singleton.HasItem("CartaCerrada"));
        o2.SetActive(o1.activeInHierarchy);
    }
}
