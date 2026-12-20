using HeyHeyThere.SceneTransitionsFree;
using NUnit.Framework;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance;//singleton
    public TextMeshProUGUI textComponet;
    public TextMeshProUGUI nombre;
    public GameObject padre1;
    public GameObject padre2;
    public GameObject option1;
    public GameObject option2;
    public GameObject option3;
    public GameObject option4;
    private List<string> lines;
    public float textSpeed = 0.03f;
    private List<string> nameQHabla;

    public List<Option> opcionesActuales;
    public ConversationTemplate ct;
    private int index;
    private GameObject player;
    private bool hayQDarItem = false;
    public GameObject itemsVisuals;
    public Image itemIMG;
    public TextMeshProUGUI itemText;
    private bool avanzarDialogo = false;
    void Start()
    {
        player = GameObject.FindGameObjectWithTag("Player");
        nameQHabla = new List<string>();
        lines = new List<string>();
        opcionesActuales = new List<Option>();
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
        
    }

    private void Empezar()
    {
        textComponet.text = string.Empty;
        nombre.text = string.Empty;
        option1.SetActive(false);
        option2.SetActive(false);
        option3.SetActive(false);
        option4.SetActive(false);
        FirstPersonMovement fpm = player.GetComponent<FirstPersonMovement>();
        if (fpm) { fpm.lockMovement = true; } else
        {
            player.GetComponent<InteriorMOvement>().lockMovement = true;
        }
        StartDialogue();//cambiar
    }


    // Update is called once per frame
    void Update()
    {

        // Si el jugador está escribiendo en un InputField, ignorar teclas del diálogo
        if (EventSystem.current != null &&
       EventSystem.current.currentSelectedGameObject != null &&
       EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null)
        {
            return;
        }

        // Consumimos la pulsación del botón nada más empezar
        bool botonPulsado = avanzarDialogo;
        avanzarDialogo = false;

        if (Time.timeScale == 0) return;

        if (!botonPulsado && !Input.GetKeyDown(KeyCode.Space)) return;

        if (ct == null)
        {
            // No hay diálogo activo: el botón solo cierra lo que quede abierto
            if (botonPulsado) CerrarDialogo();
            return;
        }

        if (textComponet.text == lines[index])
        {
            if (opcionesActuales.Count > 0) return;
            NextLine();
        }
        else
        {
            StopAllCoroutines();
            textComponet.text = lines[index];
        }
    }

    private void CerrarDialogo()
    {
        StopAllCoroutines();
        padre1.SetActive(false);
        padre2.SetActive(false);
        option1.SetActive(false);
        option2.SetActive(false);
        option3.SetActive(false);
        option4.SetActive(false);
        itemsVisuals.SetActive(false);
        hayQDarItem = false;

        // Si cierras a mitad de diálogo, hay que devolver el control al jugador
        if (ct != null)
        {
            FirstPersonMovement fpm = player.GetComponent<FirstPersonMovement>();
            if (fpm) fpm.lockMovement = false;
            else player.GetComponent<InteriorMOvement>().lockMovement = false;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ct = null;
        }
    }

    private void StartDialogue()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        index = 0;
        nameQHabla.Clear();
        opcionesActuales.Clear();
        lines.Clear();
        if (ct == null)
        {
            padre1.SetActive(false);
            padre2.SetActive(false);
            FirstPersonMovement fpm = player.GetComponent<FirstPersonMovement>();
            if (fpm) { fpm.lockMovement = false; }
            else
            {
                player.GetComponent<InteriorMOvement>().lockMovement = false;
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ct = null;
            return;
        }
        foreach (Line l in ct.converationLines)
        {
            lines.Add(l.dialogueLine);
            nameQHabla.Add(l.speakerName);
        }
        GetOptions();

        padre1.SetActive(true);
        padre2.SetActive(true);
        StartCoroutine(TypeLIne());
    }

    private void GetOptions()
    {
        opcionesActuales.Clear();
        foreach (Option o in ct.converationLines[index].options)
        {
            opcionesActuales.Add(o);
        }
        if (opcionesActuales.Count == 0)
        {
            return;
        }
        TextMeshProUGUI[] l = option1.gameObject.GetComponent<TMPGetter>().GetTexts();
        if (opcionesActuales.Count == 1)
        {
            option1.SetActive(true);
        }
        if (opcionesActuales.Count == 2)
        {
            option2.SetActive(true);
            l = option2.gameObject.GetComponent<TMPGetter>().GetTexts();
        }
        if (opcionesActuales.Count == 3)
        {
            option3.SetActive(true);
            l = option3.gameObject.GetComponent<TMPGetter>().GetTexts();
        }
        if (opcionesActuales.Count == 4)
        {
            option4.SetActive(true);
            l = option4.gameObject.GetComponent<TMPGetter>().GetTexts();
        }
        //poner textos
        Debug.Log(opcionesActuales.Count + " - "+l.Length);
        for (int i = 0; i < l.Length; i++)
        {
            l[i].text = opcionesActuales[i].optionText;
        }

    }

    IEnumerator TypeLIne()
    {
        hayQDarItem = ct.converationLines[index].eventType == DialogueEventType.GiveItem;
        nombre.text = nameQHabla[index];
        foreach (char c in lines[index].ToCharArray())
        {
            textComponet.text += c;
            yield return new WaitForSeconds(textSpeed);

        }
    }

    private void NextLine()
    {
        itemsVisuals.SetActive(hayQDarItem);
        if (hayQDarItem)//me tiene que dar un objeto
        {
            foreach (ItemSO i in ct.converationLines[index].itemsToGive)
            {
                Inventory.Singleton.AddItem(i.item.nombreItem);
                itemText.text = i.item.nombreItem;
                itemIMG.sprite = i.item.imagen;
            }
            hayQDarItem = false;
            return;
        }
        
        option1.SetActive(false);
        option2.SetActive(false);
        option3.SetActive(false);
        option4.SetActive(false);
        if (index < lines.Count - 1)
        {
            index++;
            textComponet.text = string.Empty;
            GetOptions();
            StartCoroutine(TypeLIne());
        }
        else
        {
            //nada mas que decir
            padre1.SetActive(false);
            padre2.SetActive(false);
            FirstPersonMovement fpm = player.GetComponent<FirstPersonMovement>();
            if (fpm) { fpm.lockMovement = false; }
            else
            {
                player.GetComponent<InteriorMOvement>().lockMovement = false;
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (ct.converationLines[index].eventType == DialogueEventType.ChangeScene)//cambiar de escena
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                string sceneName = ct.converationLines[index].optionalParameter.Trim();
                ct = null;
                GameObject player = GameObject.FindWithTag("Player");
                int escena = sceneName == "CinematicaPelea" ? 9 : 8;
                SavePartida.Singleton.Guardar(player.transform.position, player.transform.rotation, escena);
                SceneTransition.ChangeScene(sceneName, "diamonds");
                return;
            }

            if (ct.converationLines[index].eventType == DialogueEventType.CallFunction)
            {
                string param = ct.converationLines[index].optionalParameter.Trim();
                string[] datos = param.Split(','); // Separa por la coma para diferenciar entre el nombre del objeto y el nombre de la función

                if (datos.Length == 2)
                {
                    string nombreObjeto = datos[0].Trim();
                    string nombreFuncion = datos[1].Trim();

                    GameObject objetivo = GameObject.FindGameObjectWithTag(nombreObjeto);
                    if (objetivo != null)
                    {
                        objetivo.SendMessage(nombreFuncion, SendMessageOptions.DontRequireReceiver);
                    }
                    else
                    {
                        Debug.LogWarning("No se encontró el objeto: " + nombreObjeto);
                    }
                }
            }
            ct = null;
        }
    }

    public void DecirDialogo(ConversationTemplate con)
    {
        EventSystem.current.SetSelectedGameObject(null);//desmarca todos los botones
        StopAllCoroutines();
        ct = con;
        Empezar();
    }

    public void Opcion1() 
    {
        DecirDialogo(opcionesActuales[0].nextDialogue);
    }
    public void Opcion2()
    {
        DecirDialogo(opcionesActuales[1].nextDialogue);
    }
    public void Opcion3()
    {
        DecirDialogo(opcionesActuales[2].nextDialogue);
    }
    public void Opcion4()
    {
        DecirDialogo(opcionesActuales[3].nextDialogue);
    }

    public void AvanzarDialogo() 
    {
        avanzarDialogo = true;
    }


}
