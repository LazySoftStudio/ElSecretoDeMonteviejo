using Unity.Mathematics;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonMovement : MonoBehaviour
{
    public float moveSpeed = 5f;
    public float mouseSensitivity = 2f;
    public Transform cameraTransform;

    private CharacterController controller;
    private float xRotation = 0f;
    [SerializeField] private float gravity = -9.81f;
    public bool lockMovement = false;
    private float verticalVelocity;
    [SerializeField] private bool restaurarValores = false;
    private float caidaMaxima = 50f;
    private Vector3 posInicial;
    private Quaternion rotInicial;
    

    void Start()
    {
        controller = GetComponent<CharacterController>();
        mouseSensitivity = PlayerPrefs.GetFloat("Sensibilidad", 1f);//sensibilidad
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        
        
        //restaura la posicion anterior
        if (restaurarValores)
        {
            DatosPartida datos = SavePartida.Singleton.Cargar(SavePartida.Singleton.GetKey());
            if (datos == null) datos = new DatosPartida();
            Teletransportar(datos.posicion, datos.rotacion);
            //transform.position = DataRestorerer.Singleton.GetLastPos();
            //transform.rotation = DataRestorerer.Singleton.GetLastRotation();
        }
        posInicial = transform.position;
        rotInicial = transform.rotation;
    }
    

    void Update()
    {
        if (lockMovement)
        {
            return;
        }
        if (transform.position.y < posInicial.y - caidaMaxima)
        {
            Teletransportar(posInicial, rotInicial);
            verticalVelocity = 0;
            return;
        }
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        Vector3 move = (-transform.up * horizontal + transform.forward * vertical).normalized;
        controller.Move(move * moveSpeed * Time.deltaTime);

        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -70f, 20f);

        cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        transform.Rotate(Vector3.right * mouseX);
        // Aplicar gravedad
        if (controller.isGrounded)
        {
            verticalVelocity = -1f; // pegado al suelo
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }

        move.y = verticalVelocity;

        // Mover personaje con colisiones
        controller.Move(move * Time.deltaTime);
    }
    void Teletransportar(Vector3 pos, Quaternion rot)
    {
        CharacterController cc = GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        transform.SetPositionAndRotation(pos, rot);

        if (cc != null) cc.enabled = true;
    }
    //cosas de sensibilidad
    private void OnEnable()
    {
        MusicController.OnSensibilidadCambiada += ActualizarSensibilidad;
    }

    private void OnDisable()
    {
        MusicController.OnSensibilidadCambiada -= ActualizarSensibilidad;
    }

    private void ActualizarSensibilidad(float nuevaSensibilidad)
    {
        mouseSensitivity = nuevaSensibilidad;
    }
}