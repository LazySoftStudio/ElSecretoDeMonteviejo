using UnityEngine;

public class Bocadillo : MonoBehaviour
{
    [SerializeField] private Transform personaje;
    [SerializeField] private Transform camara;
    [SerializeField] private float altura = 2.05f;
    [SerializeField] private float tamanioIcono = 0.45f;
    [SerializeField] private SpriteRenderer icono;

    private bool visible = true;

    public void PonerIcono(Sprite sprite)
    {
        icono.sprite = sprite;
        if (sprite == null) return;
        Vector3 medida = sprite.bounds.size;
        icono.transform.localScale = Vector3.one * tamanioIcono / Mathf.Max(medida.x, medida.y);
    }

    public void Mostrar(bool mostrar)
    {
        visible = mostrar;
    }

    void LateUpdate()
    {
        icono.enabled = visible && icono.sprite != null;

        transform.position = personaje.position + Vector3.up * altura;
        transform.rotation = camara.rotation;
    }
}
