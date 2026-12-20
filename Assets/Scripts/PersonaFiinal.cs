using HeyHeyThere.SceneTransitionsFree;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class PersonaFiinal : MonoBehaviour, IInteractive
{
    [SerializeField] private string[] itemsToCheck;

    [Header("Dialogos")]
    [SerializeField] private ConversationTemplate conversacionInical;
    [SerializeField] private ConversationTemplate acierto;
    [SerializeField] private ConversationTemplate errorNombre;
    [SerializeField] private ConversationTemplate errorObjeto;

    [Header("Input")]
    [SerializeField] private GameObject panelInputNombre;
    [SerializeField] private TMP_InputField inputNombre; 

    private ConversationTemplate runtime;     
    private List<Line> lineasIniciales;

    private bool esperandoNombre = true; 
    public static bool escribiendo = false;

    private void Awake()
    {
        lineasIniciales = new List<Line>(conversacionInical.converationLines);
        runtime = Instantiate(conversacionInical);
    }

    private void OnDestroy()
    {
        if (runtime != null) Destroy(runtime);
        escribiendo = false;
    }

    public ConversationTemplate GetDialogue()
    {
        // bool todoBien = true;
        //foreach (string item in itemsToCheck)
        //{
        //    if (!Inventory.Singleton.HasItem(item)) { todoBien = false; break; }
        //}

        var lineas = runtime.converationLines;
        lineas.Clear();
        lineas.AddRange(lineasIniciales);
        //lineas.AddRange(todoBien ? acierto.converationLines : error.converationLines);
        return runtime;
    }

    public void PanelInput()
    {
        BloquearJugador(true);
        escribiendo = true;
        panelInputNombre.SetActive(true);
        inputNombre.text = "";
        inputNombre.ActivateInputField();

        Invoke(nameof(LiberarCursor), 0.05f);
    }

    private void LiberarCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ComprobarRespuesta()
    {
        string nombreEscrito = inputNombre.text.Trim().ToLower(); // Convertir a minúsculas para evitar fallos con mayúsculas
        panelInputNombre.SetActive(false);
        escribiendo = false;

        if (nombreEscrito.Contains("juan") && nombreEscrito.Contains("fran")) // lo básico para saber que es juan fran
        {
            bool todoBien = true;
            foreach (string item in itemsToCheck) // comprobar que tiene los objetos necesarios
            {
                if (!Inventory.Singleton.HasItem(item)) { todoBien = false; break; }
            }
            DialogueManager.Instance.DecirDialogo(todoBien ? acierto : errorObjeto);
        }
        else // si el nombre no es correcto avisar
        {
            esperandoNombre = true;
            DialogueManager.Instance.DecirDialogo(errorNombre);
        }
    }

    private void BloquearJugador(bool bloquear)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        FirstPersonMovement fpm = player.GetComponent<FirstPersonMovement>();
        if (fpm != null) fpm.lockMovement = bloquear;
        else if (player.GetComponent<InteriorMOvement>() != null)
            player.GetComponent<InteriorMOvement>().lockMovement = bloquear;
    }


    public void Interact() { }
    public void OnExit() 
    {
        //Debug.Log("OnExit"); 
        //if (esperandoNombre)
        //{
        //    Debug.Log("OnExit2222");
        //    esperandoNombre = false;
        //    PanelInput();
        //}

        /*
        bool todoBien = true;
        foreach (string item in itemsToCheck)
        {
            if (!Inventory.Singleton.HasItem(item)) { todoBien = false; break; }
        }
        if (!todoBien) return;
        GameObject player = GameObject.FindWithTag("Player");
        SavePartida.Singleton.Guardar(player.transform.position, player.transform.rotation, 8);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneTransition.ChangeScene(8, "diamonds");//uso del asset
        */
    }
    public void OnHover() { }

}

[Serializable]
public class InfoCuerpo
{
    public string nombre;
    public string[] objetos; 
}