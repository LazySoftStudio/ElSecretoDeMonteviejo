using UnityEngine;

public class BasicInteract : MonoBehaviour
{
    public float dist = 3.0f;
    public Color hoverColor = Color.green;

    private IInteractive current;
    private Outline r;
    public GameObject interactObj;
    private float counter = 0;
    private Animator animator;

    void Start()
    {
        animator = GetComponent<Animator>();
    }

    void Update()
    {
        if (Time.timeScale == 0) return;
        if (counter > 0)
        {
            counter-= Time.deltaTime;   
            return;
        }
        if (Bloqueado())
        {
            interactObj.SetActive(false);
            return;
        }
        Collider[] hits = Physics.OverlapSphere(transform.position, dist);

        IInteractive closest = null;
        Collider closestCol = null;
        float bestDist = float.MaxValue;

        foreach (var col in hits)
        {
            if (col.TryGetComponent(out IInteractive i))
            {
                if (!SeVe(col)) continue;

                float d = Vector3.Distance(transform.position, col.transform.position);

                if (d < bestDist)
                {
                    bestDist = d;
                    closest = i;
                    closestCol = col;
                }
            }
        }

        if (closest != null)
        {
            if (current != closest)
            {
                Clear();
                current = closest;
                current.OnHover();
                interactObj.SetActive(true);
                r = closestCol.GetComponent<Outline>();  
                if (r)
                {
                    r.OutlineColor = hoverColor;
                    r.OutlineMode = Outline.Mode.OutlineVisible;
                    r.OutlineWidth = 10;
                    r.enabled = true;
                }
            }

            if (Input.GetKeyDown(KeyCode.E) || Input.GetButton("Interact"))
            {
                counter = 1.0f;
                if (animator) animator.SetTrigger("Interactuar");
                current.Interact();
                interactObj.SetActive(false);
                if (current.GetDialogue() != null && DialogueManager.Instance.ct == null)
                {
                    DialogueManager.Instance.DecirDialogo(current.GetDialogue());
                }
            }
        }
        else
        {
            Clear();
        }
    }

    private void Clear()
    {
        if (current != null)
        {
            current.OnExit();
            interactObj.SetActive(false);
        }
        if (r)
        {
            r.enabled = false;
        }
        current = null;
        r = null;
    }

    private bool Bloqueado()
    {
        FirstPersonMovement fpm = GetComponent<FirstPersonMovement>();
        if (fpm) return fpm.lockMovement;
        InteriorMOvement im = GetComponent<InteriorMOvement>();
        return im && im.lockMovement;
    }

    private bool SeVe(Collider col)
    {
        Vector3 origen = transform.position + Vector3.up;
        if (Physics.Linecast(origen, col.bounds.center, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == col || hit.transform.IsChildOf(col.transform)) return true;
            Vector3 borde = col.ClosestPointOnBounds(origen);
            return hit.distance >= Vector3.Distance(origen, borde) - 0.1f;
        }
        return true;
    }

    
}
