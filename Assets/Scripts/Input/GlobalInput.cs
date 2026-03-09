using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class GlobalInput : MonoSingleton<GlobalInput>
{
    public InputActions inputActions;
    
    protected override void OnAwake()
    {
        inputActions = new InputActions();
    }

    public void EnableUIInput()
    {
        
    }

    public void DisableUIInput()
    {
        
    }

    public void EnableGameplayInput()
    {
        throw new System.NotImplementedException();
    }
    
    public void UnableGameplayInput()
    {
        throw new System.NotImplementedException();
    }

    public void DisableAllInput()
    {
        throw new System.NotImplementedException();
    }
}
