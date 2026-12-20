using UnityEngine;

public class ConditionalDialogue : MonoBehaviour, IInteractive
{
    [SerializeField] private string itemToCheck;
    [SerializeField] private ConversationTemplate tieneObjeto;
    [SerializeField] private ConversationTemplate noTieneObjeto;
    [SerializeField] private bool entregarObjeto = false;
    public ConversationTemplate GetDialogue()
    {
        if (Inventory.Singleton.HasItem(itemToCheck) || SavePartida.Singleton.EstaEntregado(itemToCheck))
        {
            return tieneObjeto;
        }
        else
        {
            return noTieneObjeto;
        }
    }

    public void Interact()
    {
        if (entregarObjeto && Inventory.Singleton.HasItem(itemToCheck))
        {
            Inventory.Singleton.RemoveItem(itemToCheck);
            SavePartida.Singleton.Entregar(itemToCheck);
        }
    }

    public void OnExit()
    {
        
    }

    public void OnHover()
    {
        
    }
}
