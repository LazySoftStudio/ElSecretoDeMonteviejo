using TMPro;
using UnityEngine;

public class Bocadillo : MonoBehaviour
{
    [SerializeField] private Transform personaje;
    [SerializeField] private Transform camara;
    [SerializeField] private float altura = 2.05f;
    [SerializeField] private float duracion = 3.5f;
    [SerializeField] private float tamanioIcono = 0.45f;
    [SerializeField] private SpriteRenderer fondo;
    [SerializeField] private TextMeshPro texto;
    [SerializeField] private SpriteRenderer icono;

    private float tiempo = 0f;
    private bool visible = true;

    public void Decir(string frase)
    {
        texto.text = frase;
        texto.ForceMeshUpdate();
        Vector2 medida = texto.GetPreferredValues(frase, texto.rectTransform.sizeDelta.x, 0f);
        fondo.size = new Vector2(Mathf.Max(medida.x + 0.35f, 0.8f), medida.y + 0.5f);
        fondo.transform.localPosition = new Vector3(0f, fondo.size.y / 2f, 0.01f);
        texto.transform.localPosition = new Vector3(0f, fondo.size.y / 2f + 0.11f, 0f);
        tiempo = duracion;
    }

    public void Decir(string[] frases)
    {
        if (frases.Length > 0) Decir(frases[Random.Range(0, frases.Length)]);
    }

    public void PonerIcono(Sprite sprite)
    {
        icono.sprite = sprite;
        if (sprite == null) return;
        Vector3 medida = sprite.bounds.size;
        icono.transform.localScale = Vector3.one * tamanioIcono / Mathf.Max(medida.x, medida.y);
    }

    public void Callar()
    {
        tiempo = 0f;
    }

    public void Mostrar(bool mostrar)
    {
        visible = mostrar;
    }

    void LateUpdate()
    {
        if (tiempo > 0) tiempo -= Time.deltaTime;

        fondo.enabled = visible && tiempo > 0;
        texto.enabled = visible && tiempo > 0;
        icono.enabled = visible && tiempo <= 0 && icono.sprite != null;

        transform.position = personaje.position + Vector3.up * altura;
        transform.rotation = camara.rotation;
    }
}
