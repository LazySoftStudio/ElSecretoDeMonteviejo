using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class SpinInteract : MonoBehaviour, IInteractive
{
    private enum Fase { Quieto, Vuelta, Elevando, Rebotando, Volviendo }
    public GameObject interact;
    public GameObject pausa;
    [Header("Vueltas sueltas (grados por segundo)")]
    [SerializeField] private float[] vueltaSpeeds = { 180f, 360f, 720f };

    [Header("Fase final")]
    [SerializeField] private float infiniteSpeed = 1080f;     // giro en grados por segundo
    [SerializeField] private float duracionTotal = 20f;
    [SerializeField] private float duracionElevacion = 5f;
    [SerializeField] private float alturaElevacion = 1f;      // metros que sube
    [SerializeField] private float velocidadRebote = 6f;      // metros por segundo
    [SerializeField] private float radioMaximo = 15f;         // no se aleja más de esto del punto inicial
    [SerializeField] private float duracionRegreso = 1.5f;    // los últimos segundos vuelve a su sitio

    [SerializeField] private ConversationTemplate ct;

    private Rigidbody rb;
    private Vector3 initialPos;
    private Quaternion initialRot;

    private Fase fase = Fase.Quieto;
    private int interacciones = 0;
    private float currentSpeed;
    private float gradosGirados;
    private float tiempo;
    private Vector3 ultimaVelocidad;
    private Vector3 posInicioRegreso;
    private Quaternion rotInicioRegreso;
    private Outline outline;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip musicaFinal;

    private void Awake()
    {
        outline = GetComponent<Outline>();
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.freezeRotation = true; // los choques no lo hacen volcar; el giro lo controlamos nosotros
    }

    private void Start()
    {
        initialPos = transform.position;
        initialRot = transform.rotation;
    }

    public ConversationTemplate GetDialogue() => null;

    public void Interact()
    {
        if (fase != Fase.Quieto) return; // mientras se mueve, no cuenta

        interacciones++;

        if (interacciones <= vueltaSpeeds.Length)
        {
            fase = Fase.Vuelta;
            currentSpeed = vueltaSpeeds[interacciones - 1];
            gradosGirados = 0f;
            audioSource.clip = musicaFinal;
            audioSource.Play();
        }
        else
        {
            fase = Fase.Elevando;
            tiempo = 0f;
            audioSource.clip = musicaFinal;
            audioSource.Play();
        }
    }

    public void OnExit()
    {
        // Solo se corta la vuelta suelta; la fase final sigue aunque el jugador se vaya
        if (fase == Fase.Vuelta) Parar();
    }

    public void OnHover()
    {
        Debug.Log("Listo para interactuar");
    }

    private void Update()
    {
        if (pausa.gameObject.activeInHierarchy)
        {
            audioSource.Pause();
        }
        else
        {
            audioSource.UnPause();
        }
        switch (fase)
        {
            case Fase.Vuelta:
                float paso = Mathf.Min(currentSpeed * Time.deltaTime, 360f - gradosGirados);
                gradosGirados += paso;
                transform.Rotate(Vector3.up, paso, Space.World);
                if (gradosGirados >= 360f) Parar();
                break;

            case Fase.Elevando:
                outline.OutlineMode = Outline.Mode.OutlineAll;
                outline.enabled = true;
                tiempo += Time.deltaTime;
                float tSubida = Mathf.SmoothStep(0f, 1f, tiempo / duracionElevacion);
                transform.position = initialPos + Vector3.up * alturaElevacion * tSubida;
                transform.Rotate(Vector3.up, infiniteSpeed * Time.deltaTime, Space.World);
                if (tiempo >= duracionElevacion) EmpezarRebote();
                break;

            case Fase.Rebotando:
                outline.OutlineMode = Outline.Mode.OutlineAll;
                outline.enabled = true;
                tiempo += Time.deltaTime;
                if (tiempo >= duracionTotal - duracionRegreso) EmpezarRegreso();
                break;

            case Fase.Volviendo:
                outline.OutlineMode = Outline.Mode.OutlineAll;
                outline.enabled = true;
                tiempo += Time.deltaTime;
                float tVuelta = Mathf.Clamp01((tiempo - (duracionTotal - duracionRegreso)) / duracionRegreso);
                float s = Mathf.SmoothStep(0f, 1f, tVuelta);
                transform.position = Vector3.Lerp(posInicioRegreso, initialPos, s);
                transform.rotation = Quaternion.Slerp(rotInicioRegreso, initialRot, s);
                if (tVuelta >= 1f)
                {
                    Parar();
                    interact.SetActive(false);
                    interacciones = 0; // vuelve a empezar el ciclo
                }
                break;
        }
    }

    private void FixedUpdate()
    {
        if (fase != Fase.Rebotando) return;

        Vector3 v = rb.linearVelocity;
        if (v.sqrMagnitude < 0.01f) v = Random.onUnitSphere; // si se queda atascado, nueva dirección

        // Si se aleja demasiado del punto inicial, lo mandamos de vuelta hacia él
        Vector3 offset = rb.position - initialPos;
        if (offset.magnitude > radioMaximo && Vector3.Dot(v, offset) > 0f)
            v = -offset;

        rb.linearVelocity = v.normalized * velocidadRebote; // velocidad siempre constante
        ultimaVelocidad = rb.linearVelocity;

        // Sigue girando mientras rebota
        rb.MoveRotation(Quaternion.AngleAxis(infiniteSpeed * Time.fixedDeltaTime, Vector3.up) * rb.rotation);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (fase != Fase.Rebotando) return;

        // Rebote "perfecto": refleja la dirección contra la superficie que ha golpeado
        Vector3 normal = collision.GetContact(0).normal;
        rb.linearVelocity = Vector3.Reflect(ultimaVelocidad, normal).normalized * velocidadRebote;
    }

    private void EmpezarRebote()
    {
        fase = Fase.Rebotando;
        rb.isKinematic = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // que no atraviese paredes
        rb.interpolation = RigidbodyInterpolation.Interpolate;               // movimiento suave
        rb.linearVelocity = Random.onUnitSphere * velocidadRebote;
        ultimaVelocidad = rb.linearVelocity;
    }

    private void EmpezarRegreso()
    {
        rb.linearVelocity = Vector3.zero;
        rb.interpolation = RigidbodyInterpolation.None;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        rb.isKinematic = true;

        posInicioRegreso = transform.position;
        rotInicioRegreso = transform.rotation;
        fase = Fase.Volviendo;
    }

    private void Parar()
    {
        outline.enabled = false;
        audioSource.Stop();
        fase = Fase.Quieto;
        transform.SetPositionAndRotation(initialPos, initialRot);
        interact.SetActive(true);
    }
}