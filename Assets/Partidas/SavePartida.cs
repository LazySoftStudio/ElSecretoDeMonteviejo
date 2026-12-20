using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.VisualScripting;
using UnityEngine;

public class SavePartida : MonoBehaviour
{
    private  string llave;

    public static SavePartida Singleton;
    private DatosPartida actual;
    private void Awake()
    {
        if (Singleton == null)
        {
            Singleton = this;
            DontDestroyOnLoad(Singleton);
        }
        else
        {
            Destroy(gameObject);
        }
    }
    public void Guardar(DatosPartida datos)
    {
        datos.ultimoGuardado = DateTime.Now.ToString("o");
        string json = JsonUtility.ToJson(datos);
        PlayerPrefs.SetString(llave, json);
        PlayerPrefs.Save(); // fuerza la escritura
    }

    public DatosPartida Cargar(string key)
    {
        if (!PlayerPrefs.HasKey(key)) return null;
        llave = key;// actualiza la llave
        string json = PlayerPrefs.GetString(key);
        actual = JsonUtility.FromJson<DatosPartida>(json);
        Inventory.Singleton.Restore(actual.inventario);
        return actual;
    }
    public void Guardar(Vector3 pos, Quaternion rot, int scene)
    {
        actual.ultimoGuardado = DateTime.Now.ToString("o");
        actual.inventario = Inventory.Singleton.GetInventoryNombres();
        CicloDiaNoche ciclo = GameObject.FindWithTag("DiaNoche").GetComponent<CicloDiaNoche>();
        if (ciclo) actual.horaDia = ciclo.Hora;
        Debug.Log(actual.ultimoGuardado);
        actual.sceneNumber = scene;
        actual.restaurarCasa = false;
        if (scene == 1)//voy al pueblo
        {
            actual.posicionCasa = pos;
            actual.rotacionCasa = rot;
        }
        else//voy a una casa
        {
            actual.posicion = pos;
            actual.rotacion = rot;
        }
        string json = JsonUtility.ToJson(actual);
        PlayerPrefs.SetString(llave, json);
        PlayerPrefs.Save();
    }

    public void QuickSave(Vector3 pos, Quaternion rot, int scene)
    {
        actual.ultimoGuardado = DateTime.Now.ToString("o");
        actual.inventario = Inventory.Singleton.GetInventoryNombres();
        CicloDiaNoche ciclo = GameObject.FindWithTag("DiaNoche").GetComponent<CicloDiaNoche>();
        if (ciclo) actual.horaDia = ciclo.Hora;
        actual.sceneNumber = scene;
        actual.restaurarCasa = scene != 1;
        if (scene != 1)//voy al pueblo
        {
            actual.posicionCasa = pos;
            actual.rotacionCasa = rot;
        }
        else//voy a una casa
        {
            actual.posicion = pos;
            actual.rotacion = rot;
        }
        string json = JsonUtility.ToJson(actual);
        PlayerPrefs.SetString(llave, json);
        PlayerPrefs.Save();
    }

    public void AnimacionInicialHecha()
    {
        actual.animacionInicial = true;
        string json = JsonUtility.ToJson(actual);
        PlayerPrefs.SetString(llave, json);
        PlayerPrefs.Save();
    }

    public void AnimacionBosqueHecha()
    {
        actual.animacionBosque = true;
        actual.restaurarCasa = false;
        string json = JsonUtility.ToJson(actual);
        PlayerPrefs.SetString(llave, json);
        PlayerPrefs.Save();
    }

    public bool AnimacionBosqueVista()
    {
        return actual != null && actual.animacionBosque;
    }

    public void CinematicaPeleaHecha(int escena)
    {
        actual.cinematicaPelea = true;
        actual.sceneNumber = escena;
        string json = JsonUtility.ToJson(actual);
        PlayerPrefs.SetString(llave, json);
        PlayerPrefs.Save();
    }

    public bool CinematicaPeleaVista()
    {
        return actual != null && actual.cinematicaPelea;
    }
    public bool ExisteGuardado(string key) => PlayerPrefs.HasKey(key);

    public void Borrar(string key)
    {
        PlayerPrefs.DeleteKey(key);
        PlayerPrefs.Save();
    }
    public void SetKey(string key)
    {
        llave = key;
    }
    public string GetKey()
    {
        return llave;
    }
    public void ReposicionarBosque()
    {
        actual.reposicionarEnBosque = false;
        string json = JsonUtility.ToJson(actual);
        PlayerPrefs.SetString(llave, json);
        PlayerPrefs.Save();
    }
    public void SumarArchivo(int sum)
    {
        actual.archivosGuardados += sum;
    }
    public void Entregar(string objeto)
    {
        actual.entregados.Add(objeto);
    }
    public bool EstaEntregado(string objeto)
    {
        return actual != null && actual.entregados.Contains(objeto);
    }
    public int GetArchivosGuardados()
    {
        return actual.archivosGuardados;
    }
}
