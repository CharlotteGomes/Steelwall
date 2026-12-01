using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
public class GM : MonoBehaviour
{
    public static GM instance { get; private set; } //Singleton
    public BattleManager battle_manager;

    private void Awake()
    {
        if(instance != this && instance != null)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    void Start()
    {
        
    }

    
    void Update()
    {
        //if (Input.GetKeyDown(KeyCode.Space)) { SceneManager.LoadScene("CombatScene"); }
    }
}
