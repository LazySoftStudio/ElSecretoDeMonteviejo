using UnityEngine;

// Permite que Antonio hable con un niño
public class NinoInteract : MonoBehaviour, IInteractive
{
    [System.Serializable]
    public class PerfilDialogo
    {
        public string perfil; // el mismo que en Nino
        public ConversationTemplate[] conversaciones;
        public ConversationTemplate llorando;
    }

    [SerializeField] private Nino nino;
    [SerializeField] private PerfilDialogo[] perfiles;
    [Tooltip("Opcional: si el niño tiene una misión, su diálogo manda sobre los del perfil")]
    [SerializeField] private ConditionalDialogue dialogoMision;

    private ConversationTemplate elegida;
    private int siguiente; // para no repetir hasta haberlas dicho todas

    void Awake()
    {
        if (nino == null) nino = GetComponent<Nino>();
    }

    public void Interact()
    {
        elegida = null;
        if (!nino.PuedeConversar()) return;

        if (dialogoMision != null)
        {
            dialogoMision.Interact();
            elegida = dialogoMision.GetDialogue();
        }
        else
        {
            elegida = ElegirConversacion();
        }

        if (elegida != null) nino.PeticionDialogo(elegida.name);
    }

    private ConversationTemplate ElegirConversacion()
    {
        foreach (PerfilDialogo p in perfiles)
        {
            if (p.perfil != nino.perfil) continue;
            if (nino.isCrying && p.llorando != null) return p.llorando;
            if (p.conversaciones.Length == 0) return null;
            return p.conversaciones[siguiente++ % p.conversaciones.Length];
        }
        return null;
    }

    public ConversationTemplate GetDialogue()
    {
        return elegida; // null si ahora mismo no puede hablar
    }

    public void OnHover()
    {

    }

    public void OnExit()
    {

    }
}
