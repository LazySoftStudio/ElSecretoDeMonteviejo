using UnityEngine;
using UnityEngine.AI;

public class NPCInteract : MonoBehaviour, IInteractive
{
    [SerializeField] private ConversationTemplate ct;
    [SerializeField] private NavMeshAgent nma;
    [SerializeField] private AldeanoGenerico aldeGen;
    [SerializeField] private Vector3 anteriorPos;
    private bool puedeMoverse = true;

    public ConversationTemplate GetDialogue()
    {
        anteriorPos = nma.destination;//anterior
        puedeMoverse = false;
        aldeGen.pausar = true;
        aldeGen.animator.SetTrigger("Interactuar");
        return ct;
    }

    public void Interact()
    {

    }

    public void OnExit()
    {
        nma.destination = anteriorPos;
        aldeGen.pausar = false;
        puedeMoverse = true;
        nma.isStopped = false;
        aldeGen.animator.SetTrigger("FinInteractuar");
    }

    public void OnHover()
    {
        Debug.Log("Listo para interactuar");
    }
    void LateUpdate()
    {
        if (!puedeMoverse)
        {
            nma.isStopped = true;
            nma.ResetPath();
        }
    }

}
