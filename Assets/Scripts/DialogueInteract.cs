using UnityEngine;

public class Dialoguenteract : MonoBehaviour, IInteractive
{
    [SerializeField] private ConversationTemplate ct;
    [SerializeField] private ConversationTemplate despuesPelea;

    public ConversationTemplate GetDialogue()
    {
        if (despuesPelea != null && SavePartida.Singleton != null && SavePartida.Singleton.CinematicaPeleaVista())
        {
            return despuesPelea;
        }
        return ct;
    }

    public void Interact()
    {

    }

    public void OnExit()
    {
        
    }

    public void OnHover()
    {
        Debug.Log("Listo para interactuar");
    }

}
