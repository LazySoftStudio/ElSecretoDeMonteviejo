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
    [SerializeField] private ConversationTemplate error;

    [Header("Input")]
    [SerializeField] private GameObject panelInputNombre;
    [SerializeField] private TMP_InputField inputNombre; 

    private ConversationTemplate runtime;     
    private List<Line> lineasIniciales;

    private bool esperandoNombre = true; 

    private void Awake()
    {
        lineasIniciales = new List<Line>(conversacionInical.converationLines);
        runtime = Instantiate(conversacionInical);
    }

    private void OnDestroy()
    {
        if (runtime != null) Destroy(runtime);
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
        panelInputNombre.SetActive(true);
        inputNombre.text = "";
        inputNombre.ActivateInputField();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true; 
    }

    public void ComprobarRespuesta()
    {
        string nombreEscrito = inputNombre.text.Trim();
        panelInputNombre.SetActive(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (nombreEscrito.Contains("uan") && nombreEscrito.Contains("ran")) // Juan Fran reducido a lo simple (pueden escribir juanfran, Juanfran, Juan Francisco...)
        {
            bool todoBien = true;
            foreach (string item in itemsToCheck)
            {
                if (!Inventory.Singleton.HasItem(item)) { todoBien = false; break; }
            }
            var lineas = runtime.converationLines;
            lineas.AddRange(todoBien ? acierto.converationLines : error.converationLines);
        }
        else
        {
            esperandoNombre = true; 
        }
    }


    public void Interact() { }
    public void OnExit() 
    {
        Debug.Log("OnExit"); 
        if (esperandoNombre)
        {
            Debug.Log("OnExit2222");
            esperandoNombre = false;
            PanelInput();
        }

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