using HeyHeyThere.SceneTransitionsFree;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class UIutils : MonoBehaviour
{
    public bool checkUpdate = false;
    public GameObject inventario;
    public GameObject antonio;
    public GameObject pausa;
    public GameObject ajustes;
    public GameObject controles;
    public GameObject archivos;
    public GameObject mapa;
    public void ChangeScene(int sceneIndex) 
    {
        SceneTransition.ChangeScene(sceneIndex, "diamonds");//uso del asset
    }

    public void OpenCloseOverlay(GameObject overlay)
    {
        overlay.SetActive(!overlay.active);
    }


    public void OpenCloseOverlayAndMouse(GameObject overlay)
    {
        overlay.SetActive(!overlay.active);
        FirstPersonMovement fps = antonio.GetComponent<FirstPersonMovement>();
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else 
        {
            bool hablando = EnDialogo();
            if (fps) fps.lockMovement = hablando;
            if (!antonio.GetComponent<FirstPersonMovement>()) antonio.GetComponent<InteriorMOvement>().lockMovement = hablando;
            if (!hablando)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            Time.timeScale = 1f;
        }
    }

    public void GuardarYSalir()
    {
        GameObject player = GameObject.FindWithTag("Player");
        SavePartida.Singleton.QuickSave(player.transform.position, player.transform.rotation, SceneManager.GetActiveScene().buildIndex);
        Time.timeScale = 1f;
        ChangeScene(4);//seleccion de partidas
    }

    private bool GetMapa()
    {
        if (mapa == null)
        {
            return false;
        }
        return mapa.activeInHierarchy;
    }

    private void Update()
    {
        if (!checkUpdate) return;
        if (Input.GetKeyDown(KeyCode.M) && !pausa.gameObject.activeInHierarchy && !inventario.gameObject.activeInHierarchy && !controles.gameObject.activeInHierarchy && !ajustes.gameObject.activeInHierarchy)
        {
            if (mapa == null) return;
            if (mapa.gameObject.activeInHierarchy)
            {
                mapa.SetActive(false);
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                Time.timeScale = 1f;
            }
            else
            {
                mapa.SetActive(true);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                Time.timeScale = 0f;
            } 
        }

        if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Escape))
        {
            if (Input.GetKeyDown(KeyCode.Q) && (pausa.active || PersonaFiinal.escribiendo || GetMapa()))
            {
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape) && (inventario.active || GetMapa()))
            {
                return;
            }
            if (archivos && archivos.activeSelf)
            {
                archivos.SetActive(false);
                if (Input.GetKeyDown(KeyCode.Q))
                {
                    inventario.SetActive(true);
                }
                else
                {
                    pausa.SetActive(true);
                }
                return;
            }

            FirstPersonMovement fps = antonio.GetComponent<FirstPersonMovement>();
            if (Time.timeScale == 0)
            {
                bool hablando = EnDialogo();
                if(fps) fps.lockMovement = hablando;
                if (!fps) antonio.GetComponent<InteriorMOvement>().lockMovement = hablando;
                if (Input.GetKeyDown(KeyCode.Q))
                {
                    inventario.SetActive(false);
                }
                else
                {
                    pausa.SetActive(false);
                    ajustes.SetActive(false);
                    if (controles) controles.SetActive(false);
                }
                if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
                Cursor.lockState = hablando ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = hablando;
                Time.timeScale = 1f;
            }
            else
            {
                if (fps) fps.lockMovement = true;
                if (!fps) antonio.GetComponent<InteriorMOvement>().lockMovement = true;
                if (Input.GetKeyDown(KeyCode.Q))
                {
                    inventario.SetActive(true);
                }
                else
                {
                    pausa.SetActive(true);
                }
                Time.timeScale = 0;//para juego
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            
        }
    }

    private bool EnDialogo()
    {
        if (PersonaFiinal.escribiendo) return true;
        return DialogueManager.Instance != null && DialogueManager.Instance.ct != null;
    }

}
